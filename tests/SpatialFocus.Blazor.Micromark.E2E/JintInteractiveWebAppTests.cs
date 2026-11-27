using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample with AddMicromarkJint(interactive: true): Jint renders every pass on the server
[Collection(JintInteractiveWebAppCollection.Name)]
[Trait("Tier", "Build")]
public sealed class JintInteractiveWebAppTests(JintInteractiveWebAppFixture sample) : PageTest
{
	private ILocator Html => Page.GetByTestId("html");

	private ILocator Renderer => Page.GetByTestId("renderer");

	[Fact]
	public async Task AnotherTextInTheInteractivePassIsRenderedOnTheServer()
	{
		await Page.AddInitScriptAsync(LostContent.Record);
		await Page.GotoAsync(Url("server/differs/text"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1")).ToHaveTextAsync("Interactive");

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));
	}

	[Fact]
	public async Task ChangedMarkdownIsRenderedOnTheServer()
	{
		List<string> bundleRequests = [];

		Page.Request += (_, request) =>
		{
			if (request.Url.EndsWith("/micromark.js", StringComparison.Ordinal))
			{
				bundleRequests.Add(request.Url);
			}
		};

		await Page.GotoAsync(Url("server"));

		await Expect(Renderer).ToHaveTextAsync("Server");

		await Page.GetByTestId("markdown").FillAsync("## Changed");

		await Expect(Html.Locator("h2")).ToHaveTextAsync("Changed");

		Assert.Empty(bundleRequests);
	}

	[Fact]
	public async Task InteractiveServerShowsTheHtmlWithTheFirstRender()
	{
		await Page.AddInitScriptAsync(FirstRender.Record);
		await Page.GotoAsync(Url("server/no-prerendering"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.Contains("<h1>Hello <em>world</em></h1>", await Page.EvaluateAsync<string>(FirstRender.Recorded), StringComparison.Ordinal);
	}

	[Fact]
	public async Task LongMarkdownBeyondTheBudgetNeverShowsTheElementEmpty()
	{
		await Page.AddInitScriptAsync(LostContent.Record);
		await Page.GotoAsync(Url("server/long/varied"));

		// Jint renders the interactive pass with its first render, with nothing handed over
		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));
	}

	private string Url(string path) => new Uri(new Uri(sample.BaseUrl), path).ToString();
}