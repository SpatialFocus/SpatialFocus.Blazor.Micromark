namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(PackageCollection.Name)]
[Trait("Tier", "Package")]
public sealed class PackedSampleMarkdownTests(PackedSampleFixture sample) : MarkdownTests(sample);