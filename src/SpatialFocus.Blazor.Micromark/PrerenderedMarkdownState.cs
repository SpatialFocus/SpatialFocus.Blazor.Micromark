using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace SpatialFocus.Blazor.Micromark;

// The HTML of the prerender pass, handed to the interactive pass on the server through Blazor's persistent state, so that
// pass starts with it. One entry per markdown content, since that state accepts a key once and hands it out once
internal sealed class PrerenderedMarkdownState(IServiceProvider services) : IDisposable
{
	// The compressed bytes a page hands over at most, about half of the message that starts the circuit once Blazor has
	// encoded them. SignalR limits that message to 32 KB by default, and the application's own state shares it
	private const int Budget = 6 * 1024;

	private const string Prefix = "SpatialFocus.Blazor.Micromark:";

	// The compressed HTML by key. An entry stays for the scope's lifetime, for every component that shows its content
	private readonly Dictionary<string, byte[]> entries = new(StringComparer.Ordinal);

	// Absent in a host without prerendering, where nothing is kept or found
	private readonly PersistentComponentState? state = services.GetService<PersistentComponentState>();

	private int kept;

	private PersistingComponentStateSubscription? subscription;

	// MarkdownOptions is a record, whose text names every option
	public static string Key(string markdown, MarkdownOptions options) =>
		Prefix + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(options.ToString(), "\n", markdown))));

	public void Dispose() => this.subscription?.Dispose();

	// Called in the prerender pass. Beyond the budget the HTML stays behind, and the interactive pass renders it again
	public void Keep(string key, string html)
	{
		// Lets the trimmer drop the compression in WebAssembly
		if (OperatingSystem.IsBrowser() || this.state is null || this.entries.ContainsKey(key))
		{
			return;
		}

		byte[] compressed = Compress(html);

		if (this.kept + compressed.Length > Budget)
		{
			return;
		}

		this.entries[key] = compressed;
		this.kept += compressed.Length;

		// Into the state that goes to the server. WebAssembly renders with its first pass and needs none
		this.subscription ??= this.state.RegisterOnPersisting(Persist, RenderMode.InteractiveServer);
	}

	// Called in the interactive pass
	[UnconditionalSuppressMessage(
		"Trimming",
		"IL2026:RequiresUnreferencedCode",
		Justification = "The value is a byte array. The entries go to the server alone, which reads them back untrimmed.")]
	public bool TryGet(string key, [NotNullWhen(true)] out string? html)
	{
		if (OperatingSystem.IsBrowser())
		{
			html = null;

			return false;
		}

		if (!this.entries.TryGetValue(key, out byte[]? compressed))
		{
			if (this.state is null || !this.state.TryTakeFromJson(key, out compressed) || compressed is null)
			{
				html = null;

				return false;
			}

			this.entries[key] = compressed;
		}

		html = Decompress(compressed);

		return true;
	}

	private static byte[] Compress(string html)
	{
		using MemoryStream buffer = new();

		using (DeflateStream deflate = new(buffer, CompressionLevel.SmallestSize))
		{
			deflate.Write(Encoding.UTF8.GetBytes(html));
		}

		return buffer.ToArray();
	}

	private static string Decompress(byte[] compressed)
	{
		using DeflateStream deflate = new(new MemoryStream(compressed), CompressionMode.Decompress);
		using StreamReader reader = new(deflate, Encoding.UTF8);

		return reader.ReadToEnd();
	}

	[UnconditionalSuppressMessage(
		"Trimming",
		"IL2026:RequiresUnreferencedCode",
		Justification = "The value is a byte array. The entries go to the server alone, which reads them back untrimmed.")]
	private Task Persist()
	{
		foreach ((string key, byte[] compressed) in this.entries)
		{
			this.state!.PersistAsJson(key, compressed);
		}

		return Task.CompletedTask;
	}
}