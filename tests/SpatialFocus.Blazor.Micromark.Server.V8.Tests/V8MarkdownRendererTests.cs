using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace SpatialFocus.Blazor.Micromark.Server.V8.Tests;

public sealed class V8MarkdownRendererTests
{
	// The nested list items of Slow, few enough to finish and enough for renderings to run at the same time
	private static readonly string Lasting = string.Concat(Enumerable.Repeat("- ", 500)) + "a";

	// List items nested in one line, which take micromark quadratic time: many seconds in V8
	private static readonly string Slow = string.Concat(Enumerable.Repeat("- ", 16000)) + "a";

	[Fact]
	public async Task ACancellationAroundARenderingsEndLeavesTheNextOneAlone()
	{
		// One engine, so the next rendering runs on the one a cancellation may have reached too late
		using V8MarkdownRenderer renderer = new(
			new V8MarkdownRendererOptions { MaximumConcurrentRenderings = 1, Timeout = Timeout.InfiniteTimeSpan, });

		await renderer.RenderAsync(Lasting, cancellationToken: TestContext.Current.CancellationToken);

		Stopwatch watch = Stopwatch.StartNew();

		await renderer.RenderAsync(Lasting, cancellationToken: TestContext.Current.CancellationToken);

		TimeSpan duration = watch.Elapsed;

		for (int i = 0; i < 100; i++)
		{
			// Before, at and after the rendering's end
			int step = i % 5;

			using CancellationTokenSource cancellation = new(duration * (0.8 + (step * 0.1)));

			try
			{
				await renderer.RenderAsync(Lasting, cancellationToken: cancellation.Token);
			}
			catch (OperationCanceledException)
			{
			}

			string html = await renderer.RenderAsync("# Hello *world*", cancellationToken: TestContext.Current.CancellationToken);

			Assert.Equal("<h1>Hello <em>world</em></h1>", html);
		}
	}

	[Fact]
	public async Task ACancelledTokenStopsTheRendering()
	{
		using V8MarkdownRenderer renderer = new(new V8MarkdownRendererOptions { Timeout = Timeout.InfiniteTimeSpan, });
		using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(100));

		Task<string> rendering = renderer.RenderAsync(Slow, cancellationToken: cancellation.Token).AsTask();

		OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => rendering);

		Assert.Equal(cancellation.Token, exception.CancellationToken);
		Assert.True(rendering.IsCanceled);
	}

	[Fact]
	public async Task ALongTextWithinTheHeapSizeIsRendered()
	{
		using V8MarkdownRenderer renderer = new();

		string markdown = string.Concat(
			Enumerable.Range(0, 1000).Select(i => $"## Heading {i}\n\nSome *text* with a [link](https://example.com/{i}) and `code`.\n\n"));

		string html = await renderer.RenderAsync(markdown, cancellationToken: TestContext.Current.CancellationToken);

		Assert.Contains("<a href=\"https://example.com/999\">link</a>", html, StringComparison.Ordinal);
	}

	[Fact]
	public async Task ARenderingBeyondAMomentLeavesItsCaller()
	{
		using V8MarkdownRenderer renderer = new(new V8MarkdownRendererOptions { Timeout = Timeout.InfiniteTimeSpan, });
		using CancellationTokenSource cancellation = new();

		// On the test's thread: the call comes back while the rendering runs
		ValueTask<string> rendering = renderer.RenderAsync(Slow, cancellationToken: cancellation.Token);

		Assert.False(rendering.IsCompleted);

		await cancellation.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await rendering);
	}

	[Fact]
	public async Task ARenderingBeyondTheTimeoutIsStopped()
	{
		using V8MarkdownRenderer renderer = new(new V8MarkdownRendererOptions { Timeout = TimeSpan.FromMilliseconds(100), });

		await Assert.ThrowsAsync<TimeoutException>(async () => await renderer.RenderAsync(
			Slow,
			cancellationToken: TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task AShortTextIsRenderedWhenTheCallReturns()
	{
		using V8MarkdownRenderer renderer = new();

		ValueTask<string> rendering = renderer.RenderAsync("# Hello *world*", cancellationToken: TestContext.Current.CancellationToken);

		Assert.True(rendering.IsCompletedSuccessfully);
		Assert.Equal("<h1>Hello <em>world</em></h1>", await rendering);
	}

	[Fact]
	public async Task AWaitingRenderingEndsOnceTheRendererIsDisposed()
	{
		using V8MarkdownRenderer renderer = new(
			new V8MarkdownRendererOptions { MaximumConcurrentRenderings = 1, Timeout = Timeout.InfiniteTimeSpan, });

		using CancellationTokenSource slow = new();

		(Task<string> running, Task<string> behind) =
			await WaitBehindSlowAsync(renderer, slow.Token, TestContext.Current.CancellationToken);

		renderer.Dispose();

		await slow.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
		await Assert.ThrowsAsync<ObjectDisposedException>(() => behind);
	}

	[Fact]
	public async Task AWaitingRenderingIsCancelled()
	{
		using V8MarkdownRenderer renderer = new(
			new V8MarkdownRendererOptions { MaximumConcurrentRenderings = 1, Timeout = Timeout.InfiniteTimeSpan, });

		using CancellationTokenSource slow = new();
		using CancellationTokenSource waiting = new();

		(Task<string> running, Task<string> behind) = await WaitBehindSlowAsync(renderer, slow.Token, waiting.Token);

		await waiting.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => behind);

		await slow.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
	}

	[Fact]
	public async Task AnIdleThreadKeepsNoRendering()
	{
		using V8MarkdownRenderer renderer = new(new V8MarkdownRendererOptions { MaximumConcurrentRenderings = 1, });

		WeakReference markdown = RenderATextOfItsOwn(renderer);

		// The thread lets go of the rendering a moment after its caller goes on
		for (int i = 0; i < 50 && markdown.IsAlive; i++)
		{
			await Task.Delay(20, TestContext.Current.CancellationToken);

			GC.Collect();
		}

		Assert.False(markdown.IsAlive);
	}

	[Theory]
	[InlineData(0, 1, 1)]
	[InlineData(1, 0, 1)]
	[InlineData(1, 1, 0)]
	[InlineData(1, 1, -2)]
	public void LimitsWithoutRoomAreRejected(int renderings, long heapSize, int seconds) =>
		Assert.Throws<ArgumentOutOfRangeException>(() => new V8MarkdownRenderer(
			new V8MarkdownRendererOptions
			{
				MaximumConcurrentRenderings = renderings, MaximumHeapSize = heapSize, Timeout = TimeSpan.FromSeconds(seconds),
			}));

	[Fact]
	public async Task RenderingsAtTheSameTimeGiveTheSameHtml()
	{
		// More than run at the same time, so some wait
		using V8MarkdownRenderer renderer = new(new V8MarkdownRendererOptions { Timeout = Timeout.InfiniteTimeSpan, });

		string expected = await renderer.RenderAsync(Lasting, cancellationToken: TestContext.Current.CancellationToken);

		string[] rendered = await Task.WhenAll(
			Enumerable.Range(0, Environment.ProcessorCount + 4)
				.Select(_ => RenderOnAThreadOfItsOwn(renderer, Lasting, TestContext.Current.CancellationToken)));

		Assert.All(rendered, html => Assert.Equal(expected, html));
	}

	[Fact]
	public async Task RenderingsBeyondTheLimitWait()
	{
		using V8MarkdownRenderer renderer = new(
			new V8MarkdownRendererOptions { MaximumConcurrentRenderings = 1, Timeout = Timeout.InfiniteTimeSpan, });

		using CancellationTokenSource slow = new();

		(Task<string> running, Task<string> behind) =
			await WaitBehindSlowAsync(renderer, slow.Token, TestContext.Current.CancellationToken);

		await slow.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);

		Assert.Equal("<h1>Hello <em>world</em></h1>", await behind);
	}

	[Fact]
	public async Task TheRendererRendersAfterAStoppedRendering()
	{
		using V8MarkdownRenderer renderer = new(new V8MarkdownRendererOptions { Timeout = TimeSpan.FromSeconds(1), });

		await Assert.ThrowsAsync<TimeoutException>(async () => await renderer.RenderAsync(
			Slow,
			cancellationToken: TestContext.Current.CancellationToken));

		string html = await renderer.RenderAsync("# Hello *world*", cancellationToken: TestContext.Current.CancellationToken);

		Assert.Equal("<h1>Hello <em>world</em></h1>", html);
	}

	// In a method of its own, so no local of the test keeps the text
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static WeakReference RenderATextOfItsOwn(V8MarkdownRenderer renderer)
	{
		string markdown = new('a', 1000);

		ValueTask<string> rendering = renderer.RenderAsync(markdown, cancellationToken: TestContext.Current.CancellationToken);

		Assert.True(rendering.IsCompletedSuccessfully);

		return new WeakReference(markdown);
	}

	// A call waits a moment for its rendering, so each needs its thread to start beside the others
	private static Task<string>
		RenderOnAThreadOfItsOwn(V8MarkdownRenderer renderer, string markdown, CancellationToken cancellationToken) =>
		Task.Factory.StartNew(
				async () => await renderer.RenderAsync(markdown, cancellationToken: cancellationToken),
				cancellationToken,
				TaskCreationOptions.LongRunning,
				TaskScheduler.Default)
			.Unwrap();

	// Slow in the renderer's one slot until its token is cancelled, and a rendering that waits behind it
	private static async Task<(Task<string> Running, Task<string> Behind)> WaitBehindSlowAsync(
		V8MarkdownRenderer renderer,
		CancellationToken slow,
		CancellationToken waiting)
	{
		Task<string> running = RenderOnAThreadOfItsOwn(renderer, Slow, slow);

		// A rendering that completes at once came before Slow took the slot
		for (int i = 0; i < 500; i++)
		{
			ValueTask<string> behind = renderer.RenderAsync("# Hello *world*", cancellationToken: waiting);

			if (!behind.IsCompleted)
			{
				return (running, behind.AsTask());
			}

			await behind;
			await Task.Delay(20, TestContext.Current.CancellationToken);
		}

		throw new InvalidOperationException("Slow never took the slot.");
	}
}