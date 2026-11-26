namespace SpatialFocus.Blazor.Micromark.E2E;

internal static class LostContent
{
	// Records whether a component's element, once it had HTML, was ever seen without
	public const string Record = """
		new MutationObserver(() => {
			for (const element of document.querySelectorAll('[data-testid="html"], [data-testid="first"], [data-testid="second"]')) {
				const id = element.dataset.testid;

				window.filled ??= {};

				// Blazor leaves a comment in an element it rendered without content
				if (element.childElementCount > 0 || element.textContent.trim() !== '') {
					window.filled[id] = true;
				} else if (window.filled[id]) {
					window.lostContent = true;
				}
			}
		}).observe(document, { childList: true, subtree: true, characterData: true });
		""";

	public const string Recorded = "window.lostContent === true";
}