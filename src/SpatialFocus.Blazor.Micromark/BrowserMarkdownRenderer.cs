using System.Diagnostics.CodeAnalysis;
using Microsoft.JSInterop;

namespace SpatialFocus.Blazor.Micromark;

/// <summary>
///     Renders markdown with micromark in the browser, through JavaScript interop.
/// </summary>
/// <remarks>
///     On WebAssembly the rendering is synchronous once the package's JavaScript initializer has loaded micromark.
///     Elsewhere it awaits the browser. Static server rendering and prerendering reach none, so a rendering in
///     <see cref="MarkdownRenderMode.Static" /> returns an empty string.
/// </remarks>
/// <param name="js">The JavaScript runtime of the component's scope.</param>
public sealed class BrowserMarkdownRenderer(IJSRuntime js) : IMarkdownRenderer, IAsyncDisposable
{
	private const string BundlePath = "./_content/SpatialFocus.Blazor.Micromark/micromark.js";

	// Set by SpatialFocus.Blazor.Micromark.lib.module.js before Blazor starts
	private const string PreloadedRender = "SpatialFocusBlazorMicromark.render";

	private bool disposed;

	private IJSObjectReference? module;

	private bool preloaded = js is IJSInProcessRuntime;

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		this.disposed = true;

		if (this.module is null)
		{
			return;
		}

		try
		{
			await this.module.DisposeAsync();
		}
		catch (JSDisconnectedException)
		{
			// The circuit is gone and its module with it
		}
	}

	/// <inheritdoc />
	[UnconditionalSuppressMessage(
		"Trimming",
		"IL2026:RequiresUnreferencedCode",
		Justification = "The arguments are a string and three booleans, and the result is a string.")]
	public ValueTask<string> RenderAsync(
		string markdown,
		MarkdownOptions? options = null,
		MarkdownRenderMode mode = MarkdownRenderMode.Default,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(markdown);
		ObjectDisposedException.ThrowIf(this.disposed, this);

		if (mode == MarkdownRenderMode.Static)
		{
			return ValueTask.FromResult(string.Empty);
		}

		options ??= MarkdownOptions.Default;

		if (this.preloaded)
		{
			try
			{
				return ValueTask.FromResult(
					((IJSInProcessRuntime)js).Invoke<string>(
						PreloadedRender,
						markdown,
						options.Gfm,
						options.AllowDangerousHtml,
						options.AllowDangerousProtocol));
			}
			catch (JSException)
			{
				// The initializer did not run. A rendering that failed for another reason fails again below
				this.preloaded = false;
			}
		}

		return RenderWithModuleAsync(markdown, options, cancellationToken);
	}

	private async ValueTask<string> RenderWithModuleAsync(string markdown, MarkdownOptions options, CancellationToken cancellationToken)
	{
		try
		{
			this.module ??= await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, BundlePath);

			return await this.module.InvokeAsync<string>(
				"render",
				cancellationToken,
				markdown,
				options.Gfm,
				options.AllowDangerousHtml,
				options.AllowDangerousProtocol);
		}
		catch (JSDisconnectedException)
		{
			// The circuit is gone and nobody is left to show the HTML to
			return string.Empty;
		}
	}
}