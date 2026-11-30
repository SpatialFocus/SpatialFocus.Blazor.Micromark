using System.Diagnostics;

namespace SpatialFocus.Blazor.Micromark.Server.V8;

// A thread of the renderer's own that stops the renderings beyond their time and interrupts the stopped ones again. A
// timer runs on the pool, which an app's other work can keep busy
internal sealed class Stopper
{
	// The renderings whose scripts run
	private readonly List<Rendering> running = [];

	private bool ending;

	// The timestamp the thread wakes at by itself
	private long next = long.MaxValue;

	private Thread? thread;

	public void Add(Rendering rendering)
	{
		lock (this.running)
		{
			this.running.Add(rendering);

			if (this.thread is null)
			{
				this.thread = new Thread(Run) { IsBackground = true, Name = $"{nameof(V8MarkdownRenderer)} {nameof(Stopper)}", };

				this.thread.UnsafeStart();
			}
			else if (rendering.Deadline < this.next)
			{
				Monitor.Pulse(this.running);
			}
		}
	}

	// The renderer is disposed: the thread ends with the last rendering
	public void End()
	{
		lock (this.running)
		{
			this.ending = true;

			Monitor.Pulse(this.running);
		}
	}

	public void Remove(Rendering rendering)
	{
		lock (this.running)
		{
			this.running.Remove(rendering);

			if (this.ending && this.running.Count == 0)
			{
				Monitor.Pulse(this.running);
			}
		}
	}

	// A rendering was stopped
	public void Wake()
	{
		lock (this.running)
		{
			Monitor.Pulse(this.running);
		}
	}

	// The timestamp of the next check. A call of its own, so the thread keeps no rendering in a local while it waits
	private long Check(long now)
	{
		long earliest = long.MaxValue;

		foreach (Rendering rendering in this.running)
		{
			earliest = Math.Min(earliest, rendering.Check(now));
		}

		return earliest;
	}

	private void Run()
	{
		lock (this.running)
		{
			while (!this.ending || this.running.Count > 0)
			{
				long now = Stopwatch.GetTimestamp();

				this.next = Check(now);

				if (this.next == long.MaxValue)
				{
					Monitor.Wait(this.running);
				}
				else
				{
					double milliseconds = Math.Ceiling(Stopwatch.GetElapsedTime(now, this.next).TotalMilliseconds);

					Monitor.Wait(this.running, (int)Math.Clamp(milliseconds, 1, int.MaxValue));
				}
			}

			this.thread = null;
		}
	}
}