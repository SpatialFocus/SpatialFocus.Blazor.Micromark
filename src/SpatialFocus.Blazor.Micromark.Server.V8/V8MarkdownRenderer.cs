using System.Diagnostics;

namespace SpatialFocus.Blazor.Micromark.Server.V8;

/// <summary>
///     Renders markdown with micromark in V8, inside the server's process.
/// </summary>
/// <remarks>
///     The rendering needs no browser, so static server rendering and prerendering show the HTML. It runs on a thread of
///     the renderer's own. The caller waits a moment for it, so the HTML of a text of usual length is there when the call
///     returns, and the task of a longer one completes later. Nothing is cached. micromark takes quadratic time for some
///     texts and memory in proportion to the text, so a rendering ends with a <see cref="TimeoutException" /> beyond the
///     timeout and with an <see cref="InsufficientMemoryException" /> beyond the heap size. V8 ends the process where it
///     runs out of memory. The heap size is watched from the thread pool and stops a rendering before that, as long as
///     the watch comes in time.
/// </remarks>
public sealed class V8MarkdownRenderer : IMarkdownRenderer, IDisposable
{
	// The threads without a rendering. The one that rendered last is taken first, so few renderings at a time stay with the
	// engines that have micromark compiled
	private readonly Stack<RenderingThread> idle = new();

	private readonly long maximumHeapSize;

	// One per rendering that may run. Each takes memory the garbage collector does not see, so their number bounds it
	private readonly SemaphoreSlim slots;

	private readonly Stopper stopper = new();

	private readonly TimeSpan timeout;

	private bool disposed;

	/// <summary>
	///     Initializes a new instance of the <see cref="V8MarkdownRenderer" /> class with the default limits.
	/// </summary>
	public V8MarkdownRenderer()
		: this(new V8MarkdownRendererOptions())
	{
	}

	/// <summary>
	///     Initializes a new instance of the <see cref="V8MarkdownRenderer" /> class.
	/// </summary>
	/// <param name="options">The limits.</param>
	public V8MarkdownRenderer(V8MarkdownRendererOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentOutOfRangeException.ThrowIfLessThan(options.MaximumConcurrentRenderings, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(options.MaximumHeapSize, 1);

		if (options.Timeout != Timeout.InfiniteTimeSpan)
		{
			ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.Timeout, TimeSpan.Zero);
		}

		this.timeout = options.Timeout;
		this.maximumHeapSize = options.MaximumHeapSize;
		this.slots = new SemaphoreSlim(options.MaximumConcurrentRenderings);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		RenderingThread[] waiting;

		lock (this.idle)
		{
			this.disposed = true;

			waiting = [.. this.idle];

			this.idle.Clear();
		}

		// A thread in a rendering ends when it comes back
		foreach (RenderingThread thread in waiting)
		{
			thread.End();
		}

		this.stopper.End();

		// The process may end after this call. ClearScript's V8 platform goes with it, and an engine still being disposed then
		// crashes the process
		foreach (RenderingThread thread in waiting)
		{
			thread.Join();
		}
	}

	/// <inheritdoc />
	public ValueTask<string> RenderAsync(
		string markdown,
		MarkdownOptions? options = null,
		MarkdownRenderMode mode = MarkdownRenderMode.Default,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(markdown);
		ObjectDisposedException.ThrowIf(this.disposed, this);
		cancellationToken.ThrowIfCancellationRequested();

		options ??= MarkdownOptions.Default;

		// A rendering's way from here: it takes a slot and a RenderingThread, which loads its MicromarkEngine and runs the
		// script. The Stopper ends it beyond its time. The thread gives itself and the slot back and completes the task
		return this.slots.Wait(0, CancellationToken.None)
			? Start(markdown, options, this.timeout, cancellationToken).Wait()
			: new ValueTask<string>(WaitAndRenderAsync(markdown, options, cancellationToken));
	}

	// Called by a thread as its rendering ends: the thread is idle again and its slot free. False once the renderer is
	// disposed, which ends the thread
	internal bool TakeBack(RenderingThread thread)
	{
		bool kept;

		lock (this.idle)
		{
			kept = !this.disposed;

			if (kept)
			{
				this.idle.Push(thread);
			}
		}

		this.slots.Release();

		return kept;
	}

	// Hands the rendering to a thread, which gives the slot back as the rendering ends
	private Rendering Start(string markdown, MarkdownOptions options, TimeSpan time, CancellationToken cancellationToken)
	{
		try
		{
			RenderingThread thread = TakeThread();
			Rendering rendering = new(markdown, options, time, this.stopper, cancellationToken);

			thread.Render(rendering);

			return rendering;
		}
		catch
		{
			this.slots.Release();

			throw;
		}
	}

	// The slots keep the threads to one per rendering that may run
	private RenderingThread TakeThread()
	{
		lock (this.idle)
		{
			// A rendering that waited for its slot while the renderer was disposed starts no thread
			ObjectDisposedException.ThrowIf(this.disposed, this);

			if (this.idle.TryPop(out RenderingThread? thread))
			{
				return thread;
			}
		}

		return new RenderingThread(this, this.maximumHeapSize);
	}

	private async Task<string> WaitAndRenderAsync(string markdown, MarkdownOptions options, CancellationToken cancellationToken)
	{
		long started = Stopwatch.GetTimestamp();

		// Off the caller's context, which a Blazor circuit needs for its other work while this one renders
		if (!await this.slots.WaitAsync(this.timeout, cancellationToken).ConfigureAwait(false))
		{
			throw new TimeoutException("No rendering ended within the timeout.");
		}

		TimeSpan left = this.timeout;

		if (left != Timeout.InfiniteTimeSpan)
		{
			left -= Stopwatch.GetElapsedTime(started);

			if (left <= TimeSpan.Zero)
			{
				this.slots.Release();

				throw new TimeoutException("No rendering ended within the timeout.");
			}
		}

		return await Start(markdown, options, left, cancellationToken).Completion.ConfigureAwait(false);
	}
}