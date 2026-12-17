using System.Text.Json;

namespace ClaudeCode.Cli;

/// <summary>How a <see cref="ClaudeClient"/> runs Claude Code.</summary>
public sealed class ClaudeOptions
{
    /// <summary>
    /// The model: an alias such as <see cref="ClaudeModel.Opus"/>, which is always the newest of its family, or a full model
    /// name such as <c>"claude-opus-4-8"</c>. Null uses Claude Code's default.
    /// </summary>
    public ClaudeModel? Model { get; set; }

    /// <summary>How much Claude thinks, such as <see cref="ClaudeEffort.High"/>. Null uses Claude Code's default.</summary>
    public ClaudeEffort? Effort { get; set; }

    /// <summary>Replaces Claude Code's own system prompt, which is written for coding. Null keeps Claude Code's.</summary>
    public string? SystemPrompt { get; set; }

    /// <summary>
    /// How typed answers are read. Null reads them the way ASP.NET Core reads JSON, matching property names in any case. In a
    /// Native AOT or file-based app, where reflection is off, use the options of your JsonSerializerContext.
    /// </summary>
    public JsonSerializerOptions? JsonSerializerOptions { get; set; }

    /// <summary>How long a query may take before it's stopped with a <see cref="TimeoutException"/>. Ten minutes by default.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The Claude Code executable. Null looks on the PATH, in ~/.local/bin where Claude Code's installer puts it, and in Claude
    /// Code's extension for VS Code.
    /// </summary>
    public string? CliPath { get; set; }

    /// <summary>
    /// Claude Code's config folder, which holds its sign-in, to use another account than the usual one. Sign in to it once,
    /// with <c>CLAUDE_CONFIG_DIR</c> set to it: <c>claude auth login</c>. Null uses <c>CLAUDE_CONFIG_DIR</c>, or else
    /// <c>~/.claude</c>.
    /// </summary>
    public string? ConfigDirectory { get; set; }
}
