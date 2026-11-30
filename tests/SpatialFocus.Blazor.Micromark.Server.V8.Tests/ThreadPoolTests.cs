namespace SpatialFocus.Blazor.Micromark.Server.V8.Tests;

// Renderings on every thread the pool starts with, in a process of its own since the tests need the pool too
public sealed class ThreadPoolTests
{
	// ClearScript's watch of the heap size is a work item of the pool
	[Fact]
	public async Task ThePoolRunsOtherWorkWhileItsThreadsWaitForRenderings()
	{
		(int exitCode, string[] output) = await RenderingProcess.RunAsync("nested", "32", "pool");

		Assert.True(exitCode == 0, $"The process ended with {exitCode}: {string.Join('\n', output)}");
		Assert.Equal(["The pool ran other work", "<h1>Hello <em>world</em></h1>",], output);
	}
}