using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

// One page of the Web App sample per render mode, each showing the same markdown, with the browser as the only renderer
[Collection(BrowserOnlyWebAppCollection.Name)]
[Trait("Tier", "Build")]
public sealed class WebAppTests(BrowserOnlyWebAppFixture sample) : PageTest
{
	private ILocator Html => Page.GetByTestId("html");

	private ILocator Renderer => Page.GetByTestId("renderer");

	[Theory]
	[InlineData("auto")]
	[InlineData("auto/no-prerendering")]
	public async Task InteractiveAutoShowsTheHtmlOnTheServerAndOnWebAssembly(string path)
	{
		await Page.GotoAsync(Url(path));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1")).ToHaveTextAsync("Hello world");

		// The first visit downloads the WebAssembly runtime, which the next one starts with
		await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
		await Page.ReloadAsync();

		await Expect(Renderer).ToHaveTextAsync("WebAssembly");
		await Expect(Html.Locator("h1")).ToHaveTextAsync("Hello world");
	}

	[Fact]
	public async Task InteractiveServerFillsThePrerenderedElement()
	{
		await Page.GotoAsync(Url("server"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");
	}

	[Fact]
	public async Task InteractiveServerShowsTheHtmlAfterTheFirstRender()
	{
		await Page.AddInitScriptAsync(FirstRender.Record);
		await Page.GotoAsync(Url("server/no-prerendering"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.DoesNotContain("<h1>", await Page.EvaluateAsync<string>(FirstRender.Recorded), StringComparison.Ordinal);
	}

	[Fact]
	public async Task InteractiveWebAssemblyFillsThePrerenderedElement()
	{
		await Page.GotoAsync(Url("webassembly"));

		await Expect(Renderer).ToHaveTextAsync("WebAssembly");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");
	}

	[Fact]
	public async Task InteractiveWebAssemblyShowsTheHtmlWithTheFirstRender()
	{
		await Page.AddInitScriptAsync(FirstRender.Record);
		await Page.GotoAsync(Url("webassembly/no-prerendering"));

		await Expect(Renderer).ToHaveTextAsync("WebAssembly");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.Contains("<h1>Hello <em>world</em></h1>", await Page.EvaluateAsync<string>(FirstRender.Recorded), StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("server")]
	[InlineData("webassembly")]
	[InlineData("auto")]
	public async Task ThePrerenderedPageHasTheElementEmpty(string path)
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(Url(path));

		Assert.Contains("data-testid=\"html\"></div>", await response.TextAsync(), StringComparison.Ordinal);
	}

	[Fact]
	public async Task StaticServerRenderingLeavesTheElementEmpty()
	{
		await Page.GotoAsync(Url("static"));
		await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);

		await Expect(Renderer).ToHaveTextAsync("Static");
		await Expect(Html).ToBeEmptyAsync();
	}

	[Fact]
	public async Task WithoutThePreloadInteractiveWebAssemblyShowsTheHtmlAfterTheFirstRender()
	{
		// An initializer without callbacks, as in a host that loads none
		await Page.RouteAsync(
			"**/*.lib.module.js",
			route => route.FulfillAsync(new RouteFulfillOptions { ContentType = "text/javascript", Body = "export {};", }));

		await Page.AddInitScriptAsync(FirstRender.Record);
		await Page.GotoAsync(Url("webassembly/no-prerendering"));

		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.DoesNotContain("<h1>", await Page.EvaluateAsync<string>(FirstRender.Recorded), StringComparison.Ordinal);
	}

	private string Url(string path) => new Uri(new Uri(sample.BaseUrl), path).ToString();
}