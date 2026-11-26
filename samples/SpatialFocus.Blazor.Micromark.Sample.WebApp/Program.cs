using SpatialFocus.Blazor.Micromark;
using SpatialFocus.Blazor.Micromark.Sample.WebApp.Client;
using SpatialFocus.Blazor.Micromark.Sample.WebApp.Components;
using SpatialFocus.Blazor.Micromark.Server.Jint;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddInteractiveWebAssemblyComponents();

// The renderer for what the server renders, chosen with --Jint: static, the default, renders the passes without
// interactivity in Jint, all the interactive ones as well, off leaves every pass to the browser. The client registers its own
switch (builder.Configuration["Jint"])
{
	case "off":
		builder.Services.AddMicromark();
		break;

	case "all":
		builder.Services.AddMicromarkJint(interactive: true);
		break;

	default:
		builder.Services.AddMicromarkJint();
		break;
}

WebApplication app = builder.Build();

app.MapStaticAssets();

app.MapRazorComponents<App>()
	.AddInteractiveServerRenderMode()
	.AddInteractiveWebAssemblyRenderMode()
	.AddAdditionalAssemblies(typeof(Example).Assembly);

await app.RunAsync();