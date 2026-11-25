namespace SpatialFocus.Blazor.Micromark.E2E;

internal static class Repository
{
	public static string Library => Path.Combine(Root, "src", "SpatialFocus.Blazor.Micromark", "SpatialFocus.Blazor.Micromark.csproj");

	public static string Root { get; } = FindRoot();

	public static string Sample =>
		Path.Combine(Root, "samples", "SpatialFocus.Blazor.Micromark.Sample", "SpatialFocus.Blazor.Micromark.Sample.csproj");

	private static string FindRoot()
	{
		DirectoryInfo? directory = new(AppContext.BaseDirectory);

		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "SpatialFocus.Blazor.Micromark.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("The tests run outside the repository.");
	}
}