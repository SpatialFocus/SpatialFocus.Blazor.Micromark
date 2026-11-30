using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Microsoft.ClearScript;
using Microsoft.ClearScript.JavaScript;
using Microsoft.ClearScript.V8;

namespace SpatialFocus.Blazor.Micromark.Server.V8;

/// <summary>
///     Renders markdown with micromark in V8, inside the server's process.
/// </summary>
/// <remarks>
///     The rendering needs no browser, so static server rendering and prerendering show the HTML. It runs on a thread of
///     the renderer's own, and the caller waits for it while fewer renderings run than
///     <see cref="V8MarkdownRendererOptions.MaximumConcurrentRenderings" />, so the HTML is there when the call returns.
///     Nothing is cached. micromark takes quadratic time for some texts and memory in proportion to the text, so a
///     rendering ends with a <see cref="TimeoutException" /> beyond the timeout and with an
///     <see cref="InsufficientMemoryException" /> beyond the heap size. V8 ends the process where it runs out of memory.
///     The heap size is watched from the thread pool and stops a rendering before that, as long as the watch comes in
///     time.
/// </remarks>
public sealed class V8MarkdownRenderer : IMarkdownRenderer, IDisposable
{
	private const string BundleName = "micromark.server.js";

	private const long Megabyte = 1024 * 1024;

	// Read once and shared by every engine
	private static readonly Lazy<string> Bundle = new(ReadBundle);

	// The threads without a rendering. The one that rendered last is taken first, so few renderings at a time stay with the
	// engines that have micromark compiled
	private readonly Stack<RenderingThread> idle = new();

	private readonly long maximumHeapSize;

	// One per rendering that may run. Each takes memory the garbage collector does not see, so their number bounds it
	private readonly SemaphoreSlim slots;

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

