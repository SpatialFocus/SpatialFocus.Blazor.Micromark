namespace SpatialFocus.Blazor.Micromark.Server.Jint.Tests;

public sealed class JintMarkdownRendererTests
{
	// List items nested in one line, which take micromark quadratic time: many seconds in Jint
	private static readonly string Slow = string.Concat(Enumerable.Repeat("- ", 2000)) + "a";

	[Fact]
	public async Task ACancelledTokenStopsTheRendering()
	{
		using JintMarkdownRenderer renderer = new(Timeout.InfiniteTimeSpan);
		using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(100));

		OperationCanceledException exception = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
			await renderer.RenderAsync(Slow, cancellationToken: cancellation.Token));

		Assert.Equal(cancellation.Token, exception.CancellationToken);
	}

	[Fact]
	public async Task ARenderingBeyondTheTimeoutIsStopped()
	{
		using JintMarkdownRenderer renderer = new(TimeSpan.FromMilliseconds(100));

		await Assert.ThrowsAsync<TimeoutException>(async () =>
			await renderer.RenderAsync(Slow, cancellationToken: TestContext.Current.CancellationToken));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-2)]
	public void ATimeoutWithoutTimeIsRejected(int seconds) =>
		Assert.Throws<ArgumentOutOfRangeException>(() => new JintMarkdownRenderer(TimeSpan.FromSeconds(seconds)));

	[Fact]
	public async Task TheRendererRendersAfterAStoppedRendering()
	{
		using JintMarkdownRenderer renderer = new(TimeSpan.FromSeconds(1));

		await Assert.ThrowsAsync<TimeoutException>(async () =>
			await renderer.RenderAsync(Slow, cancellationToken: TestContext.Current.CancellationToken));

		string html = await renderer.RenderAsync("# Hello *world*", cancellationToken: TestContext.Current.CancellationToken);

		Assert.Equal("<h1>Hello <em>world</em></h1>", html);
	}
}