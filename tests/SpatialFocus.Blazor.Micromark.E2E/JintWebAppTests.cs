using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample as AddMicromarkJint sets it up: Jint renders the passes without interactivity, the browser the others
[Collection(JintWebAppCollection.Name)]
[Trait("Tier", "Build")]
public sealed class JintWebAppTests(JintWebAppFixture sample) : PageTest
{
	private const string Rendered = "<h1>Hello <em>world</em></h1>\n<p><del>gone</del></p>";

	private ILocator Html => Page.GetByTestId("html");

	private ILocator Renderer => Page.GetByTestId("renderer");

	[Fact]
	public async Task ChangedMarkdownIsRenderedByTheBrowserAfterTheHandOver()
	{
		List<string> bundleRequests = WatchBundleRequests();

		await Page.GotoAsync(Url("server"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		// The interactive pass started with the HTML of the prerender pass and asked nobody
		Assert.Empty(bundleRequests);

		await Page.GetByTestId("markdown").FillAsync("## Changed");

		await Expect(Html.Locator("h2")).ToHaveTextAsync("Changed");
		await Expect(Html.Locator("h1")).ToHaveCountAsync(0);

		Assert.NotEmpty(bundleRequests);
	}

	[Fact]
	public async Task InteractiveAutoNeverShowsTheElementEmpty()
	{
		await Page.AddInitScriptAsync(LostContent.Record);
		await Page.GotoAsync(Url("auto"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));

		// The first visit downloads the WebAssembly runtime, which the next one starts with
		await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
		await Page.ReloadAsync();

		await Expect(Renderer).ToHaveTextAsync("WebAssembly");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));
	}

	[Fact]
	public async Task JintAndTheBrowserRenderTheSameHtml()
	{
		await Page.GotoAsync(Url("static"));

		string jint = await InnerHtmlAsync();

		await Page.GotoAsync(Url("webassembly/no-prerendering"));
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.Equal(Rendered, jint);
		Assert.Equal(jint, await InnerHtmlAsync());
	}

	[Fact]
	public async Task LongMarkdownBeyondTheBudgetIsRenderedAgain()
	{
		List<string> bundleRequests = WatchBundleRequests();

		await Page.GotoAsync(Url("server/long/varied"));

		// Too much handed-over HTML keeps the connection from starting
		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.NotEmpty(bundleRequests);
	}

	[Fact]
	public async Task LongMarkdownThatCompressesIsHandedOver()
	{
		List<string> bundleRequests = WatchBundleRequests();

		await Page.AddInitScriptAsync(LostContent.Record);
		await Page.GotoAsync(Url("server/long/repetitive"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("li")).ToHaveCountAsync(200);

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));
		Assert.Empty(bundleRequests);
	}

	[Theory]
	[InlineData("server", "Server")]
	[InlineData("webassembly", "WebAssembly")]
	public async Task TheInteractivePassNeverShowsTheElementEmpty(string path, string renderer)
	{
		await Page.AddInitScriptAsync(LostContent.Record);
		await Page.GotoAsync(Url(path));

		await Expect(Renderer).ToHaveTextAsync(renderer);
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));
	}

	[Fact]
	public async Task TheSameTextTwiceIsHandedToBothComponents()
	{
		List<string> bundleRequests = WatchBundleRequests();

		await Page.AddInitScriptAsync(LostContent.Record);
		await Page.GotoAsync(Url("server/twice"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Page.GetByTestId("first").Locator("h1 em")).ToHaveTextAsync("world");
		await Expect(Page.GetByTestId("second").Locator("h1 em")).ToHaveTextAsync("world");

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));
		Assert.Empty(bundleRequests);
	}

	[Theory]
	[InlineData("static")]
	[InlineData("server")]
	[InlineData("server/twice")]
	[InlineData("webassembly")]
	[InlineData("auto")]
	public async Task TheServersResponseHoldsTheHtml(string path)
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(Url(path));

		Assert.Contains(Rendered, await response.TextAsync(), StringComparison.Ordinal);
	}

	// Without the comment Blazor puts before markup it tracks
	private async Task<string> InnerHtmlAsync() =>
		(await Html.InnerHTMLAsync()).Replace("<!--!-->", string.Empty, StringComparison.Ordinal);

	private string Url(string path) => new Uri(new Uri(sample.BaseUrl), path).ToString();

	// The browser fetches the bundle the first time it renders
	private List<string> WatchBundleRequests()
	{
		List<string> requests = [];

		Page.Request += (_, request) =>
		{
			if (request.Url.EndsWith("/micromark.js", StringComparison.Ordinal))
			{
				requests.Add(request.Url);
			}
		};

		return requests;
	}
}