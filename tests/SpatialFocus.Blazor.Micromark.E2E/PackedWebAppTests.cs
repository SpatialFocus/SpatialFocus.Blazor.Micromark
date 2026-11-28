using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample published against the nupkgs: the engine and its bundle from a server package, the browser's from the
// library. A class per engine runs these
public abstract class PackedWebAppTests(PackedWebAppFixture sample) : PageTest
{
	private const string Rendered = "<h1>Hello <em>world</em></h1>\n<p><del>gone</del></p>";

	private ILocator Html => Page.GetByTestId("html");

	private ILocator Renderer => Page.GetByTestId("renderer");

	[Fact]
	public async Task StaticServerRenderingShowsTheHtml()
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(Url("static"));

		Assert.Contains(Rendered, await response.TextAsync(), StringComparison.Ordinal);
	}

	[Fact]
	public async Task TheInteractivePassStartsWithThePrerenderedHtml()
	{
		List<string> bundleRequests = [];

		Page.Request += (_, request) =>
		{
			if (request.Url.EndsWith("/micromark.js", StringComparison.Ordinal))
			{
				bundleRequests.Add(request.Url);
			}
		};

		await Page.AddInitScriptAsync(LostContent.Record);
		await Page.GotoAsync(Url("server"));

		await Expect(Renderer).ToHaveTextAsync("Server");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");

		Assert.False(await Page.EvaluateAsync<bool>(LostContent.Recorded));
		Assert.Empty(bundleRequests);
	}

	[Fact]
	public async Task WebAssemblyRendersWithTheLibrarysBundle()
	{
		await Page.GotoAsync(Url("webassembly/no-prerendering"));

		await Expect(Renderer).ToHaveTextAsync("WebAssembly");
		await Expect(Html.Locator("h1 em")).ToHaveTextAsync("world");
	}

	private string Url(string path) => new Uri(new Uri(sample.BaseUrl), path).ToString();
}