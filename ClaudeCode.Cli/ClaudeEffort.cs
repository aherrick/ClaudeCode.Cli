namespace ClaudeCode.Cli;

/// <summary>
/// An effort level for <see cref="ClaudeOptions.Effort"/>: how much Claude thinks before it answers. Higher is slower and uses
/// more of the plan, and does better on hard problems. A string converts to a level, so one newer than this package works too.
/// </summary>
/// <param name="Value">The level, as Claude Code takes it.</param>
public readonly record struct ClaudeEffort(string Value)
{
    /// <summary>Least thinking: quick answers to simple questions.</summary>
    public static ClaudeEffort Low { get; } = new("low");

    /// <summary>Some thinking.</summary>
    public static ClaudeEffort Medium { get; } = new("medium");

    /// <summary>More thinking.</summary>
    public static ClaudeEffort High { get; } = new("high");

    /// <summary>Extra-high thinking, for coding and other long tasks.</summary>
    public static ClaudeEffort XHigh { get; } = new("xhigh");

    /// <summary>As much thinking as Claude needs.</summary>
    public static ClaudeEffort Max { get; } = new("max");

    /// <summary>A level by name, such as high.</summary>
    public static implicit operator ClaudeEffort(string value) => new(value);

    /// <inheritdoc/>
    public override string ToString() => Value;
}
