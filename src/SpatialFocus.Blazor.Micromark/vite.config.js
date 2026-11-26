import { join } from "node:path";
import sbom from "rollup-plugin-sbom";
import { defineConfig } from "vite";

// Set by Vite.targets
const outDir = process.env.VITE_OUT_DIR;

if (!outDir) {
	throw new Error("VITE_OUT_DIR is not set: the bundle is built through SpatialFocus.Blazor.Micromark.csproj");
}

// Two builds from the same sources and lock file: vite build for the browser, vite build --ssr for a JavaScript engine
// on the server, which SpatialFocus.Blazor.Micromark.Server.Jint embeds. The second writes below the first's folder
export default defineConfig(({ isSsrBuild }) => ({
	// The npm packages in each bundle as a CycloneDX SBOM, which the bundle's package packs. No root component, since
	// package.json names none, and no timestamp, so the same sources give the same file
	plugins: [
		sbom({
			autodetect: false,
			includeWellKnown: false,
			saveTimestamp: false,
			outDir: isSsrBuild ? "." : "sbom",
			outFilename: isSsrBuild ? "micromark.server.cdx" : "micromark.cdx",
		}),
	],

	// The server build bundles the npm packages too, which Vite leaves as imports there by default
	ssr: { noExternal: true },

	build: {
		outDir: isSsrBuild ? join(outDir, "server") : outDir,
		emptyOutDir: true,
		minify: true,

		// Beside each bundle. The browser's is a static web asset like it, so the nupkg and a consumer's app carry the
		// licenses, the server's goes into its package's root
		license: { fileName: "THIRD-PARTY-NOTICES.txt" },

		rolldownOptions: {
			// Keeps render exported, which an app build drops by default
			preserveEntrySignatures: "exports-only",

			input: "Scripts/micromark.ts",
			output: {
				// Consumers load the file by this name, so it carries no hash
				entryFileNames: isSsrBuild ? "micromark.server.js" : "micromark.js",
			},
		},
	},
}));