using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

// Run once per fixture, by BuiltSampleMarkdownTests and PackedSampleMarkdownTests
public abstract class MarkdownTests(SampleFixture sample) : PageTest
{
	// Records the component's element as Blazor adds it to the page, with the HTML where it came with the first render
	private const string RecordFirstRender = """
		new MutationObserver(() => {
			const element = document.querySelector('[data-testid="html"]');

			if (element && window.firstRender === undefined) {
				window.firstRender = element.innerHTML;
			}
		}).observe(document, { childList: true, subtree: true });
		""";

	private ILocator Html => Page.GetByTestId("html");

	[Fact]
	public async Task DangerousHtmlIsEscapedUnlessAllowed()
	{
		await Page.GotoAsync(sample.BaseUrl);
		await Page.GetByTestId("markdown").FillAsync("<b>bold</b>");

		await Expect(Html).ToHaveTextAsync("<b>bold</b>");

		await Page.GetByTestId("allow-dangerous-html").CheckAsync();

		await Expect(Html.Locator("b")).ToHaveTextAsync("bold");
	}

	[Fact]
	public async Task DangerousProtocolsAreDroppedUnlessAllowed()
	{
		await Page.GotoAsync(sample.BaseUrl);
		await Page.GetByTestId("markdown").FillAsync("[link](javascript:alert(1))");

		await Expect(Html.Locator("a")).ToHaveAttributeAsync("href", string.Empty);

		await Page.GetByTestId("allow-dangerous-protocol").CheckAsync();

		await Expect(Html.Locator("a")).ToHaveAttributeAsync("href", "javascript:alert(1)");
	}

	[Fact]
	public async Task EditingTheMarkdownUpdatesTheHtml()
	{
		await Page.GotoAsync(sample.BaseUrl);
		await Page.GetByTestId("markdown").FillAsync("## Changed");

		await Expect(Html.Locator("h2")).ToHaveTextAsync("Changed");
		await Expect(Html.Locator("h1")).ToHaveCountAsync(0);
	}

	[Fact]
	public async Task GfmIsRenderedUnlessSwitchedOff()
	{
		await Page.GotoAsync(sample.BaseUrl);

		await Expect(Html.Locator("del")).ToHaveTextAsync("gone");

		await Page.GetByTestId("gfm").UncheckAsync();

		await Expect(Html.Locator("del")).ToHaveCountAsync(0);
		await Expect(Html).ToContainTextAsync("~~gone~~");
	}

	[Fact]
	public async Task TheHtmlComesWithTheFirstRender()
	{
		await Page.AddInitScriptAsync(RecordFirstRender);
		await Page.GotoAsync(sample.BaseUrl);

		await Expect(Html.Locator("h1")).ToHaveTextAsync("Hello world");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.Contains("<h1>Hello <em>world</em></h1>", await Page.EvaluateAsync<string>("window.firstRender"), StringComparison.Ordinal);
	}

	[Fact]
	public async Task WithoutThePreloadTheHtmlComesAfterTheFirstRender()
	{
		// An initializer without callbacks, as in a host that loads none
		await Page.RouteAsync(
			"**/*.lib.module.js",
			route => route.FulfillAsync(new RouteFulfillOptions { ContentType = "text/javascript", Body = "export {};", }));

		await Page.AddInitScriptAsync(RecordFirstRender);
		await Page.GotoAsync(sample.BaseUrl);

		await Expect(Html.Locator("h1")).ToHaveTextAsync("Hello world");

		Assert.DoesNotContain("<h1>", await Page.EvaluateAsync<string>("window.firstRender"), StringComparison.Ordinal);
	}
}