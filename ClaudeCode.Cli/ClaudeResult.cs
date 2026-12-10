namespace ClaudeCode.Cli;

/// <summary>Claude's answer to a query.</summary>
/// <param name="Text">The answer. For a typed query, the JSON that <see cref="ClaudeResult{T}.Data"/> was read from.</param>
/// <param name="Model">
/// The model that answered, such as claude-opus-5-5: what an alias like <see cref="ClaudeModel.Opus"/> stood for.
/// </param>
/// <param name="Usage">The tokens the query used, and what they cost at API prices.</param>
/// <param name="RateLimits">
/// How much of the Claude plan's usage limits is used. Null when Claude Code doesn't say, as when it uses an API key.
/// </param>
/// <param name="Duration">How long Claude Code took.</param>
public record ClaudeResult(
    string Text,
    string? Model,
    ClaudeUsage Usage,
    ClaudeRateLimits? RateLimits,
    TimeSpan Duration
);

/// <summary>Claude's answer to a typed query.</summary>
/// <typeparam name="T">The type the answer is read into.</typeparam>
public sealed record ClaudeResult<T> : ClaudeResult
{
    /// <summary>A result with its typed answer.</summary>
    public ClaudeResult(ClaudeResult result, T data)
        : base(result) => Data = data;

    /// <summary>The answer, read from JSON in the schema's shape.</summary>
    public T Data { get; init; }
}
