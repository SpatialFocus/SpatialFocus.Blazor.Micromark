using System.Reflection;

namespace SpatialFocus.Blazor.Micromark.E2E;

internal static class Repository
{
	public static string JintLibrary =>
		Path.Combine(Root, "src", "SpatialFocus.Blazor.Micromark.Server.Jint", "SpatialFocus.Blazor.Micromark.Server.Jint.csproj");

	public static string Library => Path.Combine(Root, "src", "SpatialFocus.Blazor.Micromark", "SpatialFocus.Blazor.Micromark.csproj");

	public static string Root { get; } = FindRoot();

	public static string Sample =>
		Path.Combine(Root, "samples", "SpatialFocus.Blazor.Micromark.Sample", "SpatialFocus.Blazor.Micromark.Sample.csproj");

	public static string V8Library =>
		Path.Combine(Root, "src", "SpatialFocus.Blazor.Micromark.Server.V8", "SpatialFocus.Blazor.Micromark.Server.V8.csproj");

	public static string WebAppSample =>
		Path.Combine(Root, "samples", "SpatialFocus.Blazor.Micromark.Sample.WebApp", "SpatialFocus.Blazor.Micromark.Sample.WebApp.csproj");

	// The path the project file wrote into the tests' assembly, from its reference to a sample
	public static string BuiltAssembly(string key) =>
		typeof(Repository).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(x => x.Key == key).Value ??
		throw new InvalidOperationException("The tests were built without the sample.");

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