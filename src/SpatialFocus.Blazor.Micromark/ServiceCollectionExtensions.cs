using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpatialFocus.Blazor.Micromark;

/// <summary>
///     Registers the markdown rendering.
/// </summary>
public static class ServiceCollectionExtensions
{
	/// <summary>
	///     Registers the <see cref="IMarkdownRenderer" /> that runs micromark in the browser, unless one is registered
	///     already.
	/// </summary>
	/// <param name="services">The services.</param>
	/// <returns>The same services.</returns>
	public static IServiceCollection AddMicromark(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		// Under its own type as well, for a renderer that wraps it
		services.TryAddScoped<BrowserMarkdownRenderer>();
		services.TryAddScoped<IMarkdownRenderer>(serviceProvider => serviceProvider.GetRequiredService<BrowserMarkdownRenderer>());

		return services;
	}
}