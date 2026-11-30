namespace SpatialFocus.Blazor.Micromark.Server.V8.Tests;

// Renderings started from every thread the pool starts with, in a process of its own since the tests need the pool too
public sealed class ThreadPoolTests
{
	// ClearScript's watch of the heap size is a work item of the pool. With the garbage collector's threshold for a high
	// memory load at 1 %, the pool takes the memory for short and starts no thread for one that waits
	[Fact]
	public async Task ThePoolRunsOtherWorkWhileRenderingsRunAndMemoryIsShort()
	{
		(int exitCode, string[] output) = await RenderingProcess.RunAsync(
			new Dictionary<string, string> { ["DOTNET_GCHighMemPercent"] = "1", },
			"nested",
			"32",
			"pool");

		Assert.True(exitCode == 0, $"The process ended with {exitCode}: {string.Join('\n', output)}");
		Assert.Equal(["The pool ran other work", "<h1>Hello <em>world</em></h1>",], output);
	}
}