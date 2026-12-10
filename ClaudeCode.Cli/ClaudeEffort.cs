namespace ClaudeCode.Cli;

/// <summary>
/// Effort levels for <see cref="ClaudeOptions.Effort"/>: how much Claude thinks before it answers. Higher is slower and uses
/// more of the plan, and does better on hard problems. Any level Claude Code accepts also works as a plain string.
/// </summary>
public static class ClaudeEffort
{
    /// <summary>Least thinking: quick answers to simple questions.</summary>
    public const string Low = "low";

    /// <summary>Some thinking.</summary>
    public const string Medium = "medium";

    /// <summary>More thinking.</summary>
    public const string High = "high";

    /// <summary>Extra-high thinking, for coding and other long tasks.</summary>
    public const string XHigh = "xhigh";

    /// <summary>As much thinking as Claude needs.</summary>
    public const string Max = "max";
}
