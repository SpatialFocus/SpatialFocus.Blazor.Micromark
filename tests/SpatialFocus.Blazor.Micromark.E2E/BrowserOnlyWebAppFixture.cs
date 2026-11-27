namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample without a server renderer, every pass left to the browser
public sealed class BrowserOnlyWebAppFixture : WebAppSampleFixture
{
	protected override string Server => "off";
}