		// With a slot free the caller waits for the rendering here and gets a completed task, which the component shows at once
		return this.slots.Wait(0, CancellationToken.None)
			? ValueTask.FromResult(RenderInSlot(markdown, options, this.timeout, cancellationToken))
			: new ValueTask<string>(WaitAndRenderAsync(markdown, options, cancellationToken));
	}

	private static string ReadBundle()
	{
		using Stream stream = typeof(V8MarkdownRenderer).Assembly.GetManifestResourceStream(BundleName) ??
			throw new InvalidOperationException($"The assembly was built without {BundleName}.");

		using StreamReader reader = new(stream);

		return reader.ReadToEnd();
	}

	private string RenderInSlot(string markdown, MarkdownOptions options, TimeSpan time, CancellationToken cancellationToken)
	{
		try
		{
			RenderingThread thread = TakeThread();

			try
			{
				// Created here, so the time is the script's alone
				thread.Micromark ??= new Micromark(this.maximumHeapSize);
			}
			catch
			{
				if (!Return(thread))
				{
					thread.End();
				}

				throw;
			}

			Rendering rendering = new(markdown, options, time, cancellationToken);

			thread.Render(rendering);

			return rendering.Wait();
		}
		finally
		{
			this.slots.Release();
		}
	}

	// False once the renderer is disposed, which ends the thread
	private bool Return(RenderingThread thread)
	{
		lock (this.idle)
		{
			if (this.disposed)
			{
				return false;
			}

			this.idle.Push(thread);

			return true;
		}
	}

	// The slots keep the threads to one per rendering that may run
	private RenderingThread TakeThread()
	{
		lock (this.idle)
		{
			// A rendering that waited for its slot while the renderer was disposed starts no engine
			ObjectDisposedException.ThrowIf(this.disposed, this);

			if (this.idle.TryPop(out RenderingThread? thread))
			{
				return thread;
			}
		}

		return new RenderingThread(this);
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

		return RenderInSlot(markdown, options, left, cancellationToken);
	}

	// One engine with the bundle loaded
	private sealed class Micromark : IDisposable
	{
		private readonly V8ScriptEngine engine;

		private readonly ScriptObject render;

		public Micromark(long maximumHeapSize)
		{
			V8RuntimeConstraints constraints = new()
			{
				// The young generation, which an engine fills between two collections and keeps while its thread waits
				MaxNewSpaceSize = 8,

				// V8's own limit, at which it ends the process: far enough above the watched one for that to stop the script first
				MaxOldSpaceSize = (int)Math.Min(int.MaxValue, (maximumHeapSize / Megabyte * 2) + 256),
			};

			this.engine = new V8ScriptEngine(constraints, V8ScriptEngineFlags.DisableGlobalMembers);

			try
			{
				// Watched by the engine, which stops the script beyond it
				this.engine.MaxRuntimeHeapSize = checked((nuint)maximumHeapSize);

				this.engine.DocumentSettings.AddSystemDocument(BundleName, ModuleCategory.Standard, Bundle.Value);

				this.render = (ScriptObject)this.engine.Evaluate(
					new DocumentInfo("render") { Category = ModuleCategory.Standard, },
					$"import {{ render }} from '{BundleName}'; import.meta.setResult(render);");
			}
			catch
			{
				this.engine.Dispose();

				throw;
			}
		}

		public void Dispose() => this.engine.Dispose();

		public string Render(Rendering rendering)
		{
			try
			{
				rendering.Begin(this.engine);

				return (string)this.render.InvokeAsFunction(
					rendering.Markdown,
					rendering.Options.Gfm,
					rendering.Options.AllowDangerousHtml,
					rendering.Options.AllowDangerousProtocol);
			}
			catch (ScriptInterruptedException) when (rendering.Stopped is { } stopped)
			{
				throw stopped;
			}
			catch (ScriptEngineException exception) when (exception.IsFatal)
			{
				throw new InsufficientMemoryException("The rendering took more memory than the heap size.", exception);
			}
			finally
			{
				// After it the caller finds no engine, so no interrupt arrives for the engine's next rendering
				rendering.End();

				// One that arrived as the script ended
				this.engine.CancelInterrupt();
			}
		}
	}

	// One rendering on its way to a thread and back, and its caller's wait
	private sealed class Rendering(string markdown, MarkdownOptions options, TimeSpan time, CancellationToken cancellationToken)
	{
		// Between two interrupts of a stopped rendering: one that arrives before the script runs is lost
		private static readonly TimeSpan Again = TimeSpan.FromMilliseconds(50);

		private readonly TaskCompletionSource completion = new();

		private readonly Lock interrupting = new();

		private V8ScriptEngine? engine;

		private ExceptionDispatchInfo? failure;

		private string? html;

		private Exception? stopped;

		public string Markdown => markdown;

		public MarkdownOptions Options => options;

		// What the rendering ends with once the caller has stopped it
		public Exception? Stopped
		{
			get
			{
				lock (this.interrupting)
				{
					return this.stopped;
				}
			}
		}

		// Ends the rendering where the caller has stopped it by now
		public void Begin(V8ScriptEngine running)
		{
			lock (this.interrupting)
			{
				if (this.stopped is not null)
				{
					throw this.stopped;
				}

				this.engine = running;
			}
		}

		public void Complete(string? rendered, ExceptionDispatchInfo? failed)
		{
			this.html = rendered;
			this.failure = failed;

			this.completion.SetResult();
		}

		public void End()
		{
			lock (this.interrupting)
			{
				this.engine = null;
			}
		}

		public string Wait()
		{
			Task completed = this.completion.Task;
			Exception? reason = null;

			// The pool starts another thread at once for one of its threads that waits for a task, and ClearScript watches the
			// heap size from the pool. A timer for the time would need the pool too
			try
			{
				if (!completed.Wait(time, cancellationToken))
				{
					reason = new TimeoutException("The rendering took longer than the timeout.");
				}
			}
			catch (OperationCanceledException exception)
			{
				reason = exception;
			}

			if (reason is not null)
			{
				// Until the thread is back
				do
				{
					lock (this.interrupting)
					{
						this.stopped = reason;

						this.engine?.Interrupt();
					}
				}
				while (!completed.Wait(Again));
			}

			this.failure?.Throw();

			return this.html!;
		}
	}

	// A thread of the renderer's own with its engine, so a rendering keeps no thread of the pool busy: the pool starts no
	// other one for a busy thread, and ClearScript watches the heap size from the pool
	private sealed class RenderingThread : IDisposable
	{
		private readonly SemaphoreSlim handedOver = new(0);

		private readonly V8MarkdownRenderer renderer;

		private Rendering? rendering;

		public RenderingThread(V8MarkdownRenderer renderer)
		{
			this.renderer = renderer;

			// Without the execution context of the caller that happens to start it
			new Thread(Run) { IsBackground = true, Name = nameof(V8MarkdownRenderer), }.UnsafeStart();
		}

		// Set by the caller that takes the thread
		public Micromark? Micromark { get; set; }

		// Called by the thread itself as it ends
		public void Dispose()
		{
			Micromark?.Dispose();

			this.handedOver.Dispose();
		}

		public void End() => this.handedOver.Release();

		public void Render(Rendering next)
		{
			this.rendering = next;

			this.handedOver.Release();
		}

		// False once the thread ends. Each rendering is a call of its own, so the thread keeps no text and no HTML in a local
		// while it waits for the next one
		private bool RenderNext()
		{
			this.handedOver.Wait();

			Rendering? current = this.rendering;

			if (current is null)
			{
				return false;
			}

			this.rendering = null;

			string? html = null;
			ExceptionDispatchInfo? failure = null;

			try
			{
				html = Micromark!.Render(current);
			}
			catch (Exception exception)
			{
				// Stopped in the middle of a rendering, the engine renders no other
				Micromark?.Dispose();
				Micromark = null;

				failure = ExceptionDispatchInfo.Capture(exception);
			}

			// Back before the caller goes on, so its next rendering finds this thread
			bool returned = this.renderer.Return(this);

			current.Complete(html, failure);

			return returned;
		}

		private void Run()
		{
			while (RenderNext())
			{
			}

			Dispose();
		}
	}
}