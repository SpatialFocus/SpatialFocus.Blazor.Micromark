using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(PackageCollection.Name)]
public sealed class PackageSmokeTests(PackedSampleFixture sample) : PageTest
{
	private const string BundlePath = "_content/SpatialFocus.Blazor.Micromark/micromark.js";

	[Fact]
	public async Task TheBundleFromTheNupkgRendersInThePublishedApp()
	{
		await Page.GotoAsync(sample.BaseUrl);
		await Expect(Page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Level = 1, })).ToBeVisibleAsync();

		string html = await Page.EvaluateAsync<string>(
			"async path => (await import(new URL(path, document.baseURI).href)).render('# Hello *world*\\n\\n~~gone~~')",
			PackageSmokeTests.BundlePath);

		Assert.Equal("<h1>Hello <em>world</em></h1>\n<p><del>gone</del></p>", html);
	}

	[Fact]
	public async Task TheBundleIsServedAsJavaScript()
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(new Uri(new Uri(sample.BaseUrl), PackageSmokeTests.BundlePath).ToString());

		Assert.Equal(200, response.Status);
		Assert.StartsWith("text/javascript", response.Headers["content-type"], StringComparison.Ordinal);
	}
}