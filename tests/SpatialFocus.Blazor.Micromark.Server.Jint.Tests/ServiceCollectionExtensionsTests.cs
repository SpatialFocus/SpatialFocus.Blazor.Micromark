using Microsoft.Extensions.DependencyInjection;

namespace SpatialFocus.Blazor.Micromark.Server.Jint.Tests;

public sealed class ServiceCollectionExtensionsTests
{
	[Fact]
	public void ASecondCallLeavesOneRenderer()
	{
		ServiceCollection services = new();

		services.AddMicromarkJint();
		services.AddMicromarkJint(true);

		Assert.Single(services, service => service.ServiceType == typeof(IMarkdownRenderer));
	}

	[Fact]
	public async Task TheLastCallSetsTheTimeout()
	{
		ServiceCollection services = new();

		// A millisecond, which ends the rendering of the nested list items below
		services.AddMicromarkJint(true, options => options.Timeout = TimeSpan.FromMilliseconds(1));
		services.AddMicromarkJint(true, options => options.Timeout = Timeout.InfiniteTimeSpan);

		await using ServiceProvider serviceProvider = services.BuildServiceProvider();

		IMarkdownRenderer renderer = serviceProvider.GetRequiredService<IMarkdownRenderer>();

		string html = await renderer.RenderAsync(
			string.Concat(Enumerable.Repeat("- ", 150)) + "a",
			cancellationToken: TestContext.Current.CancellationToken);

		Assert.StartsWith("<ul>", html, StringComparison.Ordinal);
	}
}