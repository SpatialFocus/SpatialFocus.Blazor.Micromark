# SpatialFocus.Blazor.Micromark

A Blazor component that renders markdown in the browser with [micromark](https://github.com/micromark/micromark).

[![CI](https://github.com/SpatialFocus/SpatialFocus.Blazor.Micromark/actions/workflows/ci.yml/badge.svg)](https://github.com/SpatialFocus/SpatialFocus.Blazor.Micromark/actions/workflows/ci.yml)

It renders [CommonMark](https://commonmark.org) and GitHub Flavored Markdown (tables, strikethrough, task lists,
autolinks and footnotes), and escapes HTML in the markdown by default. micromark comes inside the package as one
JavaScript file of about 20 KB compressed.

## Installation

```console
dotnet add package SpatialFocus.Blazor.Micromark
```

The package targets .NET 10 and .NET 11.

## Usage

Register the renderer in `Program.cs`:

```csharp
using SpatialFocus.Blazor.Micromark;

builder.Services.AddMicromark();
```

Show markdown with the component. Attributes such as `class` go to the `div` it renders:

```razor
@using SpatialFocus.Blazor.Micromark

<Markdown Value="@text" class="notes" />
```

Or inject `IMarkdownRenderer` and render in code:

```csharp
string html = await renderer.RenderAsync("# Hello *world*");
```

## Options

`MarkdownOptions` goes to the component's `Options` parameter or to `RenderAsync`.

| Option | Default | Effect |
|---|---|---|
| `Gfm` | on | Renders GitHub Flavored Markdown on top of CommonMark. |
| `AllowDangerousHtml` | off | HTML in the markdown reaches the output as HTML. Off, it is escaped. |
| `AllowDangerousProtocol` | off | Links and images keep URLs of any protocol, such as `javascript:`. Off, such a URL is dropped. |

> [!WARNING]
> `AllowDangerousHtml` and `AllowDangerousProtocol` pass the markdown's HTML and URLs on unsanitized. Switch them on for
> markdown from a trusted source alone.

```razor
<Markdown Value="@text" Options="@(new MarkdownOptions { Gfm = false })" />
```

## Hosting models

A JavaScript initializer in the package loads micromark before Blazor starts. On WebAssembly the component then renders
synchronously, and the HTML is there with its first render. Where the initializer did not run, the renderer loads
micromark on first use and the component shows the HTML once it arrives.

| Hosting model | Behaviour | Tested |
|---|---|:---:|
| Standalone WebAssembly | HTML with the first render | :white_check_mark: |
| Blazor Web App, Interactive WebAssembly | HTML with the first render | :white_check_mark: |
| Blazor Web App, Interactive Server | HTML after the first render, rendered in the browser | :white_check_mark: |
| Blazor Web App, Interactive Auto | As Interactive Server on the first visit, as Interactive WebAssembly after it | :white_check_mark: |
| Prerendering | Empty in the prerendered page, filled once the component is interactive | :white_check_mark: |
| Static server rendering | Stays empty | :white_check_mark: |
| Blazor Hybrid | HTML after the first render | :x: |

For prerendering and static server rendering, register an `IMarkdownRenderer` of your own that runs on the server, with
Markdig for example. Your registration replaces the package's, before or after `AddMicromark`.

On Interactive Server the HTML comes back from the browser over SignalR, whose incoming messages are limited to 32 KB
by default. Markdown that renders to more needs a higher limit:

```csharp
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 64 * 1024);
```

## Third-party notices

The JavaScript file bundles micromark and its dependencies, all under the MIT license. Their versions and license texts
are in `THIRD-PARTY-NOTICES.txt`, which comes with the package and which an app serves beside the file at
`_content/SpatialFocus.Blazor.Micromark/THIRD-PARTY-NOTICES.txt`.

## License

The package is released under the [MIT license](https://github.com/SpatialFocus/SpatialFocus.Blazor.Micromark/blob/main/LICENSE).

----

Made with :heart: by [Spatial Focus](https://spatial-focus.net/)