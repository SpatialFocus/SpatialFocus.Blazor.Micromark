using Microsoft.JSInterop;

namespace SpatialFocus.Blazor.Micromark.Tests;

public sealed class BrowserMarkdownRendererTests
{
	[Fact]
	public async Task AStaticPassGetsNothingAndAsksNoBrowser()
	{
		await using BrowserMarkdownRenderer renderer = new(new NoBrowser());

		string html = await renderer.RenderAsync(
			"# Hello *world*",
			mode: MarkdownRenderMode.Static,
			cancellationToken: TestContext.Current.CancellationToken);

		Assert.Empty(html);
	}

	// As Blazor's runtime answers while a page is rendered on the server
	private sealed class NoBrowser : IJSRuntime
	{
		public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
			throw new InvalidOperationException("JavaScript interop calls cannot be issued at this time.");

		public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
			throw new InvalidOperationException("JavaScript interop calls cannot be issued at this time.");
	}
}