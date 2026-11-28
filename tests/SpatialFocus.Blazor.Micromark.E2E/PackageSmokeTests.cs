using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(PackageCollection.Name)]
[Trait("Tier", "Package")]
public sealed class PackageSmokeTests(PackedSampleFixture sample) : PageTest
{
	private const string BundlePath = "_content/SpatialFocus.Blazor.Micromark/micromark.js";

	private const string NoticesPath = "_content/SpatialFocus.Blazor.Micromark/THIRD-PARTY-NOTICES.txt";

	private const string SbomPath = "_content/SpatialFocus.Blazor.Micromark/sbom/micromark.cdx.json";

	[Theory]
	[InlineData("SpatialFocus.Blazor.Micromark.Server.Jint", "Jint")]
	[InlineData(
		"SpatialFocus.Blazor.Micromark.Server.V8",
		"Microsoft.ClearScript.V8",
		"Microsoft.ClearScript.V8.Native.linux-x64",
		"Microsoft.ClearScript.V8.Native.win-x64")]
	public async Task AServerNupkgHoldsBothFrameworksItsNoticesItsSbomAndItsEngine(string package, params string[] engine)
	{
		string nupkg = await PackageTier.NupkgAsync(package);
		string library = Path.GetFileNameWithoutExtension(await PackageTier.NupkgAsync("SpatialFocus.Blazor.Micromark"));

		await using ZipArchive archive = await ZipFile.OpenReadAsync(nupkg, TestContext.Current.CancellationToken);

		Assert.NotNull(archive.GetEntry("THIRD-PARTY-NOTICES.txt"));
		Assert.NotNull(archive.GetEntry("micromark.server.cdx.json"));

		ZipArchiveEntry? nuspec = archive.GetEntry($"{package}.nuspec");

		Assert.NotNull(nuspec);

		await using Stream stream = await nuspec.OpenAsync(TestContext.Current.CancellationToken);

		XDocument document = await XDocument.LoadAsync(stream, LoadOptions.None, TestContext.Current.CancellationToken);

		foreach (string framework in (string[])["net10.0", "net11.0",])
		{
			Assert.NotNull(archive.GetEntry($"lib/{framework}/{package}.dll"));

			XElement[] dependencies =
			[
				.. document.Descendants()
					.Where(x => x.Name.LocalName == "group" && (string?)x.Attribute("targetFramework") == framework)
					.Elements(),
			];

			// The library in the version packed with it
			Assert.Contains(dependencies, x => $"{(string?)x.Attribute("id")}.{(string?)x.Attribute("version")}" == library);

			Assert.All(engine, id => Assert.Contains(dependencies, x => (string?)x.Attribute("id") == id));
		}
	}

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

	[Fact]
	public async Task TheNupkgHoldsTheSbomOfTheBundleAndAppsDoNotServeIt()
	{
		string nupkg = await PackageTier.NupkgAsync("SpatialFocus.Blazor.Micromark");

		await using ZipArchive archive = await ZipFile.OpenReadAsync(nupkg, TestContext.Current.CancellationToken);

		ZipArchiveEntry? entry = archive.GetEntry("micromark.cdx.json");

		Assert.NotNull(entry);
		Assert.DoesNotContain(archive.Entries, x => x.FullName.StartsWith("staticwebassets/sbom/", StringComparison.Ordinal));

		await using Stream stream = await entry.OpenAsync(TestContext.Current.CancellationToken);

		using JsonDocument sbom = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken);

		string?[] components =
		[
			.. sbom.RootElement.GetProperty("components").EnumerateArray().Select(x => x.GetProperty("name").GetString()),
		];

		Assert.Contains("micromark", components);
		Assert.Contains("micromark-extension-gfm", components);
		Assert.DoesNotContain("vite", components);

		IAPIResponse response = await Page.APIRequest.GetAsync(new Uri(new Uri(sample.BaseUrl), SbomPath).ToString());

		Assert.Equal(404, response.Status);
	}
}