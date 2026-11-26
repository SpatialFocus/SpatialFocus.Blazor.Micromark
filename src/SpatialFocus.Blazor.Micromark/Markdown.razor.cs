using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace SpatialFocus.Blazor.Micromark;

/// <summary>
///     Shows markdown as HTML in a <c>div</c>, rendered by the registered <see cref="IMarkdownRenderer" />.
/// </summary>
/// <remarks>
///     Where the renderer answers synchronously, the HTML is there with the first render. Otherwise the element stays
///     empty, or keeps the previous HTML, until the answer arrives.
/// </remarks>
public sealed partial class Markdown : ComponentBase, IDisposable
{
	private CancellationTokenSource? cancellation;

	private string html = string.Empty;

	private MarkdownOptions? renderedOptions;

	private string? renderedValue;

	/// <summary>
	///     Gets or sets the attributes of the <c>div</c>, such as <c>class</c>.
	/// </summary>
	[Parameter(CaptureUnmatchedValues = true)]
	public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

	/// <summary>
	///     Gets or sets the options, <see cref="MarkdownOptions.Default" /> when <see langword="null" />.
	/// </summary>
	[Parameter]
	public MarkdownOptions? Options { get; set; }

	/// <summary>
	///     Gets or sets the markdown text.
	/// </summary>
	[Parameter]
	public string? Value { get; set; }

	[Inject]
	private PrerenderedMarkdownState Prerendered { get; set; } = null!;

	[Inject]
	private IMarkdownRenderer Renderer { get; set; } = null!;

	/// <inheritdoc />
	public void Dispose()
	{
		this.cancellation?.Cancel();
		this.cancellation?.Dispose();
	}

	/// <inheritdoc />
	protected override Task OnParametersSetAsync()
	{
		string value = Value ?? string.Empty;
		MarkdownOptions options = Options ?? MarkdownOptions.Default;

		if (value == this.renderedValue && options == this.renderedOptions)
		{
			return Task.CompletedTask;
		}

		bool first = this.renderedValue is null;

		this.renderedValue = value;
		this.renderedOptions = options;

		// An earlier value's answer must not replace this one's
		this.cancellation?.Cancel();
		this.cancellation?.Dispose();
		this.cancellation = null;

		if (value.Length == 0)
		{
			this.html = string.Empty;

			return Task.CompletedTask;
		}

		string? key = PrerenderKey(value, options, first);

		if (key is not null && RendererInfo.IsInteractive && Prerendered.TryGet(key, out string? prerendered))
		{
			this.html = prerendered;

			return Task.CompletedTask;
		}

		this.cancellation = new CancellationTokenSource();

		MarkdownRenderMode mode = RendererInfo.IsInteractive ? MarkdownRenderMode.Interactive : MarkdownRenderMode.Static;

		ValueTask<string> rendering;

		try
		{
			rendering = Renderer.RenderAsync(value, options, mode, this.cancellation.Token);
		}
		catch (InvalidOperationException) when (!RendererInfo.IsInteractive)
		{
			// A renderer that needs the browser has none while the page is prerendered
			return Task.CompletedTask;
		}

		if (rendering.IsCompletedSuccessfully)
		{
			Show(rendering.Result, key);

			return Task.CompletedTask;
		}

		return ShowAsync(rendering, key, this.cancellation.Token);
	}

	// The key under which a prerender pass hands its HTML to the interactive pass that follows it on the server, which asks
	// the browser otherwise. A static page has no second pass, and WebAssembly renders with its first
	private string? PrerenderKey(string value, MarkdownOptions options, bool first)
	{
		bool handsOver = RendererInfo.IsInteractive
			? first && !OperatingSystem.IsBrowser()
			: AssignedRenderMode is InteractiveServerRenderMode or InteractiveAutoRenderMode;

		return handsOver ? PrerenderedMarkdownState.Key(value, options) : null;
	}

	private void Show(string rendered, string? key)
	{
		this.html = rendered;

		if (key is not null && !RendererInfo.IsInteractive)
		{
			Prerendered.Keep(key, rendered);
		}
	}

	private async Task ShowAsync(ValueTask<string> rendering, string? key, CancellationToken cancellationToken)
	{
		try
		{
			string rendered = await rendering;

			if (!cancellationToken.IsCancellationRequested)
			{
				Show(rendered, key);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (InvalidOperationException) when (!RendererInfo.IsInteractive)
		{
		}
	}
}