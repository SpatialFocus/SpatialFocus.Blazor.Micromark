using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The library packed as a nupkg, the sample published against it and the published wwwroot served as plain files
public sealed class PackedSampleFixture : IAsyncLifetime
{
	private WebApplication? app;

	public string BaseUrl { get; private set; } = string.Empty;

	private static string MachinePackagesFolder =>
		Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
			".nuget",
			"packages");

	public async ValueTask DisposeAsync()
	{
		if (this.app is not null)
		{
			await this.app.DisposeAsync();
		}
	}

	public async ValueTask InitializeAsync()
	{
		using CancellationTokenSource cancellationTokenSource = new(TimeSpan.FromMinutes(10));

		// The source nuget.config calls local
		string feed = Path.Combine(Repository.Root, ".nuget");

		// Apart from the normal build's bin and obj
		string work = Path.Combine(Repository.Root, "artifacts", "package-tier");
		string packages = Path.Combine(work, "packages");
		string publish = Path.Combine(work, "publish");

		Directory.CreateDirectory(feed);

		foreach (string package in Directory.GetFiles(feed, "SpatialFocus.Blazor.Micromark.*.nupkg"))
		{
			File.Delete(package);
		}

		foreach (string directory in (string[])[publish, Path.Combine(packages, "spatialfocus.blazor.micromark"),])
		{
			if (Directory.Exists(directory))
			{
				Directory.Delete(directory, true);
			}
		}

		// A version of its own per run, so no restore answers from an earlier run's package
		string version = FormattableString.Invariant($"0.0.0-local.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}");

		await DotNet.RunAsync(
			cancellationTokenSource.Token,
			"pack",
			Repository.Library,
			"--configuration",
			"Release",
			"--artifacts-path",
			Path.Combine(work, "library"),
			"--output",
			feed,
			$"-p:Version={version}");

		// The nupkg is extracted below artifacts and every other package is read from the machine's packages folder
		await DotNet.RunAsync(
			cancellationTokenSource.Token,
			"publish",
			Repository.Sample,
			"--configuration",
			"Release",
			"--artifacts-path",
			Path.Combine(work, "sample"),
			"--output",
			publish,
			"-p:UsePackedPackage=true",
			$"-p:MicromarkPackageVersion={version}",
			$"-p:RestorePackagesPath={packages}",
			$"-p:RestoreFallbackFolders={MachinePackagesFolder}");

		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(
			new WebApplicationOptions { ContentRootPath = publish, WebRootPath = Path.Combine(publish, "wwwroot"), });

		builder.WebHost.UseUrls("http://127.0.0.1:0");
		builder.Logging.ClearProviders();

		this.app = builder.Build();
		this.app.UseDefaultFiles();

		// The runtime's .dat and .blat files have no content type
		this.app.UseStaticFiles(new StaticFileOptions { ServeUnknownFileTypes = true, });

		await this.app.StartAsync(cancellationTokenSource.Token);

		BaseUrl = this.app.Urls.Single();
	}
}