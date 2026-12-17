using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClaudeCode.Cli;

/// <summary>
/// Asks Claude through the Claude Code CLI installed on this machine (<c>claude -p</c>), so queries use the Claude plan or API
/// key that Claude Code is signed in to, and count against the same usage limits. Claude gets the prompt and the system prompt
/// and nothing else: no tools, files, settings, CLAUDE.md, plugins or MCP servers, and the conversation isn't saved. Each query
/// runs Claude Code once, and queries can run at the same time. <see cref="SendSessionMessageAsync"/> passes a message on to a
/// Claude Code session that's running on this machine.
/// </summary>
public sealed class ClaudeClient
{
    // Typed answers are read the way ASP.NET Core reads JSON: property names match in any case.
    static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // Claude Code runs in a folder of its own, so no project's settings apply. System prompts wait there while it runs.
    static readonly string Folder = Path.Combine(Path.GetTempPath(), "ClaudeCode.Cli");

    readonly ClaudeOptions options;
    string? cli;

    /// <summary>A client that runs Claude Code with these options, or with Claude Code's defaults.</summary>
    public ClaudeClient(ClaudeOptions? options = null) => this.options = options ?? new();

    /// <summary>Asks Claude in text.</summary>
    public Task<ClaudeResult> QueryAsync(string prompt, CancellationToken cancellationToken = default) =>
        QueryAsync([ClaudeContent.Text(prompt)], cancellationToken);

    /// <summary>Asks Claude with text and images.</summary>
    public async Task<ClaudeResult> QueryAsync(
        IEnumerable<ClaudeContent> content,
        CancellationToken cancellationToken = default
    )
    {
        var (result, _) = await AskAsync(content, null, null, cancellationToken);
        return result;
    }

    /// <summary>Asks Claude in text, and passes on the answer as Claude writes it.</summary>
    /// <param name="prompt">The question.</param>
    /// <param name="onText">Gets each piece of the answer as Claude writes it, in order.</param>
    /// <param name="cancellationToken">Stops Claude Code.</param>
    /// <returns>The result, with the whole answer.</returns>
    public Task<ClaudeResult> QueryAsync(
        string prompt,
        Action<string> onText,
        CancellationToken cancellationToken = default
    ) => QueryAsync([ClaudeContent.Text(prompt)], onText, cancellationToken);

    /// <summary>Asks Claude with text and images, and passes on the answer as Claude writes it.</summary>
    /// <param name="content">The question: text and images.</param>
    /// <param name="onText">Gets each piece of the answer as Claude writes it, in order.</param>
    /// <param name="cancellationToken">Stops Claude Code.</param>
    /// <returns>The result, with the whole answer.</returns>
    public async Task<ClaudeResult> QueryAsync(
        IEnumerable<ClaudeContent> content,
        Action<string> onText,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(onText);
        var (result, _) = await AskAsync(content, null, onText, cancellationToken);
        return result;
    }

    /// <summary>Asks Claude in text, for an answer in the schema's shape, read into <typeparamref name="T"/>.</summary>
    /// <param name="prompt">The question.</param>
    /// <param name="schema">The JSON Schema that the answer follows.</param>
    /// <param name="cancellationToken">Stops Claude Code.</param>
    public Task<ClaudeResult<T>> QueryAsync<T>(
        string prompt,
        string schema,
        CancellationToken cancellationToken = default
    ) => QueryAsync<T>([ClaudeContent.Text(prompt)], schema, cancellationToken);

