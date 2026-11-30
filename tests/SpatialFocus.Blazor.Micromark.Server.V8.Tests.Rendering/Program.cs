using System.Globalization;
using SpatialFocus.Blazor.Micromark.Server.V8;

// Renderings in a process of its own: V8 ends the process where it runs out of memory, and "pool" has every thread the
// pool starts with wait for a rendering. Arguments: the kind of text, its size in KB and, optional, "pool"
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

	// List items nested in one line, which take micromark quadratic time
	"nested" => string.Concat(Enumerable.Repeat("- ", length / 2)) + "a",
	_ => throw new ArgumentException($"Unknown kind {kind}."),
};

if (args.Length > 2 && args[2] == "pool")
{
	RenderOnEveryThreadOfThePool(markdown);

	return;
}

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

// Whether the pool runs a work item while each of the threads it starts with waits for a rendering of the text
static void RenderOnEveryThreadOfThePool(string markdown)
{
	ThreadPool.GetMinThreads(out int threads, out _);

	using V8MarkdownRenderer renderer = new(
		new V8MarkdownRendererOptions { MaximumConcurrentRenderings = threads, Timeout = Timeout.InfiniteTimeSpan, });

	using CancellationTokenSource cancellation = new();
	using CountdownEvent taken = new(threads);
	using CountdownEvent ended = new(threads);

	for (int i = 0; i < threads; i++)
	{
		ThreadPool.UnsafeQueueUserWorkItem(
			_ =>
			{
				taken.Signal();

				try
				{
					renderer.RenderAsync(markdown, cancellationToken: cancellation.Token).AsTask().GetAwaiter().GetResult();
				}
				catch (OperationCanceledException)
				{
				}

				ended.Signal();
			},
			null);
	}

	taken.Wait();

	using ManualResetEventSlim ran = new();

	ThreadPool.UnsafeQueueUserWorkItem(_ => ran.Set(), null);

	// Longer than the engines take to load, shorter than the renderings, which free the threads as they end
	Console.WriteLine(ran.Wait(TimeSpan.FromSeconds(3)) ? "The pool ran other work" : "The pool ran no other work");

	cancellation.Cancel();
	ended.Wait();
	ran.Wait();

	Console.WriteLine(renderer.RenderAsync("# Hello *world*").AsTask().GetAwaiter().GetResult());
}