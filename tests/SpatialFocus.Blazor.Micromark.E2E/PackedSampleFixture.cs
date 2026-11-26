using Microsoft.AspNetCore.Builder;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The library packed as a nupkg, the sample published against it and the published wwwroot served as plain files
public sealed class PackedSampleFixture : SampleFixture
{
	// The SDK a consumer publishes the sample with, as major and minor such as 10.0. The workflow sets it per run
	private static string? SampleSdk => Environment.GetEnvironmentVariable("SAMPLE_SDK") is { Length: > 0, } sdk ? sdk : null;

	protected override async Task<WebApplicationBuilder> CreateBuilderAsync(CancellationToken cancellationToken)
	{
		string publish = await PackageTier.PublishAsync(Repository.Sample, "sample", SampleSdk, cancellationToken);

		return WebApplication.CreateSlimBuilder(
			new WebApplicationOptions { ContentRootPath = publish, WebRootPath = Path.Combine(publish, "wwwroot"), });
	}
}