using Microsoft.Extensions.DependencyInjection;

namespace SpatialFocus.Blazor.Micromark.Server.V8.Tests;

public sealed class ServiceCollectionExtensionsTests
{
	[Fact]
	public void ASecondCallLeavesOneRenderer()
	{
		ServiceCollection services = new();

		services.AddMicromarkV8();
		services.AddMicromarkV8(true);

		Assert.Single(services, service => service.ServiceType == typeof(IMarkdownRenderer));
	}

	[Fact]
	public async Task TheLastCallSetsTheLimits()
	{
		ServiceCollection services = new();

		// A time that ends the rendering of the nested list items below
		services.AddMicromarkV8(true, options => options.Timeout = TimeSpan.FromMilliseconds(20));
		services.AddMicromarkV8(true, options => options.Timeout = Timeout.InfiniteTimeSpan);

		await using ServiceProvider serviceProvider = services.BuildServiceProvider();

		IMarkdownRenderer renderer = serviceProvider.GetRequiredService<IMarkdownRenderer>();

		string html = await renderer.RenderAsync(
			string.Concat(Enumerable.Repeat("- ", 2000)) + "a",
			cancellationToken: TestContext.Current.CancellationToken);

		Assert.StartsWith("<ul>", html, StringComparison.Ordinal);
	}
}