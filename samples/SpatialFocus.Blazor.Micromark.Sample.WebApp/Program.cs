using SpatialFocus.Blazor.Micromark;
using SpatialFocus.Blazor.Micromark.Sample.WebApp.Client;
using SpatialFocus.Blazor.Micromark.Sample.WebApp.Components;
using SpatialFocus.Blazor.Micromark.Server.Jint;
using SpatialFocus.Blazor.Micromark.Server.V8;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddInteractiveWebAssemblyComponents();

// --Server: static, the default, renders the passes without interactivity on the server, all the interactive ones as
// well, off leaves every pass to the browser. --Engine: jint, the default, or v8. The client registers its own
bool interactive = builder.Configuration["Server"] == "all";

switch (builder.Configuration["Server"], builder.Configuration["Engine"])
{
	case ("off", _):
		builder.Services.AddMicromark();
		break;

	case (_, "v8"):
		builder.Services.AddMicromarkV8(interactive);
		break;

	default:
		builder.Services.AddMicromarkJint(interactive);
		break;
}

WebApplication app = builder.Build();

app.MapStaticAssets();

app.MapRazorComponents<App>()
	.AddInteractiveServerRenderMode()
	.AddInteractiveWebAssemblyRenderMode()
	.AddAdditionalAssemblies(typeof(Example).Assembly);

await app.RunAsync();