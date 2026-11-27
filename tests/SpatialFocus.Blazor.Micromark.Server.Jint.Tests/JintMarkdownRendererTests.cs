namespace SpatialFocus.Blazor.Micromark.Server.Jint.Tests;

public sealed class JintMarkdownRendererTests
{
	// The nested list items of Slow, few enough to finish and enough for renderings to run at the same time
	private static readonly string Lasting = string.Concat(Enumerable.Repeat("- ", 150)) + "a";

	// List items nested in one line, which take micromark quadratic time: many seconds in Jint
	private static readonly string Slow = string.Concat(Enumerable.Repeat("- ", 2000)) + "a";

	[Fact]
	public async Task ACancelledTokenStopsTheRendering()
	{
		using JintMarkdownRenderer renderer = new(new JintMarkdownRendererOptions { Timeout = Timeout.InfiniteTimeSpan });
		using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(100));

		OperationCanceledException exception = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
			await renderer.RenderAsync(Slow, cancellationToken: cancellation.Token));

		Assert.Equal(cancellation.Token, exception.CancellationToken);
	}

	[Fact]
	public async Task ARenderingBeyondTheTimeoutIsStopped()
	{
		using JintMarkdownRenderer renderer = new(new JintMarkdownRendererOptions { Timeout = TimeSpan.FromMilliseconds(100) });

		await Assert.ThrowsAsync<TimeoutException>(async () => await renderer.RenderAsync(
			Slow,
			cancellationToken: TestContext.Current.CancellationToken));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-2)]
	public void ATimeoutWithoutTimeIsRejected(int seconds) =>
		Assert.Throws<ArgumentOutOfRangeException>(() => new JintMarkdownRenderer(
			new JintMarkdownRendererOptions { Timeout = TimeSpan.FromSeconds(seconds) }));

	[Fact]
	public async Task RenderingsAtTheSameTimeGiveTheSameHtml()
	{
		// Without a limit: renderings beside each other wait for one garbage collector and take a multiple of their time
		using JintMarkdownRenderer renderer = new(new JintMarkdownRendererOptions { Timeout = Timeout.InfiniteTimeSpan });

		string expected = await renderer.RenderAsync(Lasting, cancellationToken: TestContext.Current.CancellationToken);

		string[] rendered = await Task.WhenAll(
			Enumerable.Range(0, Environment.ProcessorCount + 4).Select(_ => RenderOnAThreadOfItsOwn(renderer, Lasting)));

		Assert.All(rendered, html => Assert.Equal(expected, html));
	}

	[Fact]
	public async Task TheRendererRendersAfterAStoppedRendering()
	{
		using JintMarkdownRenderer renderer = new(new JintMarkdownRendererOptions { Timeout = TimeSpan.FromSeconds(1) });

		await Assert.ThrowsAsync<TimeoutException>(async () => await renderer.RenderAsync(
			Slow,
			cancellationToken: TestContext.Current.CancellationToken));

		string html = await renderer.RenderAsync("# Hello *world*", cancellationToken: TestContext.Current.CancellationToken);

		Assert.Equal("<h1>Hello <em>world</em></h1>", html);
	}

	// A rendering is synchronous, so each needs its thread to run beside the others
	private static Task<string> RenderOnAThreadOfItsOwn(JintMarkdownRenderer renderer, string markdown) =>
		Task.Factory.StartNew(
				async () => await renderer.RenderAsync(markdown, cancellationToken: TestContext.Current.CancellationToken),
				TestContext.Current.CancellationToken,
				TaskCreationOptions.LongRunning,
				TaskScheduler.Default)
			.Unwrap();
}