    /// <summary>Asks Claude with text and images, for an answer in the schema's shape, read into <typeparamref name="T"/>.</summary>
    /// <param name="content">The question: text and images.</param>
    /// <param name="schema">The JSON Schema that the answer follows.</param>
    /// <param name="cancellationToken">Stops Claude Code.</param>
    public async Task<ClaudeResult<T>> QueryAsync<T>(
        IEnumerable<ClaudeContent> content,
        string schema,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(schema);
        // Compacted, so it takes less of the command line, and checked before Claude Code starts.
        string compact;
        try
        {
            compact =
                JsonNode.Parse(schema)?.ToJsonString()
                ?? throw new ArgumentException("The schema is null in JSON.", nameof(schema));
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"The schema isn't JSON: {e.Message}", nameof(schema), e);
        }
        var (result, structuredOutput) = await AskAsync(content, compact, null, cancellationToken);
        T? data;
        try
        {
            data = structuredOutput is { } json
                ? json.Deserialize<T>(options.JsonSerializerOptions ?? JsonOptions)
                : default;
        }
        catch (JsonException e)
        {
            throw new ClaudeException($"Claude's answer doesn't fit {typeof(T).Name}: {e.Message} It said: {result.Text}", e)
            {
                RateLimits = result.RateLimits,
            };
        }
        return data is null
            ? throw new ClaudeException($"Claude didn't answer in the schema's shape. It said: {result.Text}")
            {
                RateLimits = result.RateLimits,
            }
            : new ClaudeResult<T>(result, data);
    }

    /// <summary>
    /// Sends a message to a Claude Code session that's running on this machine, such as a chat in VS Code. The session gets it
    /// as a message from another session, and if it's idle, it starts on it right away.
    /// </summary>
    /// <remarks>
    /// Only a Claude Code session can send one, with its SendMessage tool, so this runs Claude Code once, on Haiku, with
    /// SendMessage as its only tool. Of the options, it uses only <see cref="ClaudeOptions.CliPath"/> and
    /// <see cref="ClaudeOptions.Timeout"/>. It returns once the session has the message, which isn't always once it acts on it:
    /// a session can hold a message from another session for its user to approve.
    /// </remarks>
    /// <param name="sessionId">
    /// The session's id: the name of its transcript, which Claude Code's hooks get too, and <c>claude --resume</c> takes.
    /// </param>
    /// <param name="message">What to tell the session.</param>
    /// <param name="cancellationToken">Stops Claude Code.</param>
    /// <exception cref="ClaudeException">The session isn't running, or didn't get the message.</exception>
    public async Task SendSessionMessageAsync(
        string sessionId,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        // Sessions send messages to each other by name.
        var name =
            SessionName(sessionId) ?? throw new ClaudeException($"Session {sessionId} isn't running on this machine.");

        var start = Start(tools: "SendMessage");
        Add(start, "--allowedTools", "SendMessage");
        Add(start, "--model", ClaudeModel.Haiku.Value);
        var prompt = $"""
            Use the SendMessage tool to send exactly this message to the session named "{name}":

            {message}

            Do nothing else. Then reply with exactly SENT, or FAILED and the reason.
            """;
        var (output, errors, exitCode) = await RunAsync(
            start,
            UserMessage([ClaudeContent.Text(prompt).ToBlock()]),
            cancellationToken
        );
        // Read throws when Claude Code fails, as at a usage limit. Then the tool's own result says whether the session got the
        // message, whatever Claude answered.
        var (result, _) = Read(output, errors, exitCode);
        if (!Delivered(output))
        {
            throw new ClaudeException($"The session didn't get the message. Claude said: {result.Text}")
            {
                RateLimits = result.RateLimits,
            };
        }
    }

    async Task<(ClaudeResult Result, JsonElement? StructuredOutput)> AskAsync(
        IEnumerable<ClaudeContent> content,
        string? schema,
        Action<string>? onText,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(content);
        JsonNode[] blocks =
        [
            .. content.Select(part =>
                part?.ToBlock() ?? throw new ArgumentException("A piece of the prompt is null.", nameof(content))
            ),
        ];
        if (blocks.Length == 0)
            throw new ArgumentException("The prompt is empty.", nameof(content));

        // Claude answers from the prompt alone.
        var start = Start(tools: "");
        Add(start, "--model", options.Model?.Value);
        Add(start, "--effort", options.Effort?.Value);
        Add(start, "--json-schema", schema);
        // Each piece of the answer as it's written, besides the steps.
        if (onText is not null)
            start.ArgumentList.Add("--include-partial-messages");

        // The system prompt goes in a file, because a long one doesn't fit on the command line.
        var systemPromptFile = string.IsNullOrEmpty(options.SystemPrompt)
            ? null
            : Path.Combine(Folder, $"{Guid.NewGuid():N}.md");
        try
        {
            if (systemPromptFile is not null)
            {
                await File.WriteAllTextAsync(systemPromptFile, options.SystemPrompt, cancellationToken);
                Add(start, "--system-prompt-file", systemPromptFile);
            }
            var (output, errors, exitCode) = await RunAsync(start, UserMessage(blocks), cancellationToken, onText);
            return Read(output, errors, exitCode);
        }
        finally
        {
            if (systemPromptFile is not null)
                TryDelete(systemPromptFile);
        }
    }

    // Claude Code with only these tools ("" for none), and no customizations or slash commands, in a conversation that isn't
    // saved. The prompt goes in as a line of JSON, and each step comes out as one.
    ProcessStartInfo Start(string tools)
    {
        cli ??= options.CliPath ?? FindCli();
        Directory.CreateDirectory(Folder);
        var start = new ProcessStartInfo(cli)
        {
            WorkingDirectory = Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true,
        };
        string[] arguments =
        [
            "-p",
            "--tools",
            tools,
            "--safe-mode",
            "--disable-slash-commands",
            "--no-session-persistence",
            "--input-format",
            "stream-json",
            "--output-format",
            "stream-json",
            "--verbose",
        ];
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        // Another config folder holds another account's sign-in.
        if (!string.IsNullOrWhiteSpace(options.ConfigDirectory))
            start.Environment["CLAUDE_CONFIG_DIR"] = options.ConfigDirectory;
        return start;
    }

    static void Add(ProcessStartInfo start, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        start.ArgumentList.Add(name);
        start.ArgumentList.Add(value);
    }

    // The prompt, as the line of JSON that Claude Code reads. Built from JSON nodes, which need no reflection, so it works in
    // Native AOT and file-based apps too.
    static string UserMessage(JsonNode[] blocks) =>
        new JsonObject
        {
            ["type"] = "user",
            ["message"] = new JsonObject { ["role"] = "user", ["content"] = new JsonArray(blocks) },
        }.ToJsonString();

    // Runs Claude Code with the message on its standard input, and returns what it printed. With onText, each piece of the
    // answer goes to it as it's printed.
    async Task<(string Output, string Errors, int ExitCode)> RunAsync(
        ProcessStartInfo start,
        string message,
        CancellationToken cancellationToken,
        Action<string>? onText = null
    )
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stop.CancelAfter(options.Timeout);
        using var process = new Process { StartInfo = start };
        var started = false;
        try
        {
            try
            {
                // Off the caller's thread, because starting Claude Code can take seconds, as when antivirus scans it.
                started = await Task.Run(() => process.Start(), stop.Token);
            }
            catch (Win32Exception e)
            {
                throw new ClaudeException($"Couldn't start Claude Code at {start.FileName}: {e.Message}", e);
            }
            // Cancelled or timed out while it started: stop it before it gets the prompt.
            stop.Token.ThrowIfCancellationRequested();
            var reading = onText is null
                ? process.StandardOutput.ReadToEndAsync(CancellationToken.None)
                : ReadAsync(process.StandardOutput, onText, stop.Token);
            var readingErrors = process.StandardError.ReadToEndAsync(CancellationToken.None);
            try
            {
                await process.StandardInput.WriteLineAsync(message).WaitAsync(stop.Token);
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // It stopped before it read the prompt. What it printed says why.
            }
            var output = await reading.WaitAsync(stop.Token);
            await process.WaitForExitAsync(stop.Token);
            return (output, await readingErrors.WaitAsync(stop.Token), process.ExitCode);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Claude Code didn't answer within {options.Timeout}.");
        }
        finally
        {
            // Cancelled, timed out or failed: don't leave it running.
            if (started && !process.HasExited)
                Kill(process);
        }
    }

    // Reads what Claude Code prints, line by line, and passes on each piece of the answer as it comes. Once the query is cancelled
    // or times out, it passes on nothing more.
    static async Task<string> ReadAsync(StreamReader output, Action<string> onText, CancellationToken cancellationToken)
    {
        var all = new StringBuilder();
        while (await output.ReadLineAsync(cancellationToken) is { } line)
        {
            all.Append(line).Append('\n');
            if (!cancellationToken.IsCancellationRequested && TextDelta(line) is { Length: > 0 } text)
                onText(text);
        }
        return all.ToString();
    }

    // A piece of the answer, which Claude Code prints with --include-partial-messages as
    // {"type":"stream_event","event":{"type":"content_block_delta","delta":{"type":"text_delta","text":"..."}}}.
    static string? TextDelta(string line) =>
        line.StartsWith('{')
        && Parse(line) is { } step
        && GetString(step, "type") == "stream_event"
        && step.TryGetProperty("event", out var streamed)
        && GetString(streamed, "type") == "content_block_delta"
        && streamed.TryGetProperty("delta", out var delta)
        && GetString(delta, "type") == "text_delta"
            ? GetString(delta, "text")
            : null;

    // Claude Code prints a line of JSON for each step. The init step names the model, a rate_limit_event says how much of the
    // plan's usage limits is used, and the result step has the answer.
    static (ClaudeResult Result, JsonElement? StructuredOutput) Read(string output, string errors, int exitCode)
    {
        string? model = null;
        JsonElement? limits = null;
        JsonElement? result = null;
        foreach (var step in Steps(output))
        {
            switch (GetString(step, "type"))
            {
                case "system" when GetString(step, "subtype") == "init":
                    model = GetString(step, "model");
                    break;
                case "rate_limit_event" when step.TryGetProperty("rate_limit_info", out var info):
                    limits = info;
                    break;
                case "result":
                    result = step;
                    break;
            }
        }

        // Failed or not, the limits say how much of the plan is used, and at a limit, when it starts over.
        var rateLimits = RateLimits(limits);
        if (result is not { } done)
        {
            throw new ClaudeException(
                $"Claude Code stopped without an answer (exit code {exitCode}). {errors.Trim()}".TrimEnd()
            )
            {
                RateLimits = rateLimits,
            };
        }
        var failed = done.TryGetProperty("is_error", out var isError) && isError.ValueKind == JsonValueKind.True;
        if (failed || GetString(done, "subtype") is { } subtype && subtype != "success")
        {
            throw new ClaudeException($"Claude Code: {GetString(done, "result") ?? GetString(done, "subtype")}")
            {
                RateLimits = rateLimits,
            };
        }

        var usage = done.TryGetProperty("usage", out var tokens) ? tokens : default;
        var cost =
            done.TryGetProperty("total_cost_usd", out var dollars)
            && dollars.ValueKind == JsonValueKind.Number
            && dollars.TryGetDecimal(out var value)
                ? value
                : 0;
        return (
            new ClaudeResult(
                GetString(done, "result") ?? "",
                model,
                new ClaudeUsage(
                    (int)GetNumber(usage, "input_tokens"),
                    (int)GetNumber(usage, "cache_creation_input_tokens"),
                    (int)GetNumber(usage, "cache_read_input_tokens"),
                    (int)GetNumber(usage, "output_tokens"),
                    cost
                ),
                rateLimits,
                TimeSpan.FromMilliseconds(GetNumber(done, "duration_ms"))
            ),
            done.TryGetProperty("structured_output", out var structured) && structured.ValueKind != JsonValueKind.Null
                ? structured
                : null
        );
    }

    // Whether the SendMessage tool says the session got the message: its result is {"success":true,...} when it did.
    static bool Delivered(string output)
    {
        foreach (var step in Steps(output))
        {
            if (
                GetString(step, "type") != "user"
                || !step.TryGetProperty("message", out var message)
                || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("content", out var content)
                || content.ValueKind != JsonValueKind.Array
            )
                continue;
            foreach (var block in content.EnumerateArray())
            {
                if (
                    GetString(block, "type") == "tool_result"
                    && Parse(ToolResultText(block)) is { ValueKind: JsonValueKind.Object } answer
                    && answer.TryGetProperty("success", out var success)
                    && success.ValueKind == JsonValueKind.True
                )
                    return true;
            }
        }
        return false;
    }

    // A tool's result: text, or blocks of text.
    static string ToolResultText(JsonElement block) =>
        block.TryGetProperty("content", out var content)
            ? content.ValueKind switch
            {
                JsonValueKind.String => content.GetString() ?? "",
                JsonValueKind.Array => string.Concat(content.EnumerateArray().Select(part => GetString(part, "text"))),
                _ => "",
            }
            : "";

    // Claude Code prints a line of JSON for each step.
    static IEnumerable<JsonElement> Steps(string output)
    {
        foreach (var line in output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith('{') && Parse(line) is { } step)
                yield return step;
        }
    }

    static JsonElement? Parse(string json)
    {
        try
        {
            return JsonElement.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static ClaudeRateLimits? RateLimits(JsonElement? info)
    {
        if (info is not { ValueKind: JsonValueKind.Object } limits)
            return null;
        var windows = new Dictionary<string, ClaudeRateLimit>();
        if (limits.TryGetProperty("unifiedWindows", out var all) && all.ValueKind == JsonValueKind.Object)
        {
            foreach (var window in all.EnumerateObject())
                windows[window.Name] = Window(window.Value);
        }
        // Without unifiedWindows, the one limit it names.
        else if (GetString(limits, "rateLimitType") is { } name)
        {
            windows[name] = Window(limits);
        }
        return new ClaudeRateLimits(GetString(limits, "status"), windows);

        static ClaudeRateLimit Window(JsonElement window) =>
            new(
                GetNumber(window, "utilization"),
                GetNumber(window, "resetsAt") is > 0 and var seconds
                    ? DateTimeOffset.FromUnixTimeSeconds((long)seconds)
                    : null,
                GetString(window, "status")
            );
    }

    static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    static double GetNumber(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : 0;

    static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            // It exited meanwhile.
        }
    }

    static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Claude Code still has it open as it stops. It's in the temp folder, which gets cleaned up.
        }
    }

    // The name of a session that's running, from Claude Code's list of them: a file for each process in the sessions folder of
    // its config folder, with the session's id, the process's id and the name that other sessions send messages to.
    string? SessionName(string sessionId)
    {
        var config =
            !string.IsNullOrWhiteSpace(options.ConfigDirectory) ? options.ConfigDirectory
            : Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } folder ? folder
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
        var sessions = Path.Combine(config, "sessions");
        if (!Directory.Exists(sessions))
            return null;
        foreach (var file in Directory.EnumerateFiles(sessions, "*.json"))
        {
            string json;
            try
            {
                json = File.ReadAllText(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue; // Claude Code is writing it, or its session just ended.
            }
            if (
                Parse(json) is { } session
                && GetString(session, "sessionId") == sessionId
                && GetString(session, "name") is { Length: > 0 } name
                && GetNumber(session, "pid") is > 0 and var processId
                && IsRunning((int)processId)
            )
                return name;
        }
        return null;
    }

    // A session's file can outlive its process, as when Claude Code is killed.
    static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    // Claude Code's executable: on the PATH, from Claude Code's installer in ~/.local/bin, or else the one that comes with the
    // newest Claude Code extension for VS Code.
    static string FindCli()
    {
        var name = OperatingSystem.IsWindows() ? "claude.exe" : "claude";
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var extensions = new[] { ".vscode", ".vscode-insiders" }
            .Select(editor => Path.Combine(home, editor, "extensions"))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.GetDirectories(folder, "anthropic.claude-code-*"))
            .OrderByDescending(folder =>
                Path.GetFileName(folder)
                    .Split('-')
                    .Select(part => Version.TryParse(part, out var version) ? version : null)
                    .FirstOrDefault(version => version is not null)
            )
            .Select(folder => Path.Combine(folder, "resources", "native-binary", name));
        return (Environment.GetEnvironmentVariable("PATH") ?? "")
                .Split(Path.PathSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(folder => Path.Combine(folder.Trim('"'), name))
                .Append(Path.Combine(home, ".local", "bin", name))
                .Concat(extensions)
                .FirstOrDefault(File.Exists)
            ?? throw new ClaudeException(
                "Claude Code isn't installed. Install it (https://code.claude.com/docs/en/setup) and run claude once to sign in, "
                    + "or set ClaudeOptions.CliPath."
            );
    }
}
