namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(PackageCollection.Name)]
[Trait("Tier", "Package")]
public sealed class PackedV8WebAppTests(PackedV8WebAppFixture sample) : PackedWebAppTests(sample);