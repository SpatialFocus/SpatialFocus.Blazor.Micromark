namespace SpatialFocus.Blazor.Micromark.Server.V8;

// A thread of the renderer's own with its engine, so a rendering keeps no thread of the pool busy: the pool starts no
// other one for a busy thread, and ClearScript watches the heap size from the pool
internal sealed class RenderingThread : IDisposable
{
	private readonly SemaphoreSlim handedOver = new(0);

	private readonly long maximumHeapSize;

	private readonly V8MarkdownRenderer renderer;

	private readonly Thread thread;

	private MicromarkEngine? micromark;

	private Rendering? rendering;

	public RenderingThread(V8MarkdownRenderer renderer, long maximumHeapSize)
	{
		this.renderer = renderer;
		this.maximumHeapSize = maximumHeapSize;

		// Without the execution context of the caller that happens to start it
		this.thread = new Thread(Run) { IsBackground = true, Name = nameof(V8MarkdownRenderer), };

		this.thread.UnsafeStart();
	}

	// Called by the thread itself as it ends
	public void Dispose()
	{
		this.micromark?.Dispose();

		this.handedOver.Dispose();
	}

	public void End() => this.handedOver.Release();

	// Returns once the thread has disposed its engine
	public void Join() => this.thread.Join();

	public void Render(Rendering next)
	{
		this.rendering = next;

		this.handedOver.Release();
	}

	// False once the thread ends. Each rendering is a call of its own, so the thread keeps no text and no HTML in a local
	// while it waits for the next one
	private bool RenderNext()
	{
		this.handedOver.Wait();

		Rendering? current = this.rendering;

		if (current is null)
		{
			return false;
		}

		this.rendering = null;

		string? html = null;
		Exception? failure = null;

		try
		{
			// Loaded here, so no thread of the pool is busy with it
			this.micromark ??= new MicromarkEngine(this.maximumHeapSize);

			html = this.micromark.Render(current);
		}
		catch (Exception exception)
		{
			// Stopped in the middle of a rendering, the engine renders no other
			this.micromark?.Dispose();
			this.micromark = null;

			failure = exception;
		}

		// Back before the caller goes on, so its next rendering finds this thread and a slot
		bool kept = this.renderer.TakeBack(this);

		current.Complete(html, failure);

		return kept;
	}

	private void Run()
	{
		while (RenderNext())
		{
		}

		Dispose();
	}
}