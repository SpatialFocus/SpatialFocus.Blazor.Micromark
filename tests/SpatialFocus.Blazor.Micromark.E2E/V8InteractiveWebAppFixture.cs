namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample with V8 for the interactive passes on the server as well
public sealed class V8InteractiveWebAppFixture : WebAppSampleFixture
{
	protected override string Engine => "v8";

	protected override string Server => "all";
}