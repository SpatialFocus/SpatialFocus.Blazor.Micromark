using System.Diagnostics.CodeAnalysis;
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
	private const string Prefix = "SpatialFocus.Blazor.Micromark:";

	// The HTML by key. An entry stays for the scope's lifetime, for every component that shows its content
	private readonly Dictionary<string, string> entries = new(StringComparer.Ordinal);

	// Absent in a host without prerendering, where nothing is kept or found
	private readonly PersistentComponentState? state = services.GetService<PersistentComponentState>();

	private PersistingComponentStateSubscription? subscription;

	// MarkdownOptions is a record, whose text names every option
	public static string Key(string markdown, MarkdownOptions options) =>
		Prefix + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(options.ToString(), "\n", markdown))));

	public void Dispose() => this.subscription?.Dispose();

	// Called in the prerender pass
	public void Keep(string key, string html)
	{
		if (this.state is null)
		{
			return;
		}

		this.entries[key] = html;

		// Into the state that goes to the server. WebAssembly renders with its first pass and needs none
		this.subscription ??= this.state.RegisterOnPersisting(Persist, RenderMode.InteractiveServer);
	}

	// Called in the interactive pass
	[UnconditionalSuppressMessage(
		"Trimming",
		"IL2026:RequiresUnreferencedCode",
		Justification = "The value is a string. The entries go to the server alone, which reads them back untrimmed.")]
	public bool TryGet(string key, [NotNullWhen(true)] out string? html)
	{
		if (this.entries.TryGetValue(key, out html))
		{
			return true;
		}

		if (this.state is null || !this.state.TryTakeFromJson(key, out html) || html is null)
		{
			return false;
		}

		this.entries[key] = html;

		return true;
	}

	[UnconditionalSuppressMessage(
		"Trimming",
		"IL2026:RequiresUnreferencedCode",
		Justification = "The value is a string. The entries go to the server alone, which reads them back untrimmed.")]
	private Task Persist()
	{
		foreach ((string key, string html) in this.entries)
		{
			this.state!.PersistAsJson(key, html);
		}

		return Task.CompletedTask;
	}
}