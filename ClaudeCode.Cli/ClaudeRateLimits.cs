namespace ClaudeCode.Cli;

/// <summary>How much of the Claude plan's usage limits is used, as Claude Code reported it with the answer.</summary>
/// <param name="Status">Claude Code's status for the limits, such as allowed, or allowed_warning near a limit.</param>
/// <param name="Windows">Each limit by Claude Code's name for it, such as five_hour and seven_day.</param>
public sealed record ClaudeRateLimits(string? Status, IReadOnlyDictionary<string, ClaudeRateLimit> Windows)
{
    /// <summary>The five-hour limit.</summary>
    public ClaudeRateLimit? FiveHour => Windows.GetValueOrDefault("five_hour");

    /// <summary>The weekly limit.</summary>
    public ClaudeRateLimit? Weekly => Windows.GetValueOrDefault("seven_day");

    /// <inheritdoc/>
    public override string ToString() =>
        string.Join(", ", Windows.Select(window => $"{Name(window.Key)} {window.Value}"));

    static string Name(string window) =>
        window switch
        {
            "five_hour" => "5-hour",
            "seven_day" => "weekly",
            _ => window,
        };
}

/// <summary>One of the Claude plan's usage limits.</summary>
/// <param name="Utilization">How much of it is used, from 0 to 1.</param>
/// <param name="ResetsAt">When it starts over.</param>
/// <param name="Status">Claude Code's status for this limit, such as allowed.</param>
public sealed record ClaudeRateLimit(double Utilization, DateTimeOffset? ResetsAt, string? Status)
{
    /// <inheritdoc/>
    public override string ToString() =>
        ResetsAt is { } resetsAt ? $"{Utilization:P0} used, resets {resetsAt.ToLocalTime():g}" : $"{Utilization:P0} used";
}
