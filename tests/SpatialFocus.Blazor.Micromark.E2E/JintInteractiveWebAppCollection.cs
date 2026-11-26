#pragma warning disable CA1711
namespace SpatialFocus.Blazor.Micromark.E2E;

[CollectionDefinition(Name)]
public sealed class JintInteractiveWebAppCollection : ICollectionFixture<JintInteractiveWebAppFixture>
{
	public const string Name = "web app with Jint for every pass";
}