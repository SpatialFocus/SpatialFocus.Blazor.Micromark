import sbom from "rollup-plugin-sbom";
import { defineConfig } from "vite";

// Set by Vite.targets
const outDir = process.env.VITE_OUT_DIR;

if (!outDir) {
	throw new Error("VITE_OUT_DIR is not set: the bundle is built through SpatialFocus.Blazor.Micromark.csproj");
}

export default defineConfig({
	// The npm packages in the bundle as a CycloneDX SBOM, which the project file packs. No root component, since
	// package.json names none, and no timestamp, so the same sources give the same file
	plugins: [
		sbom({ autodetect: false, includeWellKnown: false, saveTimestamp: false, outDir: "sbom", outFilename: "micromark.cdx" }),
	],

	build: {
		outDir,
		emptyOutDir: true,

		// Beside the bundle and a static web asset like it, so the nupkg and a consumer's app carry the licenses
		license: { fileName: "THIRD-PARTY-NOTICES.txt" },

		rolldownOptions: {
			// Keeps render exported, which an app build drops by default
			preserveEntrySignatures: "exports-only",

			input: "Scripts/micromark.ts",
			output: {
				// Consumers load the file by this name, so it carries no hash
				entryFileNames: "micromark.js",
			},
		},
	},
});