#pragma warning disable CA1711
namespace SpatialFocus.Blazor.Micromark.E2E;

[CollectionDefinition(Name)]
public sealed class JintWebAppCollection : ICollectionFixture<JintWebAppFixture>
{
	public const string Name = "web app with Jint";
}