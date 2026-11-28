#pragma warning disable CA1711
namespace SpatialFocus.Blazor.Micromark.E2E;

[CollectionDefinition(Name)]
public sealed class PackageCollection : ICollectionFixture<PackedSampleFixture>,
	ICollectionFixture<PackedJintWebAppFixture>,
	ICollectionFixture<PackedV8WebAppFixture>
{
	public const string Name = "package";
}