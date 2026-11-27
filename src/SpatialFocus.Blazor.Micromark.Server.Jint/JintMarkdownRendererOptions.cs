namespace SpatialFocus.Blazor.Micromark.Server.Jint;

/// <summary>
///     The limits of <see cref="JintMarkdownRenderer" />.
/// </summary>
public sealed class JintMarkdownRendererOptions
{
	/// <summary>
	///     Gets or sets the time a rendering may take before it ends with a <see cref="TimeoutException" />: five seconds
	///     by default, no limit with <see cref="System.Threading.Timeout.InfiniteTimeSpan" />.
	/// </summary>
	public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);
}