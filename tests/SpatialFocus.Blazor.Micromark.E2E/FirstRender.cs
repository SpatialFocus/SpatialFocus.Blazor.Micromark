namespace SpatialFocus.Blazor.Micromark.E2E;

internal static class FirstRender
{
	// Records the component's element as Blazor adds it to the page, with the HTML where it came with the first render
	public const string Record = """
		new MutationObserver(() => {
			const element = document.querySelector('[data-testid="html"]');

			if (element && window.firstRender === undefined) {
				window.firstRender = element.innerHTML;
			}
		}).observe(document, { childList: true, subtree: true });
		""";

	public const string Recorded = "window.firstRender";
}