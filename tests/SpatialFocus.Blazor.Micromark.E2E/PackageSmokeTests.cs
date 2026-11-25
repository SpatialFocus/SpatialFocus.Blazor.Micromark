using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(PackageCollection.Name)]
[Trait("Tier", "Package")]
public sealed class PackageSmokeTests(PackedSampleFixture sample) : PageTest
{
	private const string BundlePath = "_content/SpatialFocus.Blazor.Micromark/micromark.js";

	private const string NoticesPath = "_content/SpatialFocus.Blazor.Micromark/THIRD-PARTY-NOTICES.txt";

	[Fact]
	public async Task TheBundleFromTheNupkgRendersInThePublishedApp()
	{
		await Page.GotoAsync(sample.BaseUrl);
		await Expect(Page.GetByTestId("title")).ToBeVisibleAsync();

		string html = await Page.EvaluateAsync<string>(
			"async path => (await import(new URL(path, document.baseURI).href)).render('# Hello *world*\\n\\n~~gone~~')",
			BundlePath);

		Assert.Equal("<h1>Hello <em>world</em></h1>\n<p><del>gone</del></p>", html);
	}

	[Fact]
	public async Task TheBundleIsServedAsJavaScript()
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(new Uri(new Uri(sample.BaseUrl), BundlePath).ToString());

		Assert.Equal(200, response.Status);
		Assert.StartsWith("text/javascript", response.Headers["content-type"], StringComparison.Ordinal);
	}

	[Fact]
	public async Task TheNoticesAreServedBesideTheBundle()
	{
		IAPIResponse response = await Page.APIRequest.GetAsync(new Uri(new Uri(sample.BaseUrl), NoticesPath).ToString());

		Assert.Equal(200, response.Status);

		string notices = await response.TextAsync();

		Assert.Matches(@"(?m)^## micromark - \d+\.\d+\.\d+ \(MIT\)$", notices);
		Assert.Matches(@"(?m)^## micromark-extension-gfm - \d+\.\d+\.\d+ \(MIT\)$", notices);
		Assert.Contains("Permission is hereby granted", notices, StringComparison.Ordinal);
	}
}