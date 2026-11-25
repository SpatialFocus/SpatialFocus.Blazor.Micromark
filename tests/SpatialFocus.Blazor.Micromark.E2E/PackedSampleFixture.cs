using Microsoft.AspNetCore.Builder;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The library packed as a nupkg, the sample published against it and the published wwwroot served as plain files
public sealed class PackedSampleFixture : SampleFixture
{
	private static string MachinePackagesFolder =>
		Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
			".nuget",
			"packages");

	protected override async Task<WebApplicationBuilder> CreateBuilderAsync(CancellationToken cancellationToken)
	{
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
			cancellationToken,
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
			cancellationToken,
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

		return WebApplication.CreateSlimBuilder(
			new WebApplicationOptions { ContentRootPath = publish, WebRootPath = Path.Combine(publish, "wwwroot"), });
	}
}