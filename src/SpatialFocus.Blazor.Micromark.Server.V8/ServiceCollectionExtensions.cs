using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpatialFocus.Blazor.Micromark.Server.V8;

/// <summary>
///     Registers the markdown rendering in V8.
/// </summary>
public static class ServiceCollectionExtensions
{
	/// <summary>
	///     Registers an <see cref="IMarkdownRenderer" /> that renders with <see cref="V8MarkdownRenderer" /> on the server.
	///     It takes the place of the one <see cref="Micromark.ServiceCollectionExtensions.AddMicromark" /> registers, which
	///     this call includes.
	/// </summary>
	/// <param name="services">The services.</param>
	/// <param name="interactive">
	///     <see langword="false" /> renders the passes without interactivity in V8 and leaves the interactive ones to the
	///     browser. <see langword="true" /> renders those in V8 as well, which saves the trip to the browser on
	///     Interactive Server and takes the server's CPU and memory for every rendering.
	/// </param>
	/// <param name="configure">Sets the renderer's limits.</param>
	/// <returns>The same services.</returns>
	public static IServiceCollection AddMicromarkV8(
		this IServiceCollection services,
		bool interactive = false,
		Action<V8MarkdownRendererOptions>? configure = null)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddMicromark();

		V8MarkdownRendererOptions options = new();

		configure?.Invoke(options);

		// In place of an earlier registration, so the last call decides
		services.Replace(ServiceDescriptor.Singleton(_ => new V8MarkdownRenderer(options)));

		if (interactive)
		{
			// A singleton like the renderer it hands out, which a scope would dispose with itself
			services.Replace(
				ServiceDescriptor.Singleton<IMarkdownRenderer>(serviceProvider =>
					serviceProvider.GetRequiredService<V8MarkdownRenderer>()));
		}
		else
		{
			services.Replace(ServiceDescriptor.Scoped<IMarkdownRenderer, StaticPassMarkdownRenderer>());
		}

		return services;
	}
}