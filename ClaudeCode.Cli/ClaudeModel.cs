namespace ClaudeCode.Cli;

/// <summary>
/// Model aliases for <see cref="ClaudeOptions.Model"/>. Claude Code turns each alias into the newest model of its family, so
/// a new model arrives when Claude Code updates, with no change to your code or this package. To pin a version, use its full
/// name instead, such as <c>"claude-opus-4-8"</c>. <see cref="ClaudeResult.Model"/> says which model answered.
/// </summary>
public static class ClaudeModel
{
    /// <summary>The newest Opus.</summary>
    public const string Opus = "opus";

    /// <summary>The newest Sonnet.</summary>
    public const string Sonnet = "sonnet";

    /// <summary>The newest Haiku: the fastest, and the least of the plan.</summary>
    public const string Haiku = "haiku";

    /// <summary>The newest Fable, Anthropic's most capable model, on plans that include it.</summary>
    public const string Fable = "fable";
}
