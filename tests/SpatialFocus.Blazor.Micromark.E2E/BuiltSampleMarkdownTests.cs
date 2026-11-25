namespace SpatialFocus.Blazor.Micromark.E2E;

[Collection(BuildCollection.Name)]
[Trait("Tier", "Build")]
public sealed class BuiltSampleMarkdownTests(BuiltSampleFixture sample) : MarkdownTests(sample);