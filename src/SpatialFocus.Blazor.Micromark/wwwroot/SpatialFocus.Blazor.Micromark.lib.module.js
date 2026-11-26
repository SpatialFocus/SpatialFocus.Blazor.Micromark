// Blazor waits for these before it starts, so BrowserMarkdownRenderer finds micromark loaded and renders synchronously
async function preload() {
	const { render } = await import("./micromark.js");

	globalThis.SpatialFocusBlazorMicromark = { render };
}

// A standalone WebAssembly app
export const beforeStart = preload;

// A Blazor Web App, before its WebAssembly runtime starts
export const beforeWebAssemblyStart = preload;