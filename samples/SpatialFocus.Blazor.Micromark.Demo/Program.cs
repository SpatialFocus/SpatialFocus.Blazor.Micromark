using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SpatialFocus.Blazor.Micromark;
using SpatialFocus.Blazor.Micromark.Demo;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);

// The page is static HTML in index.html, so crawlers read it without JavaScript. Blazor renders the editor alone
builder.RootComponents.Add<Playground>("#playground");

builder.Services.AddMicromark();

await builder.Build().RunAsync();