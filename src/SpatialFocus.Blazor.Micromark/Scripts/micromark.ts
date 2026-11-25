import { micromark } from "micromark";
import { gfm, gfmHtml } from "micromark-extension-gfm";

export interface RenderOptions {
	gfm?: boolean;
	allowDangerousHtml?: boolean;
	allowDangerousProtocol?: boolean;
}

export function render(markdown: string | null | undefined, options?: RenderOptions | null): string {
	const { gfm: useGfm = true, allowDangerousHtml = false, allowDangerousProtocol = false } = options ?? {};

	return micromark(markdown ?? "", {
		allowDangerousHtml,
		allowDangerousProtocol,
		extensions: useGfm ? [gfm()] : [],
		htmlExtensions: useGfm ? [gfmHtml()] : [],
	});
}