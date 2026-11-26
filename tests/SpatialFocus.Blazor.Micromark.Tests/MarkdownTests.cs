using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace SpatialFocus.Blazor.Micromark.Tests;

// The component in a pass without interactivity, as HtmlRenderer renders it
public sealed class MarkdownTests
{
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task ARenderersFailureReachesTheCaller(bool awaited)
	{
		InvalidOperationException exception =
			await Assert.ThrowsAsync<InvalidOperationException>(() => RenderAsync(new FailingRenderer(awaited)));

		Assert.Equal("The bundle is missing.", exception.Message);
	}

	[Fact]
	public async Task TheRenderersHtmlIsShown()
	{
		string html = await RenderAsync(new FixedRenderer());

		Assert.Equal("<div><h1>Hello</h1></div>", html);
	}

	private static async Task<string> RenderAsync(IMarkdownRenderer markdownRenderer)
	{
		ServiceCollection services = new();

		services.AddMicromark();
		services.AddSingleton(markdownRenderer);

		await using ServiceProvider serviceProvider = services.BuildServiceProvider();
		await using HtmlRenderer renderer = new(serviceProvider, NullLoggerFactory.Instance);

		return await renderer.Dispatcher.InvokeAsync(async () =>
		{
			ParameterView parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = "# Hello", });

			return (await renderer.RenderComponentAsync<Markdown>(parameters)).ToHtmlString();
		});
	}

	private sealed class FailingRenderer(bool awaited) : IMarkdownRenderer
	{
		public ValueTask<string> RenderAsync(
			string markdown,
			MarkdownOptions? options = null,
			MarkdownRenderMode mode = MarkdownRenderMode.Default,
			CancellationToken cancellationToken = default) =>
			awaited ? FailAsync() : throw new InvalidOperationException("The bundle is missing.");

		private static async ValueTask<string> FailAsync()
		{
			await Task.Yield();

			throw new InvalidOperationException("The bundle is missing.");
		}
	}

	private sealed class FixedRenderer : IMarkdownRenderer
	{
		public ValueTask<string> RenderAsync(
			string markdown,
			MarkdownOptions? options = null,
			MarkdownRenderMode mode = MarkdownRenderMode.Default,
			CancellationToken cancellationToken = default) =>
			ValueTask.FromResult("<h1>Hello</h1>");
	}
}