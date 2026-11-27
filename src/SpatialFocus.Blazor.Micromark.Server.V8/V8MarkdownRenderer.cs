using System.Diagnostics;
using Microsoft.ClearScript;
using Microsoft.ClearScript.JavaScript;
using Microsoft.ClearScript.V8;
using Microsoft.Extensions.ObjectPool;

namespace SpatialFocus.Blazor.Micromark.Server.V8;

/// <summary>
///     Renders markdown with micromark in V8, inside the server's process.
/// </summary>
/// <remarks>
///     The rendering needs no browser, so static server rendering and prerendering show the HTML, and it is synchronous
///     while fewer renderings run than <see cref="V8MarkdownRendererOptions.MaximumConcurrentRenderings" />. Nothing is
///     cached. micromark takes quadratic time for some texts and memory in proportion to the text, so a rendering ends
///     with a <see cref="TimeoutException" /> beyond the timeout and with an <see cref="InsufficientMemoryException" />
///     beyond the heap size. V8 ends the process where it runs out of memory, which the heap size keeps a rendering from.
/// </remarks>
public sealed class V8MarkdownRenderer : IMarkdownRenderer, IDisposable
{
	private const string BundleName = "micromark.server.js";

	private const long Megabyte = 1024 * 1024;

	// Read once and shared by every engine
	private static readonly Lazy<string> Bundle = new(ReadBundle);

	// An engine serves one thread at a time, so concurrent renderings each take one and hand it back
	private readonly ObjectPool<Micromark> engines;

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
		this.slots = new SemaphoreSlim(options.MaximumConcurrentRenderings);
		this.engines =
			new DefaultObjectPoolProvider { MaximumRetained = options.MaximumConcurrentRenderings, }.Create(
				new EnginePolicy(options.MaximumHeapSize));
	}

	/// <inheritdoc />
	public void Dispose()
	{
		this.disposed = true;

		// For a disposable type the provider's pool is disposable: it disposes its engines, and each that comes back later
		((IDisposable)this.engines).Dispose();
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

		// With a slot free the rendering runs here, and the task is completed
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
			Micromark micromark = this.engines.Get();

			string html;

			try
			{
				html = micromark.Render(markdown, options, time, cancellationToken);
			}
			catch
			{
				// Stopped in the middle of a rendering, the engine renders no other
				micromark.Dispose();

				throw;
			}

			this.engines.Return(micromark);

			return html;
		}
		finally
		{
			this.slots.Release();
		}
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

	private sealed class EnginePolicy(long maximumHeapSize) : PooledObjectPolicy<Micromark>
	{
		public override Micromark Create() => new(maximumHeapSize);

		public override bool Return(Micromark obj) => true;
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
				// The young generation, which an engine fills between two collections and keeps while it waits in the pool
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

		public string Render(string markdown, MarkdownOptions options, TimeSpan time, CancellationToken cancellationToken)
		{
			// The time and the token each interrupt the engine, which is safe from any thread
			using CancellationTokenSource deadline = new();

			CancellationTokenRegistration onDeadline = deadline.Token.UnsafeRegister(Interrupt, this.engine);
			CancellationTokenRegistration onCancellation = cancellationToken.UnsafeRegister(Interrupt, this.engine);

			try
			{
				// An interrupt before the script runs is lost, so a token cancelled by now ends the rendering here
				cancellationToken.ThrowIfCancellationRequested();

				if (time != Timeout.InfiniteTimeSpan)
				{
					deadline.CancelAfter(time);
				}

				return (string)this.render.InvokeAsFunction(
					markdown,
					options.Gfm,
					options.AllowDangerousHtml,
					options.AllowDangerousProtocol);
			}
			catch (ScriptInterruptedException) when (cancellationToken.IsCancellationRequested)
			{
				throw new OperationCanceledException(cancellationToken);
			}
			catch (ScriptInterruptedException) when (deadline.IsCancellationRequested)
			{
				throw new TimeoutException("The rendering took longer than the timeout.");
			}
			catch (ScriptEngineException exception) when (exception.IsFatal)
			{
				throw new InsufficientMemoryException("The rendering took more memory than the heap size.", exception);
			}
			finally
			{
				// Each waits for a callback that runs, so no interrupt arrives for the engine's next rendering
				onDeadline.Dispose();
				onCancellation.Dispose();

				this.engine.CancelInterrupt();
			}
		}

		private static void Interrupt(object? engine) => ((V8ScriptEngine)engine!).Interrupt();
	}
}