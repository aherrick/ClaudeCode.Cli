namespace ClaudeCode.Cli;

/// <summary>The tokens a query used, and what they cost.</summary>
/// <param name="InputTokens">Tokens in that weren't cached.</param>
/// <param name="CacheCreationInputTokens">Tokens in that were written to the prompt cache.</param>
/// <param name="CacheReadInputTokens">Tokens in that were read from the prompt cache, which cost much less.</param>
/// <param name="OutputTokens">Tokens out, thinking included.</param>
/// <param name="CostUsd">
/// What the query cost at API prices, as Claude Code counts it. On a Claude plan it isn't charged: the plan's usage limits are
/// what a query spends, and <see cref="ClaudeResult.RateLimits"/> says how much of them is used.
/// </param>
public sealed record ClaudeUsage(
    int InputTokens,
    int CacheCreationInputTokens,
    int CacheReadInputTokens,
    int OutputTokens,
    decimal CostUsd
)
{
    /// <summary>All the tokens in, cached or not.</summary>
    public int TotalInputTokens => InputTokens + CacheCreationInputTokens + CacheReadInputTokens;

    /// <inheritdoc/>
    public override string ToString() =>
        $"{TotalInputTokens:N0} tokens in ({CacheReadInputTokens:N0} cached), {OutputTokens:N0} out, ${CostUsd:0.####} at API prices";
}
