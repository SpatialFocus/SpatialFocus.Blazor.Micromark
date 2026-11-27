namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(V8WebAppCollection.Name)]
[Trait("Tier", "Build")]
public sealed class V8WebAppTests(V8WebAppFixture sample) : StaticPassWebAppTests(sample);