namespace SpatialFocus.Blazor.Micromark.Server.V8.Tests;

// Texts that take more memory than the heap size, each rendered in a process of its own: V8 ends the process where it
// runs out of memory, which would take the tests with it
public sealed class HeapSizeTests
{
	// Tables take the most memory per text and time, references and prose follow
	[Theory]
	[InlineData("table", 2048)]
	[InlineData("table", 8192)]
	[InlineData("links", 2048)]
	[InlineData("prose", 1024)]
	public async Task ATextBeyondTheHeapSizeEndsTheRenderingAndLeavesTheProcess(string kind, int kilobytes)
	{
		(int exitCode, string[] output) = await RenderingProcess.RunAsync(kind, $"{kilobytes}");

		Assert.True(exitCode == 0, $"The process ended with {exitCode}: {string.Join('\n', output)}");
		Assert.Equal(["Beyond the heap size", "<h1>Hello <em>world</em></h1>",], output);
	}
}