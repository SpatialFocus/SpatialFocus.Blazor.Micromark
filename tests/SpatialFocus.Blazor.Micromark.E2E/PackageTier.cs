namespace SpatialFocus.Blazor.Micromark.E2E;

// What the package tests share: the libraries packed as nupkgs once per run, and a sample published against them
internal static class PackageTier
{
	private static readonly Lazy<Task<string>> Packed = new(PackAsync);

	// The source nuget.config calls local
	private static string Feed => Path.Combine(Repository.Root, ".nuget");

	private static string MachinePackagesFolder =>
		Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
			".nuget",
			"packages");

	private static string Packages => Path.Combine(Work, "packages");

	// Apart from the normal build's bin and obj
	private static string Work => Path.Combine(Repository.Root, "artifacts", "package-tier");

	public static async Task<string> NupkgAsync(string id) => Path.Combine(Feed, $"{id}.{await Packed.Value}.nupkg");

	// Returns the publish folder. sdk is the SDK a consumer publishes with, as major and minor such as 10.0, and the
	// repository's when null
	public static async Task<string> PublishAsync(string project, string name, string? sdk, CancellationToken cancellationToken)
	{
		string version = await Packed.Value.WaitAsync(cancellationToken);
		string publish = Path.Combine(Work, "publish", name);

		if (Directory.Exists(publish))
		{
			Directory.Delete(publish, true);
		}

		string consumer = Repository.Root;
		string artifacts = Path.Combine(Work, name);
		string[] framework = [];

		if (sdk is not null)
		{
			// A folder with a global.json of its own, so dotnet runs on the consumer's SDK when started there
			consumer = Path.Combine(Work, $"sdk-{sdk}");
			artifacts = Path.Combine(consumer, name);
			framework = [$"-p:SampleTargetFramework=net{sdk}",];

			Directory.CreateDirectory(consumer);

			await File.WriteAllTextAsync(
				Path.Combine(consumer, "global.json"),
				$$"""{ "sdk": { "version": "{{sdk}}.100", "rollForward": "latestFeature" } }""",
				cancellationToken);

			// MSBuild names the SDK it loads for the sample, so a run on another one fails here
			string loaded = await DotNet.RunAsync(consumer, cancellationToken, "msbuild", project, "-getProperty:NETCoreSdkVersion");

			if (!loaded.TrimStart().StartsWith($"{sdk}.", StringComparison.Ordinal))
			{
				throw new InvalidOperationException($"The sample builds with the SDK {loaded.Trim()}, the run asks for {sdk}.");
			}
		}

		// The nupkgs are extracted below artifacts and every other package is read from the machine's packages folder
		await DotNet.RunAsync(
			consumer,
			cancellationToken,
			[
				"publish",
				project,
				"--configuration",
				"Release",
				"--artifacts-path",
				artifacts,
				"--output",
				publish,
				"-p:UsePackedPackage=true",
				$"-p:MicromarkPackageVersion={version}",
				$"-p:RestorePackagesPath={Packages}",
				$"-p:RestoreFallbackFolders={MachinePackagesFolder}",
				.. framework,
			]);

		return publish;
	}

	// Returns the version the nupkgs carry
	private static async Task<string> PackAsync()
	{
		using CancellationTokenSource cancellationTokenSource = new(TimeSpan.FromMinutes(10));

		Directory.CreateDirectory(Feed);

		foreach (string package in Directory.GetFiles(Feed, "SpatialFocus.Blazor.Micromark.*.nupkg"))
		{
			File.Delete(package);
		}

		string[] extracted =
		[
			"spatialfocus.blazor.micromark", "spatialfocus.blazor.micromark.server.jint", "spatialfocus.blazor.micromark.server.v8",
		];

		foreach (string id in extracted)
		{
			if (Directory.Exists(Path.Combine(Packages, id)))
			{
				Directory.Delete(Path.Combine(Packages, id), true);
			}
		}

		// A version of its own per run, so no restore answers from an earlier run's package
		string version = FormattableString.Invariant($"0.0.0-local.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}");

		// Without symbol packages, which no test reads and the cleanup above would leave in the feed
		foreach (string library in (string[])[Repository.Library, Repository.JintLibrary, Repository.V8Library,])
		{
			await DotNet.RunAsync(
				Repository.Root,
				cancellationTokenSource.Token,
				"pack",
				library,
				"--configuration",
				"Release",
				"--artifacts-path",
				Path.Combine(Work, "library"),
				"--output",
				Feed,
				$"-p:Version={version}",
				"-p:IncludeSymbols=false");
		}

		return version;
	}
}