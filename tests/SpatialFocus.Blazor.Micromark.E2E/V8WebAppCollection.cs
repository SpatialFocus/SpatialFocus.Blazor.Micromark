#pragma warning disable CA1711
namespace SpatialFocus.Blazor.Micromark.E2E;

[CollectionDefinition(Name)]
public sealed class V8WebAppCollection : ICollectionFixture<V8WebAppFixture>
{
	public const string Name = "web app with V8";
}