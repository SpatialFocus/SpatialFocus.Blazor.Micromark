using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit.v3;

namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample published against both nupkgs: Jint and its bundle from the server package, the browser's from the library
[Collection(PackageCollection.Name)]
[Trait("Tier", "Package")]
public sealed class PackedWebAppTests(PackedWebAppFixture sample) : PageTest
{
	private const string JintPackage = "SpatialFocus.Blazor.Micromark.Server.Jint";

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
	public async Task TheJintNupkgHoldsBothFrameworksItsNoticesAndItsSbom()
	{
		string nupkg = await PackageTier.NupkgAsync(JintPackage);
		string library = Path.GetFileNameWithoutExtension(await PackageTier.NupkgAsync("SpatialFocus.Blazor.Micromark"));

		await using ZipArchive archive = await ZipFile.OpenReadAsync(nupkg, TestContext.Current.CancellationToken);

		Assert.NotNull(archive.GetEntry("THIRD-PARTY-NOTICES.txt"));
		Assert.NotNull(archive.GetEntry("micromark.server.cdx.json"));

		ZipArchiveEntry? nuspec = archive.GetEntry($"{JintPackage}.nuspec");

		Assert.NotNull(nuspec);

		await using Stream stream = await nuspec.OpenAsync(TestContext.Current.CancellationToken);

		XDocument document = await XDocument.LoadAsync(stream, LoadOptions.None, TestContext.Current.CancellationToken);

		foreach (string framework in (string[])["net10.0", "net11.0",])
		{
			Assert.NotNull(archive.GetEntry($"lib/{framework}/{JintPackage}.dll"));

			// The library in the version packed with it
			Assert.Contains(
				document.Descendants()
					.Where(x => x.Name.LocalName == "group" && (string?)x.Attribute("targetFramework") == framework)
					.Elements(),
				x => $"{(string?)x.Attribute("id")}.{(string?)x.Attribute("version")}" == library);
		}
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