using System.Diagnostics;

namespace SpatialFocus.Blazor.Micromark.Server.V8.Tests;

// Texts that take more memory than the heap size, each rendered in a process of its own: V8 ends the process where it
// runs out of memory, which would take the tests with it
public sealed class HeapSizeTests
{
	private const string Rendering = "SpatialFocus.Blazor.Micromark.Server.V8.Tests.Rendering.dll";

	// Tables take the most memory per text and time, references and prose follow
	[Theory]
	[InlineData("table", 2048)]
	[InlineData("table", 8192)]
	[InlineData("links", 2048)]
	[InlineData("prose", 1024)]
	public async Task ATextBeyondTheHeapSizeEndsTheRenderingAndLeavesTheProcess(string kind, int kilobytes)
	{
		(int exitCode, string output) = await RenderInAProcessAsync(kind, kilobytes);

		Assert.True(exitCode == 0, $"The process ended with {exitCode}: {output}");
		Assert.Equal(["Beyond the heap size", "<h1>Hello <em>world</em></h1>",], output.ReplaceLineEndings("\n").Trim().Split('\n'));
	}

	private static async Task<(int ExitCode, string Output)> RenderInAProcessAsync(string kind, int kilobytes)
	{
		using Process process = new()
		{
			StartInfo = new ProcessStartInfo("dotnet")
			{
				ArgumentList = { Path.Combine(AppContext.BaseDirectory, Rendering), kind, $"{kilobytes}", },
				RedirectStandardOutput = true,
				RedirectStandardError = true,
			},
		};

		process.Start();

		Task<string> output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
		Task<string> error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

		await process.WaitForExitAsync(TestContext.Current.CancellationToken);

		return (process.ExitCode, await output + await error);
	}
}