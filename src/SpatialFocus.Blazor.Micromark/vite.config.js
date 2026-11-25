import { defineConfig } from "vite";

// Set by Vite.targets
const outDir = process.env.VITE_OUT_DIR;

if (!outDir) {
	throw new Error("VITE_OUT_DIR is not set: the bundle is built through SpatialFocus.Blazor.Micromark.csproj");
}

export default defineConfig({
	build: {
		outDir,
		emptyOutDir: true,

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