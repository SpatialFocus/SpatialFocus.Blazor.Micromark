using System.Globalization;
using SpatialFocus.Blazor.Micromark.Server.V8;

// One rendering in a process of its own, since V8 ends the process where it runs out of memory.
// Arguments: the kind of text and its size in KB
string kind = args[0];
int length = int.Parse(args[1], CultureInfo.InvariantCulture) * 1024;

string markdown = kind switch
{
	"table" => "| a | b | c |\n|---|---|---|\n" + string.Concat(Enumerable.Repeat("| one | *two* | `three` |\n", length / 25)),
	"links" => string.Concat(Enumerable.Range(0, length / 40).Select(i => $"[a{i}][r{i}] ")) + "\n\n" +
		string.Concat(Enumerable.Range(0, length / 40).Select(i => $"[r{i}]: https://example.com/{i}\n")),
	"prose" => string.Concat(
		Enumerable.Range(0, length / 110)
			.Select(i =>
				$"## Heading {i}\n\nSome *text* with a [link](https://example.com/{i}) and `code`, and **more** words.\n\n- item\n\n")),
	_ => throw new ArgumentException($"Unknown kind {kind}."),
};

using V8MarkdownRenderer renderer = new(new V8MarkdownRendererOptions { Timeout = TimeSpan.FromMinutes(1), });

try
{
	string html = await renderer.RenderAsync(markdown);

	Console.WriteLine($"Rendered {html.Length / 1024} KB");
}
catch (InsufficientMemoryException)
{
	Console.WriteLine("Beyond the heap size");
}

Console.WriteLine(await renderer.RenderAsync("# Hello *world*"));