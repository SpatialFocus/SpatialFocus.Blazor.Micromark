#pragma warning disable CA1711
namespace SpatialFocus.Blazor.Micromark.E2E;

[CollectionDefinition(Name)]
public sealed class WebAppCollection : ICollectionFixture<WebAppSampleFixture>
{
	public const string Name = "web app";
}