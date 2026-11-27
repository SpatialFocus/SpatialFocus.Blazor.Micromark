namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample with Jint for the passes without interactivity, as AddMicromarkJint registers it
public sealed class JintWebAppFixture : WebAppSampleFixture
{
	protected override string Server => "static";
}