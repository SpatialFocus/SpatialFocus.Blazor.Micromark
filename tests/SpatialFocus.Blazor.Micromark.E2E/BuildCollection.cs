#pragma warning disable CA1711
namespace SpatialFocus.Blazor.Micromark.E2E;

[CollectionDefinition(Name)]
public sealed class BuildCollection : ICollectionFixture<BuiltSampleFixture>
{
	public const string Name = "build";
}