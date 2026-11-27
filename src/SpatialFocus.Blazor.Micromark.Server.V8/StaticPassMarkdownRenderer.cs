namespace SpatialFocus.Blazor.Micromark.Server.V8;

// V8 for the passes that reach no browser and for a call that names none, the browser for the interactive ones
internal sealed class StaticPassMarkdownRenderer(V8MarkdownRenderer v8, BrowserMarkdownRenderer browser) : IMarkdownRenderer
{
	public ValueTask<string> RenderAsync(
		string markdown,
		MarkdownOptions? options = null,
		MarkdownRenderMode mode = MarkdownRenderMode.Default,
		CancellationToken cancellationToken = default) =>
		mode == MarkdownRenderMode.Interactive
			? browser.RenderAsync(markdown, options, mode, cancellationToken)
			: v8.RenderAsync(markdown, options, mode, cancellationToken);
}