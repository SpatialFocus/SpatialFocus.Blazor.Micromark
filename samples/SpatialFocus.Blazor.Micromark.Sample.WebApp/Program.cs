using SpatialFocus.Blazor.Micromark;
using SpatialFocus.Blazor.Micromark.Sample.WebApp.Client;
using SpatialFocus.Blazor.Micromark.Sample.WebApp.Components;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddInteractiveWebAssemblyComponents();

// For the pages the server renders. The client registers its own
builder.Services.AddMicromark();

WebApplication app = builder.Build();

app.MapStaticAssets();

app.MapRazorComponents<App>()
	.AddInteractiveServerRenderMode()
	.AddInteractiveWebAssemblyRenderMode()
	.AddAdditionalAssemblies(typeof(Example).Assembly);

await app.RunAsync();