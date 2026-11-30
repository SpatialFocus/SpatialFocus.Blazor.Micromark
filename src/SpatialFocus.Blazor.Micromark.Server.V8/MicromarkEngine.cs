using Microsoft.ClearScript;
using Microsoft.ClearScript.JavaScript;
using Microsoft.ClearScript.V8;

namespace SpatialFocus.Blazor.Micromark.Server.V8;

// One V8 engine with the bundle loaded, owned by a rendering thread
internal sealed class MicromarkEngine : IDisposable
{
	private const string BundleName = "micromark.server.js";

	private const long Megabyte = 1024 * 1024;

	// Read once and shared by every engine
	private static readonly Lazy<string> Bundle = new(ReadBundle);

	private readonly V8ScriptEngine engine;

	private readonly ScriptObject render;

	public MicromarkEngine(long maximumHeapSize)
	{
		V8RuntimeConstraints constraints = new()
		{
			// The young generation, which an engine fills between two collections and keeps while its thread waits
			MaxNewSpaceSize = 8,

			// V8's own limit, at which it ends the process: far enough above the watched one for that to stop the script first
			MaxOldSpaceSize = (int)Math.Min(int.MaxValue, (maximumHeapSize / Megabyte * 2) + 256),
		};

		this.engine = new V8ScriptEngine(constraints, V8ScriptEngineFlags.DisableGlobalMembers);

		try
		{
			// Watched by the engine, which stops the script beyond it
			this.engine.MaxRuntimeHeapSize = checked((nuint)maximumHeapSize);

			this.engine.DocumentSettings.AddSystemDocument(BundleName, ModuleCategory.Standard, Bundle.Value);

			this.render = (ScriptObject)this.engine.Evaluate(
				new DocumentInfo("render") { Category = ModuleCategory.Standard, },
				$"import {{ render }} from '{BundleName}'; import.meta.setResult(render);");
		}
		catch
		{
			this.engine.Dispose();

			throw;
		}
	}

	public void Dispose() => this.engine.Dispose();

	public string Render(Rendering rendering)
	{
		try
		{
			rendering.Begin(this.engine);

			return (string)this.render.InvokeAsFunction(
				rendering.Markdown,
				rendering.Options.Gfm,
				rendering.Options.AllowDangerousHtml,
				rendering.Options.AllowDangerousProtocol);
		}
		catch (ScriptInterruptedException) when (rendering.Stopped is { } stopped)
		{
			throw stopped;
		}
		catch (ScriptEngineException exception) when (exception.IsFatal)
		{
			throw new InsufficientMemoryException("The rendering took more memory than the heap size.", exception);
		}
		finally
		{
			// After it nobody finds the engine, so no interrupt arrives for the engine's next rendering
			rendering.End();

			// One that arrived as the script ended
			this.engine.CancelInterrupt();
		}
	}

	private static string ReadBundle()
	{
		using Stream stream = typeof(MicromarkEngine).Assembly.GetManifestResourceStream(BundleName) ??
			throw new InvalidOperationException($"The assembly was built without {BundleName}.");

		using StreamReader reader = new(stream);

		return reader.ReadToEnd();
	}
}