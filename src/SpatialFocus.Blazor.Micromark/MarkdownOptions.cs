namespace SpatialFocus.Blazor.Micromark;

/// <summary>
///     The options of a markdown rendering.
/// </summary>
public sealed record MarkdownOptions
{
	/// <summary>
	///     Gets the options used where none are given.
	/// </summary>
	public static MarkdownOptions Default { get; } = new();

	/// <summary>
	///     Gets a value indicating whether HTML in the markdown reaches the output as HTML. Off by default, which
	///     escapes it.
	/// </summary>
	/// <remarks>
	///     The output is not sanitized. Switch this on for markdown from a trusted source alone.
	/// </remarks>
	public bool AllowDangerousHtml { get; init; }

	/// <summary>
	///     Gets a value indicating whether links and images keep URLs of any protocol, such as <c>javascript:</c>. Off by
	///     default, which keeps relative URLs, http and https, and in links irc, ircs, mailto and xmpp as well.
	/// </summary>
	public bool AllowDangerousProtocol { get; init; }

	/// <summary>
	///     Gets a value indicating whether GitHub Flavored Markdown is rendered: tables, strikethrough, task lists,
	///     autolinks and footnotes. On by default.
	/// </summary>
	public bool Gfm { get; init; } = true;
}