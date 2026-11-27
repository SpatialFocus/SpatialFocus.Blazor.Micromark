namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(JintInteractiveWebAppCollection.Name)]
[Trait("Tier", "Build")]
public sealed class JintInteractiveWebAppTests(JintInteractiveWebAppFixture sample) : EveryPassWebAppTests(sample);