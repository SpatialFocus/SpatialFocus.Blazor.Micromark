namespace SpatialFocus.Blazor.Micromark.Server.Jint;

// Jint for the passes that reach no browser and for a call that names none, the browser for the interactive ones
internal sealed class StaticPassMarkdownRenderer(JintMarkdownRenderer jint, BrowserMarkdownRenderer browser) : IMarkdownRenderer
{
	public ValueTask<string> RenderAsync(
		string markdown,
		MarkdownOptions? options = null,
		MarkdownRenderMode mode = MarkdownRenderMode.Default,
		CancellationToken cancellationToken = default) =>
		mode == MarkdownRenderMode.Interactive
			? browser.RenderAsync(markdown, options, mode, cancellationToken)
			: jint.RenderAsync(markdown, options, mode, cancellationToken);
}