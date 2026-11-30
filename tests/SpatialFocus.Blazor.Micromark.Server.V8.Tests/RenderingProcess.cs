using System.Diagnostics;

namespace SpatialFocus.Blazor.Micromark.Server.V8.Tests;

// The Rendering project in a process of its own, with the lines it wrote
internal static class RenderingProcess
{
	private const string Rendering = "SpatialFocus.Blazor.Micromark.Server.V8.Tests.Rendering.dll";

	public static Task<(int ExitCode, string[] Output)> RunAsync(params string[] arguments) =>
		RunAsync(new Dictionary<string, string>(), arguments);

	public static async Task<(int ExitCode, string[] Output)> RunAsync(
		IReadOnlyDictionary<string, string> environment,
		params string[] arguments)
	{
		ProcessStartInfo startInfo = new("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, };

		startInfo.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, Rendering));

		foreach (string argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		foreach ((string name, string value) in environment)
		{
			startInfo.Environment[name] = value;
		}

		using Process process = new() { StartInfo = startInfo, };

		process.Start();

		Task<string> output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
		Task<string> error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

		await process.WaitForExitAsync(TestContext.Current.CancellationToken);

		return (process.ExitCode, (await output + await error).ReplaceLineEndings("\n").Trim().Split('\n'));
	}
}