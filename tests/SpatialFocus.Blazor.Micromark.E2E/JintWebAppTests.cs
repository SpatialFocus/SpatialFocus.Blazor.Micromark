namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(JintWebAppCollection.Name)]
[Trait("Tier", "Build")]
public sealed class JintWebAppTests(JintWebAppFixture sample) : StaticPassWebAppTests(sample);