namespace ClaudeCode.Cli;

/// <summary>
/// Claude Code couldn't answer: it isn't installed, it reported an error, it stopped without an answer, or its answer didn't
/// fit the type it was read into.
/// </summary>
/// <param name="message">What went wrong, with what Claude Code said.</param>
/// <param name="innerException">The error behind it, if any.</param>
public sealed class ClaudeException(string message, Exception? innerException = null) : Exception(message, innerException);
