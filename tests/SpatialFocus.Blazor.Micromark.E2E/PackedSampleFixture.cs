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

	// The SDK a consumer publishes the sample with, as major and minor such as 10.0. The workflow sets it per run
	private static string? SampleSdk => Environment.GetEnvironmentVariable("SAMPLE_SDK") is { Length: > 0, } sdk ? sdk : null;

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
			Repository.Root,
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

		string consumer = Repository.Root;
		string artifacts = Path.Combine(work, "sample");
		string[] framework = [];

		if (SampleSdk is { } sdk)
		{
			// A folder with a global.json of its own, so dotnet runs on the consumer's SDK when started there
			consumer = Path.Combine(work, $"sdk-{sdk}");
			artifacts = Path.Combine(consumer, "sample");
			framework = [$"-p:SampleTargetFramework=net{sdk}",];

			Directory.CreateDirectory(consumer);

			await File.WriteAllTextAsync(
				Path.Combine(consumer, "global.json"),
				$$"""{ "sdk": { "version": "{{sdk}}.100", "rollForward": "latestFeature" } }""",
				cancellationToken);

			// MSBuild names the SDK it loads for the sample, so a run on another one fails here
			string loaded = await DotNet.RunAsync(
				consumer,
				cancellationToken,
				"msbuild",
				Repository.Sample,
				"-getProperty:NETCoreSdkVersion");

			if (!loaded.TrimStart().StartsWith($"{sdk}.", StringComparison.Ordinal))
			{
				throw new InvalidOperationException($"The sample builds with the SDK {loaded.Trim()}, the run asks for {sdk}.");
			}
		}

		// The nupkg is extracted below artifacts and every other package is read from the machine's packages folder
		await DotNet.RunAsync(
			consumer,
			cancellationToken,
			[
				"publish",
				Repository.Sample,
				"--configuration",
				"Release",
				"--artifacts-path",
				artifacts,
				"--output",
				publish,
				"-p:UsePackedPackage=true",
				$"-p:MicromarkPackageVersion={version}",
				$"-p:RestorePackagesPath={packages}",
				$"-p:RestoreFallbackFolders={MachinePackagesFolder}",
				.. framework,
			]);

		return WebApplication.CreateSlimBuilder(
			new WebApplicationOptions { ContentRootPath = publish, WebRootPath = Path.Combine(publish, "wwwroot"), });
	}
}