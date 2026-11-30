namespace SpatialFocus.Blazor.Micromark.Server.V8;

/// <summary>
///     The limits of <see cref="V8MarkdownRenderer" />.
/// </summary>
public sealed class V8MarkdownRendererOptions
{
	/// <summary>
	///     Gets or sets the number of renderings that run at the same time, each on a thread of the renderer's own, one
	///     per processor by default. Further renderings wait for one to end. Each running one may take
	///     <see cref="MaximumHeapSize" /> and some memory beyond it, so their sum has to fit the memory of the process.
	/// </summary>
	public int MaximumConcurrentRenderings { get; set; } = Environment.ProcessorCount;

	/// <summary>
	///     Gets or sets the size in bytes V8's heap may reach in a rendering, 128 MB by default. Beyond it the
	///     rendering ends with an <see cref="InsufficientMemoryException" />.
	/// </summary>
	public long MaximumHeapSize { get; set; } = 128L * 1024 * 1024;

	/// <summary>
	///     Gets or sets the time a rendering may take, the wait for other renderings included, before it ends with a
	///     <see cref="TimeoutException" />: five seconds by default, no limit with
	///     <see cref="System.Threading.Timeout.InfiniteTimeSpan" />.
	/// </summary>
	public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);
}