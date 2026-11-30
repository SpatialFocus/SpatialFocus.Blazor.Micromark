using System.Diagnostics;
using Microsoft.ClearScript.V8;

namespace SpatialFocus.Blazor.Micromark.Server.V8;

// One rendering on its way to a thread and back. Its caller waits in Wait, its thread calls Begin, End and Complete
// around the script, and its token and the stopper, which watches its time, stop it
internal sealed class Rendering(
	string markdown,
	MarkdownOptions options,
	TimeSpan time,
	Stopper stopper,
	CancellationToken cancellationToken)
{
	// Between two interrupts of a stopped rendering: one that arrives before the script runs is lost
	private static readonly long Again = Stopwatch.Frequency / 20;

	// How long a caller waits for its rendering. A text of usual length is rendered in that time, and its HTML comes with
	// the component's first render. Beyond it the caller's thread goes back to the pool, which ClearScript's watch of the
	// heap size runs on: the pool starts no other thread for a waiting one where memory is short
	private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(50);

	// Its continuations run on the pool. On the rendering's thread they would hold up its next rendering
	private readonly TaskCompletionSource<string> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

	private readonly Lock interrupting = new();

	private readonly TaskCompletionSource started = new();

	private CancellationTokenRegistration cancellation;

	private long deadline = long.MaxValue;

	private V8ScriptEngine? engine;

	private Exception? stopped;

	public Task<string> Completion => this.completion.Task;

	// The timestamp the time ends at, known once the script begins
	public long Deadline => this.deadline;

	public string Markdown => markdown;

	public MarkdownOptions Options => options;

	// What the rendering ends with once it is stopped
	public Exception? Stopped
	{
		get
		{
			lock (this.interrupting)
			{
				return this.stopped;
			}
		}
	}

	// Called on the rendering's thread with its engine loaded. The time starts here, so it is the script's alone
	public void Begin(V8ScriptEngine running)
	{
		cancellationToken.ThrowIfCancellationRequested();

		lock (this.interrupting)
		{
			this.engine = running;

			if (time != Timeout.InfiniteTimeSpan)
			{
				long now = Stopwatch.GetTimestamp();
				double ticks = time.TotalSeconds * Stopwatch.Frequency;

				this.deadline = ticks < long.MaxValue - now ? now + (long)ticks : long.MaxValue;
			}
		}

		this.cancellation = cancellationToken.UnsafeRegister(
			static (state, token) => ((Rendering)state!).Stop(new OperationCanceledException(token)),
			this);

		stopper.Add(this);

		this.started.TrySetResult();
	}

	// Called by the stopper. Stops the rendering beyond its time and interrupts a stopped one again. Returns the timestamp
	// of the next call
	public long Check(long now)
	{
		lock (this.interrupting)
		{
			if (this.stopped is null)
			{
				if (now < this.deadline)
				{
					return this.deadline;
				}

				this.stopped = new TimeoutException("The rendering took longer than the timeout.");
			}

			this.engine?.Interrupt();

			return now + Again;
		}
	}

	// Called on the rendering's thread, back among the idle ones by now
	public void Complete(string? html, Exception? failure)
	{
		// For a caller whose rendering ended before its script began
		this.started.TrySetResult();

		switch (failure)
		{
			case null:
				this.completion.SetResult(html!);
				break;

			case OperationCanceledException cancelled:
				this.completion.SetCanceled(cancelled.CancellationToken);
				break;

			default:
				this.completion.SetException(failure);
				break;
		}
	}

	// Called on the rendering's thread as the script ends
	public void End()
	{
		stopper.Remove(this);

		this.cancellation.Dispose();

		lock (this.interrupting)
		{
			this.engine = null;
		}
	}

	// The caller's wait: for the script to begin, before which an engine may have to load, and then for its patience
	public ValueTask<string> Wait()
	{
		Task<string> completed = this.completion.Task;

		// Waits for tasks: the pool starts another thread at once for one of its threads in such a wait, unless memory is
		// short
		this.started.Task.Wait();

		try
		{
			completed.Wait(Patience);
		}
		catch (AggregateException)
		{
			// The task keeps the failure for the caller
		}

		return new ValueTask<string>(completed);
	}

	// Called by the token
	private void Stop(Exception reason)
	{
		lock (this.interrupting)
		{
			this.stopped ??= reason;

			this.engine?.Interrupt();
		}

		// For the interrupts that follow
		stopper.Wake();
	}
}