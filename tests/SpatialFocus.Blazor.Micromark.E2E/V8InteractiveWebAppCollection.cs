#pragma warning disable CA1711
namespace SpatialFocus.Blazor.Micromark.E2E;

[CollectionDefinition(Name)]
public sealed class V8InteractiveWebAppCollection : ICollectionFixture<V8InteractiveWebAppFixture>
{
	public const string Name = "web app with V8 for every pass";
}