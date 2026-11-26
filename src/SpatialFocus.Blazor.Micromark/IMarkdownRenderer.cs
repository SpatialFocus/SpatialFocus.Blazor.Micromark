namespace SpatialFocus.Blazor.Micromark;

/// <summary>
///     Renders markdown as HTML. <see cref="Markdown" /> renders through the registered implementation.
/// </summary>
/// <remarks>
///     <see cref="ServiceCollectionExtensions.AddMicromark" /> registers the implementation that runs micromark in the
///     browser. A registration of your own takes its place, for example one that renders on the server.
/// </remarks>
public interface IMarkdownRenderer
{
	/// <summary>
	///     Renders markdown as HTML.
	/// </summary>
	/// <param name="markdown">The markdown text.</param>
	/// <param name="options">The options, <see cref="MarkdownOptions.Default" /> when <see langword="null" />.</param>
	/// <param name="mode">The pass the rendering is part of, by which an implementation may choose where to render.</param>
	/// <param name="cancellationToken">Cancels the rendering.</param>
	/// <returns>
	///     The HTML. The task is already completed where the implementation renders synchronously, and
	///     <see cref="Markdown" /> then shows the HTML with its first render.
	/// </returns>
	public ValueTask<string> RenderAsync(
		string markdown,
		MarkdownOptions? options = null,
		MarkdownRenderMode mode = MarkdownRenderMode.Default,
		CancellationToken cancellationToken = default);
}