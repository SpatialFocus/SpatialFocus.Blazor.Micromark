using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The sample as the tests' build left it, with the library as a project reference
public sealed class BuiltSampleFixture : SampleFixture
{
	// Written into the assembly by the project file, from its reference to the sample
	private static string SampleAssembly =>
		typeof(BuiltSampleFixture).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(x => x.Key == "SampleAssembly").Value ??
		throw new InvalidOperationException("The tests were built without the sample.");

	protected override Task<WebApplicationBuilder> CreateBuilderAsync(CancellationToken cancellationToken)
	{
		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();

		// The build's manifest, which maps each route to its file in the projects' wwwroot and obj folders
		builder.Configuration[WebHostDefaults.StaticWebAssetsKey] = Path.ChangeExtension(SampleAssembly, ".staticwebassets.runtime.json");
		builder.WebHost.UseStaticWebAssets();

		return Task.FromResult(builder);
	}
}