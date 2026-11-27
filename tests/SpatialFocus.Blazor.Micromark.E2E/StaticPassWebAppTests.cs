using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample as a server package sets it up: its engine renders the passes without interactivity, the browser the
// others. A class per engine runs these
public abstract partial class StaticPassWebAppTests(WebAppSampleFixture sample) : PageTest
{
	private const string Rendered = "<h1>Hello <em>world</em></h1>\n<p><del>gone</del></p>";

	private ILocator Html => Page.GetByTestId("html");

	private ILocator Renderer => Page.GetByTestId("renderer");

	[Fact]
	public async Task AnotherTextInTheInteractivePassIsRenderedAgain()
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(Url("server/differs/text"));

		Assert.Contains("<h1>Prerendered</h1>", await response.TextAsync(), StringComparison.Ordinal);

		await Page.GotoAsync(Url("server/differs/text"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1")).ToHaveTextAsync("Interactive");
	}

	// Texts that take more time or memory than the server gives a rendering
	[Theory]
	[InlineData("list", 32)]
	[InlineData("table", 2048)]
	[InlineData("links", 2048)]
	[InlineData("prose", 2048)]
	public async Task ATextBeyondTheServersLimitsFailsItsPageAlone(string kind, int kilobytes)
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(
			Url($"large/{kind}/{kilobytes}"),
			new APIRequestContextOptions { Timeout = 60000, });

		Assert.Equal(500, response.Status);

		IAPIResponse next = await Page.APIRequest.GetAsync(Url("static"));

		Assert.Contains(Rendered, await next.TextAsync(), StringComparison.Ordinal);
	}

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

	// Markdown that leans on the engine's regular expressions and Unicode strings: GFM's constructs, letters outside ASCII,
	// character references, raw HTML and URLs, by default and allowed
	[Theory]
	[InlineData("| a | b |\n| - | :-: |\n| 1 | 2 |", true, false, false)]
	[InlineData("- [x] done\n- [ ] open\n\n~~gone~~ www.example.com", true, false, false)]
	[InlineData("- [x] done\n- [ ] open\n\n~~gone~~ www.example.com", false, false, false)]
	[InlineData("Text[^1] and more[^note].\n\n[^1]: First\n[^note]: Second", true, false, false)]
	[InlineData("# Gr\u00FC\u00DFe \u4F60\u597D \uD83C\uDF89\n\n*\u00E9mphasis* \u2014 \u201Cquotes\u201D", true, false, false)]
	[InlineData("&copy; &amp; &#35; &#x1F600; &notanentity; < > \" '", true, false, false)]
	[InlineData("<script>alert(1)</script>\n\n<b>bold</b> and <span onclick=\"x()\">inline</span>", true, false, false)]
	[InlineData("<div class=\"box\"><b>bold</b></div>\n\ntext <span>inline</span>\n\n<!-- comment -->", true, true, false)]
	[InlineData("[x](javascript:alert(1)) ![y](data:text/html,hi) <vbscript:x> [z](HTTPS://example.com/)", true, false, false)]
	[InlineData("[x](javascript:alert(1)) ![y](data:text/html,hi) <vbscript:x> [z](HTTPS://example.com/)", true, false, true)]
	[InlineData("[a](<https://example.com/\u00E4 b?q=1&r=2> \"title & more\")", true, false, false)]
	[InlineData("```html\n<p>&amp;</p>\n```\n\n    indented <code>", true, false, false)]
	public async Task TheServerAndTheBrowsersBundleRenderTheSameHtml(string markdown, bool gfm, bool html, bool protocol)
	{
		string query = $"parity?markdown={Uri.EscapeDataString(markdown)}&gfm={gfm}&html={html}&protocol={protocol}";

		// The response's text, since a browser would parse the HTML and write it back in its own form
		string response = await (await Page.APIRequest.GetAsync(Url(query))).TextAsync();

		Match server = ParityHtml().Match(response);

		Assert.True(server.Success);

		await Page.GotoAsync(Url(string.Empty));

		string browser = await Page.EvaluateAsync<string>(
			"""
			async ([path, markdown, gfm, html, protocol]) =>
				(await import(new URL(path, document.baseURI).href)).render(markdown, gfm, html, protocol)
			""",
			new object[] { "_content/SpatialFocus.Blazor.Micromark/micromark.js", markdown, gfm, html, protocol, });

		Assert.NotEmpty(browser);
		Assert.Equal(browser, server.Groups[1].Value);
	}

	[Fact]
	public async Task TheServerAndTheBrowserRenderTheSameHtml()
	{
		await Page.GotoAsync(Url("static"));

		string server = await InnerHtmlAsync();

		await Page.GotoAsync(Url("webassembly/no-prerendering"));
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.Equal(Rendered, server);
		Assert.Equal(server, await InnerHtmlAsync());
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

	[Fact]
	public async Task OtherOptionsInTheInteractivePassAreRenderedAgain()
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(Url("server/differs/options"));

		Assert.Contains("<p><del>gone</del></p>", await response.TextAsync(), StringComparison.Ordinal);

		await Page.GotoAsync(Url("server/differs/options"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("p")).ToHaveTextAsync("~~gone~~");
		await Expect(Html.Locator("del")).ToHaveCountAsync(0);
	}

	[Fact]
	public async Task TextsBeyondTheServersLimitsAtOnceFailTheirPagesAlone()
	{
		IAPIResponse[] responses = await Task.WhenAll(
			Enumerable.Range(0, 8).Select(_ => Page.APIRequest.GetAsync(
				Url("large/table/2048"),
				new APIRequestContextOptions { Timeout = 60000, })));

		Assert.All(responses, response => Assert.Equal(500, response.Status));

		IAPIResponse next = await Page.APIRequest.GetAsync(Url("static"));

		Assert.Contains(Rendered, await next.TextAsync(), StringComparison.Ordinal);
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

	// The parity page's HTML between the component's element and the rule after it
	[GeneratedRegex(@"data-testid=""html"">(.*)</div>\s*<hr data-testid=""end""", RegexOptions.Singleline)]
	private static partial Regex ParityHtml();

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