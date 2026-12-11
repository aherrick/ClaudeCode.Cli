namespace ClaudeCode.Cli;

/// <summary>
/// Claude Code couldn't answer: it isn't installed, it reported an error, it stopped without an answer, or its answer didn't
/// fit the type it was read into. Or a session message didn't get through: the session isn't running, or didn't get it.
/// </summary>
/// <param name="message">What went wrong, with what Claude Code said.</param>
/// <param name="innerException">The error behind it, if any.</param>
public sealed class ClaudeException(string message, Exception? innerException = null) : Exception(message, innerException)
{
    /// <summary>
    /// How much of the Claude plan's usage limits is used, if Claude Code said before it failed. When a limit is reached, it
    /// says when the limit starts over.
    /// </summary>
    public ClaudeRateLimits? RateLimits { get; init; }
}
