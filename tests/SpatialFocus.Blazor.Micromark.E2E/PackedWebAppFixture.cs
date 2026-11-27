namespace SpatialFocus.Blazor.Micromark.E2E;

// The libraries packed as nupkgs and the Web App sample published against them, run from its publish folder with Jint
// for the passes without interactivity. Published by the repository's SDK alone: the sample's App.razor needs .NET 11
public sealed class PackedWebAppFixture : WebAppSampleFixture
{
	protected override string HostEnvironment => "Production";

	protected override string Server => "static";

	protected override async Task<string> FindAssemblyAsync(CancellationToken cancellationToken) =>
		Path.Combine(
			await PackageTier.PublishAsync(Repository.WebAppSample, "webapp", null, cancellationToken),
			"SpatialFocus.Blazor.Micromark.Sample.WebApp.dll");
}