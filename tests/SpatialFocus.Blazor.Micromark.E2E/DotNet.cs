using System.Diagnostics;
using System.Text;

namespace SpatialFocus.Blazor.Micromark.E2E;

internal static class DotNet
{
	// The build that started the tests sets these, which would point a child build at its MSBuild
	private static readonly string[] InheritedBuildVariables = ["MSBuildSDKsPath", "MSBuildExtensionsPath", "MSBUILD_EXE_PATH",];

	// workingDirectory decides the SDK, through the global.json nearest to it
	public static async Task<string> RunAsync(string workingDirectory, CancellationToken cancellationToken, params string[] arguments)
	{
		ProcessStartInfo startInfo = new("dotnet")
		{
			WorkingDirectory = workingDirectory,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
		};

		foreach (string argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		foreach (string variable in DotNet.InheritedBuildVariables)
		{
			startInfo.Environment.Remove(variable);
		}

		StringBuilder output = new();

		using Process process = new() { StartInfo = startInfo, };
		process.OutputDataReceived += (_, e) => output.AppendLine(e.Data);
		process.ErrorDataReceived += (_, e) => output.AppendLine(e.Data);

		process.Start();
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();

		try
		{
			await process.WaitForExitAsync(cancellationToken);
		}
		catch (OperationCanceledException)
		{
			process.Kill(entireProcessTree: true);
			throw;
		}

		if (process.ExitCode != 0)
		{
			throw new InvalidOperationException($"dotnet {string.Join(' ', arguments)} exited with {process.ExitCode}:{Environment.NewLine}{output}");
		}

		return output.ToString();
	}
}