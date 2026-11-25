using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The sample's files served on a port of its own
public abstract class SampleFixture : IAsyncLifetime
{
	private WebApplication? app;

	public string BaseUrl { get; private set; } = string.Empty;

	public async ValueTask DisposeAsync()
	{
		if (this.app is not null)
		{
			await this.app.DisposeAsync();
		}

		GC.SuppressFinalize(this);
	}

	public async ValueTask InitializeAsync()
	{
		using CancellationTokenSource cancellationTokenSource = new(TimeSpan.FromMinutes(10));

		WebApplicationBuilder builder = await CreateBuilderAsync(cancellationTokenSource.Token);

		builder.WebHost.UseUrls("http://127.0.0.1:0");
		builder.Logging.ClearProviders();

		this.app = builder.Build();
		this.app.UseDefaultFiles();

		// The runtime's .dat and .blat files have no content type
		this.app.UseStaticFiles(new StaticFileOptions { ServeUnknownFileTypes = true, });

		await this.app.StartAsync(cancellationTokenSource.Token);

		BaseUrl = this.app.Urls.Single();
	}

	// The host whose web root holds the sample's files
	protected abstract Task<WebApplicationBuilder> CreateBuilderAsync(CancellationToken cancellationToken);
}