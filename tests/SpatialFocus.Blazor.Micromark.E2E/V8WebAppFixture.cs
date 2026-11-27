namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample with V8 for the passes without interactivity, as AddMicromarkV8 registers it
public sealed class V8WebAppFixture : WebAppSampleFixture
{
	protected override string Engine => "v8";

	protected override string Server => "static";
}