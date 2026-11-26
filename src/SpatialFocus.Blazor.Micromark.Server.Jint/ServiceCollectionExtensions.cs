using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpatialFocus.Blazor.Micromark.Server.Jint;

/// <summary>
///     Registers the markdown rendering in Jint.
/// </summary>
public static class ServiceCollectionExtensions
{
	/// <summary>
	///     Registers an <see cref="IMarkdownRenderer" /> that renders with <see cref="JintMarkdownRenderer" /> on the server.
	///     It takes the place of the one <see cref="Micromark.ServiceCollectionExtensions.AddMicromark" /> registers, which
	///     this call includes.
	/// </summary>
	/// <param name="services">The services.</param>
	/// <param name="interactive">
	///     <see langword="false" /> renders the passes without interactivity in Jint and leaves the interactive ones to the
	///     browser. <see langword="true" /> renders those in Jint as well, which saves the trip to the browser on
	///     Interactive Server and takes the server's CPU for every rendering.
	/// </param>
	/// <returns>The same services.</returns>
	public static IServiceCollection AddMicromarkJint(this IServiceCollection services, bool interactive = false)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddMicromark();
		services.TryAddSingleton<JintMarkdownRenderer>();

		if (interactive)
		{
			// A singleton like the renderer it hands out, which a scope would dispose with itself
			services.AddSingleton<IMarkdownRenderer>(serviceProvider => serviceProvider.GetRequiredService<JintMarkdownRenderer>());
		}
		else
		{
			services.AddScoped<IMarkdownRenderer, StaticPassMarkdownRenderer>();
		}

		return services;
	}
}