using System.Collections.Concurrent;
using Acornima.Ast;
using Jint;
using Jint.Native;

namespace SpatialFocus.Blazor.Micromark.Server.Jint;

/// <summary>
///     Renders markdown with micromark in Jint, a JavaScript interpreter, inside the server's process.
/// </summary>
/// <remarks>
///     The rendering is synchronous and needs no browser, so static server rendering and prerendering show the HTML. It
///     takes CPU time in proportion to the text and nothing is cached: wrap the renderer where the same text is shown
///     often.
/// </remarks>
public sealed class JintMarkdownRenderer : IMarkdownRenderer, IDisposable
{
	private const string BundleName = "micromark.server.js";

	// Parsed once and shared by every engine
	private static readonly Lazy<Prepared<Module>> Bundle = new(() => Engine.PrepareModule(ReadBundle(), BundleName));

	// An engine serves one thread at a time, so concurrent renderings each take one and hand it back
	private readonly ConcurrentBag<Micromark> engines = [];

	private bool disposed;

	/// <inheritdoc />
	public void Dispose()
	{
		this.disposed = true;

		while (this.engines.TryTake(out Micromark? micromark))
		{
			micromark.Dispose();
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

		if (!this.engines.TryTake(out Micromark? micromark))
		{
			micromark = new Micromark();
		}

		try
		{
			return ValueTask.FromResult(micromark.Render(markdown, options));
		}
		finally
		{
			this.engines.Add(micromark);
		}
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
		private readonly Engine engine = new();

		private readonly JsValue render;

		public Micromark()
		{
			this.engine.Modules.Add(BundleName, x => x.AddModule(Bundle.Value));
			this.render = this.engine.Modules.Import(BundleName).Get("render");
		}

		public void Dispose() => this.engine.Dispose();

		public string Render(string markdown, MarkdownOptions options) =>
			this.engine.Invoke(this.render, markdown, options.Gfm, options.AllowDangerousHtml, options.AllowDangerousProtocol).AsString();
	}
}