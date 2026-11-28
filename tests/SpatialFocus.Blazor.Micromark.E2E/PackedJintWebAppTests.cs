namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(PackageCollection.Name)]
[Trait("Tier", "Package")]
public sealed class PackedJintWebAppTests(PackedJintWebAppFixture sample) : PackedWebAppTests(sample);