namespace SpatialFocus.Blazor.Micromark;

/// <summary>
///     The pass a markdown rendering is part of. <see cref="Markdown" /> hands it to the
///     <see cref="IMarkdownRenderer" />, which may choose by it where to render.
/// </summary>
public enum MarkdownRenderMode
{
	/// <summary>
	///     The caller did not say, as in a call from outside a component.
	/// </summary>
	Default,

	/// <summary>
	///     A pass without interactivity, which reaches no browser: static server rendering, and the prerendering of an
	///     interactive component.
	/// </summary>
	Static,

	/// <summary>
	///     An interactive pass.
	/// </summary>
	Interactive,
}