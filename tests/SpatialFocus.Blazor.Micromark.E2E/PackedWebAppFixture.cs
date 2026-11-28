namespace SpatialFocus.Blazor.Micromark.E2E;

// The libraries packed as nupkgs and the Web App sample published against them, run from its publish folder with a server
// package for the passes without interactivity. Published by the repository's SDK alone: the sample's App.razor needs .NET 11
public abstract class PackedWebAppFixture : WebAppSampleFixture
{
	// One publish for the fixtures of both engines, with a time bound of its own since neither's token may end it
	private static readonly Lazy<Task<string>> Published = new(PublishAsync);

	protected override string HostEnvironment => "Production";

	protected override string Server => "static";

	protected override async Task<string> FindAssemblyAsync(CancellationToken cancellationToken) =>
		Path.Combine(await Published.Value.WaitAsync(cancellationToken), "SpatialFocus.Blazor.Micromark.Sample.WebApp.dll");

	private static async Task<string> PublishAsync()
	{
		using CancellationTokenSource cancellationTokenSource = new(TimeSpan.FromMinutes(10));

		return await PackageTier.PublishAsync(Repository.WebAppSample, "webapp", null, cancellationTokenSource.Token);
	}
}