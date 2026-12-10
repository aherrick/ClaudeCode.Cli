namespace ClaudeCode.Cli;

/// <summary>
/// A model for <see cref="ClaudeOptions.Model"/>. <see cref="Opus"/>, <see cref="Sonnet"/>, <see cref="Haiku"/> and
/// <see cref="Fable"/> are aliases: Claude Code turns each into the newest model of its family, so a new model arrives when
/// Claude Code updates, with no change to your code or this package. A string converts to a model, so
/// <c>Model = "claude-opus-4-8"</c> pins a version. <see cref="ClaudeResult.Model"/> says which model answered.
/// </summary>
/// <param name="Value">The model's name or alias, as Claude Code takes it.</param>
public readonly record struct ClaudeModel(string Value)
{
    /// <summary>The newest Opus.</summary>
    public static ClaudeModel Opus { get; } = new("opus");

    /// <summary>The newest Sonnet.</summary>
    public static ClaudeModel Sonnet { get; } = new("sonnet");

    /// <summary>The newest Haiku: the fastest, and the least of the plan.</summary>
    public static ClaudeModel Haiku { get; } = new("haiku");

    /// <summary>The newest Fable, Anthropic's most capable model, on plans that include it.</summary>
    public static ClaudeModel Fable { get; } = new("fable");

    /// <summary>A model by its full name, such as claude-opus-4-8, or by an alias.</summary>
    public static implicit operator ClaudeModel(string value) => new(value);

    /// <inheritdoc/>
    public override string ToString() => Value;
}
