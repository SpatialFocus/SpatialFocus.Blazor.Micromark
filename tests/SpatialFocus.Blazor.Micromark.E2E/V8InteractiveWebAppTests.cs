namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(V8InteractiveWebAppCollection.Name)]
[Trait("Tier", "Build")]
public sealed class V8InteractiveWebAppTests(V8InteractiveWebAppFixture sample) : EveryPassWebAppTests(sample);