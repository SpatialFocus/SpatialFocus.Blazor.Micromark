using Acornima.Ast;
using Jint;
using Jint.Constraints;
using Jint.Native;
using Microsoft.Extensions.ObjectPool;

namespace SpatialFocus.Blazor.Micromark.Server.Jint;

/// <summary>
///     Renders markdown with micromark in Jint, a JavaScript interpreter, inside the server's process.
/// </summary>
/// <remarks>
///     The rendering is synchronous and needs no browser, so static server rendering and prerendering show the HTML. It
///     takes CPU time in proportion to the text and nothing is cached: wrap the renderer where the same text is shown
///     often. micromark takes quadratic time for some texts, so a rendering beyond the timeout ends with a
///     <see cref="TimeoutException" />.
/// </remarks>
public sealed class JintMarkdownRenderer : IMarkdownRenderer, IDisposable
{
	private const string BundleName = "micromark.server.js";

	// Parsed once and shared by every engine
	private static readonly Lazy<Prepared<Module>> Bundle = new(() => Engine.PrepareModule(ReadBundle(), BundleName));

	// An engine serves one thread at a time, so concurrent renderings each take one and hand it back. One per processor
	// stays for the next renderings, since more of them at once render no faster
	private readonly ObjectPool<Micromark> engines =
		new DefaultObjectPoolProvider { MaximumRetained = Environment.ProcessorCount }.Create<Micromark>();

	private readonly TimeSpan timeout;

	private bool disposed;

	/// <summary>
	///     Initializes a new instance of the <see cref="JintMarkdownRenderer" /> class with the default limits.
	/// </summary>
	public JintMarkdownRenderer()
		: this(new JintMarkdownRendererOptions())
	{
	}

	/// <summary>
	///     Initializes a new instance of the <see cref="JintMarkdownRenderer" /> class.
	/// </summary>
	/// <param name="options">The limits.</param>
	public JintMarkdownRenderer(JintMarkdownRendererOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		if (options.Timeout != Timeout.InfiniteTimeSpan)
		{
			ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.Timeout, TimeSpan.Zero);
		}

		this.timeout = options.Timeout;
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

		Micromark micromark = this.engines.Get();

		string html;

		try
		{
			html = micromark.Render(markdown, options, this.timeout, cancellationToken);
		}
		catch
		{
			// Stopped in the middle of a rendering, the engine renders no other
			micromark.Dispose();

			throw;
		}

		this.engines.Return(micromark);

		return ValueTask.FromResult(html);
	}

	private static string ReadBundle()
	{
		using Stream stream = typeof(JintMarkdownRenderer).Assembly.GetManifestResourceStream(BundleName) ??
			throw new InvalidOperationException($"The assembly was built without {BundleName}.");

		using StreamReader reader = new(stream);

		return reader.ReadToEnd();
	}

	// One engine with the bundle loaded
	private sealed class Micromark : IDisposable
	{
		private readonly Engine engine;

		// The time and the token of one rendering. At rest while the engine waits for the next
		private readonly OperationDeadlineConstraint limits = new();

		private readonly JsValue render;

		public Micromark()
		{
			this.engine = new Engine(options => options.Constraint(this.limits));
			this.engine.Modules.Add(BundleName, x => x.AddModule(Bundle.Value));
			this.render = this.engine.Modules.Import(BundleName).Get("render");
		}

		public void Dispose() => this.engine.Dispose();

		public string Render(string markdown, MarkdownOptions options, TimeSpan timeout, CancellationToken cancellationToken)
		{
			this.limits.Begin(timeout, cancellationToken);

			try
			{
				return this.engine
					.Invoke(this.render, markdown, options.Gfm, options.AllowDangerousHtml, options.AllowDangerousProtocol)
					.AsString();
			}
			finally
			{
				this.limits.End();
			}
		}
	}
}