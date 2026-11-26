using System.Diagnostics;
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

		services.AddMicromarkJint(true);
		services.AddMicromarkJint(true, TimeSpan.FromMilliseconds(100));

		await using ServiceProvider serviceProvider = services.BuildServiceProvider();

		IMarkdownRenderer renderer = serviceProvider.GetRequiredService<IMarkdownRenderer>();
		string slow = string.Concat(Enumerable.Repeat("- ", 2000)) + "a";
		Stopwatch watch = Stopwatch.StartNew();

		await Assert.ThrowsAsync<TimeoutException>(async () => await renderer.RenderAsync(
			slow,
			cancellationToken: TestContext.Current.CancellationToken));

		// Well below the five seconds of the first call
		Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));
	}
}