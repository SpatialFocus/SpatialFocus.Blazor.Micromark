import { micromark } from "micromark";
import { gfm as gfmSyntax, gfmHtml } from "micromark-extension-gfm";

// .NET passes flat values, since trimming could strip the properties of an options object
export function render(markdown: string, gfm = true, allowDangerousHtml = false, allowDangerousProtocol = false): string {
	return micromark(markdown, {
		allowDangerousHtml,
		allowDangerousProtocol,
		extensions: gfm ? [gfmSyntax()] : [],
		htmlExtensions: gfm ? [gfmHtml()] : [],
	});
}