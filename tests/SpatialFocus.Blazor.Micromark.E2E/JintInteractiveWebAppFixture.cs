namespace SpatialFocus.Blazor.Micromark.E2E;

// The Web App sample with Jint for the interactive passes on the server as well
public sealed class JintInteractiveWebAppFixture : WebAppSampleFixture
{
	protected override string Server => "all";
}