using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample run as a process of its own, since its pages render on its server
public abstract partial class WebAppSampleFixture : IAsyncLifetime
{
	private Process? process;

	public string BaseUrl { get; private set; } = string.Empty;

	// The sample's --Engine: jint or v8
	protected virtual string Engine => "jint";

	// Development, where the host serves the build's static web assets
	protected virtual string HostEnvironment => "Development";

	// The sample's --Server: the passes the server renders
	protected abstract string Server { get; }

	public ValueTask DisposeAsync()
	{
		if (this.process is not null)
		{
			if (!this.process.HasExited)
			{
				this.process.Kill(true);
			}

			this.process.Dispose();
		}

		GC.SuppressFinalize(this);

		return ValueTask.CompletedTask;
	}

	public async ValueTask InitializeAsync()
	{
		using CancellationTokenSource cancellationTokenSource = new(TimeSpan.FromMinutes(10));

		string assembly = await FindAssemblyAsync(cancellationTokenSource.Token);

		ProcessStartInfo startInfo = new("dotnet")
		{
			WorkingDirectory = Path.GetDirectoryName(assembly), RedirectStandardOutput = true, RedirectStandardError = true,
		};

		startInfo.ArgumentList.Add(assembly);
		startInfo.ArgumentList.Add("--urls");
		startInfo.ArgumentList.Add("http://127.0.0.1:0");
		startInfo.ArgumentList.Add("--Server");
		startInfo.ArgumentList.Add(Server);
		startInfo.ArgumentList.Add("--Engine");
		startInfo.ArgumentList.Add(Engine);

		startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = HostEnvironment;

		StringBuilder output = new();
		TaskCompletionSource<string> listening = new(TaskCreationOptions.RunContinuationsAsynchronously);

		this.process = new Process { StartInfo = startInfo, EnableRaisingEvents = true, };

		this.process.OutputDataReceived += (_, e) =>
		{
			output.AppendLine(e.Data);

			// Kestrel logs the port it took
			if (e.Data is not null && ListeningOn().Match(e.Data) is { Success: true, } match)
			{
				listening.TrySetResult(match.Groups[1].Value);
			}
		};

		this.process.ErrorDataReceived += (_, e) => output.AppendLine(e.Data);

		this.process.Exited += (_, _) =>
			listening.TrySetException(new InvalidOperationException($"The Web App sample exited:{Environment.NewLine}{output}"));

		this.process.Start();
		this.process.BeginOutputReadLine();
		this.process.BeginErrorReadLine();

		BaseUrl = await listening.Task.WaitAsync(TimeSpan.FromMinutes(1));
	}

	// The sample's assembly as the tests' build left it
	protected virtual Task<string> FindAssemblyAsync(CancellationToken cancellationToken) =>
		Task.FromResult(Repository.BuiltAssembly("WebAppSampleAssembly"));

	[GeneratedRegex(@"Now listening on: (http://\S+)")]
	private static partial Regex ListeningOn();
}