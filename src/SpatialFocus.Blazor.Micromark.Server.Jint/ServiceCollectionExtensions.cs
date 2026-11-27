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
	/// <param name="configure">Sets the renderer's limits.</param>
	/// <returns>The same services.</returns>
	public static IServiceCollection AddMicromarkJint(
		this IServiceCollection services,
		bool interactive = false,
		Action<JintMarkdownRendererOptions>? configure = null)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddMicromark();

		JintMarkdownRendererOptions options = new();

		configure?.Invoke(options);

		// In place of an earlier registration, so the last call decides
		services.Replace(ServiceDescriptor.Singleton(_ => new JintMarkdownRenderer(options)));

		if (interactive)
		{
			// A singleton like the renderer it hands out, which a scope would dispose with itself
			services.Replace(
				ServiceDescriptor.Singleton<IMarkdownRenderer>(serviceProvider =>
					serviceProvider.GetRequiredService<JintMarkdownRenderer>()));
		}
		else
		{
			services.Replace(ServiceDescriptor.Scoped<IMarkdownRenderer, StaticPassMarkdownRenderer>());
		}

		return services;
	}
}