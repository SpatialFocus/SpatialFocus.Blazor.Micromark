using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SpatialFocus.Blazor.Micromark;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddMicromark();

await builder.Build().RunAsync();