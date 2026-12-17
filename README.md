# ClaudeCode.Cli

Ask Claude from .NET through the [Claude Code](https://code.claude.com/docs/en/overview) CLI installed on your machine.
Queries go through whatever Claude Code is signed in to, so a Claude plan works without an API key.

```csharp
using ClaudeCode.Cli;

var client = new ClaudeClient(new ClaudeOptions
{
    Model = ClaudeModel.Opus,
    Effort = ClaudeEffort.High,
});

var result = await client.QueryAsync("Hello, Claude!");
Console.WriteLine(result.Text);
```

It works only where Claude Code is installed and signed in, because it runs the `claude` command on the machine your code
runs on. For servers and the cloud, use the [Claude API](https://platform.claude.com) instead.

Unofficial: not made by or affiliated with Anthropic.

## Install

```
dotnet add package ClaudeCode.Cli
```

You need .NET 10 or later, and [Claude Code](https://code.claude.com/docs/en/setup): install it, then run `claude` once to
sign in.

## Images

```csharp
var result = await client.QueryAsync(
[
    "What style is this house?",
    ClaudeContent.Image("house.jpg"),
]);
```

Images can be JPEG, PNG, GIF or WebP, from a file or from bytes: `ClaudeContent.Image(bytes, "image/png")`.

## Answers as they're written

Pass `onText`, and each piece of the answer goes to it as Claude writes it:

```csharp
var result = await client.QueryAsync("Tell me a short story.", Console.Write);
```

The pieces come in order, and `result` has the whole answer, with its usage and limits, as usual. Typed answers come only
whole.

## Typed answers

Pass a JSON Schema, and Claude answers in its shape, read into your type:

```csharp
record City(string Name, string Country, long Population);

const string schema = """
    {
      "type": "object",
      "properties": {
        "name": { "type": "string" },
        "country": { "type": "string" },
        "population": { "type": "integer" }
      },
      "required": ["name", "country", "population"]
    }
    """;

var result = await client.QueryAsync<City>("What's the largest city in Japan?", schema);
Console.WriteLine(result.Data.Name);
```

Property names match in any case. Native AOT and file-based apps (`dotnet run app.cs`) turn reflection off, so there, read
typed answers through a `JsonSerializerContext`:

```csharp
var client = new ClaudeClient(new ClaudeOptions { JsonSerializerOptions = CityJson.Default.Options });

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(City))]
partial class CityJson : JsonSerializerContext;
```

## Models and effort

`ClaudeModel.Opus`, `Sonnet`, `Haiku` and `Fable` are aliases: Claude Code turns each into the newest model of its family.
When Anthropic releases a new Opus, you get it by updating Claude Code (`claude update`), with no change to your code or this
package. `result.Model` says which model answered, such as `claude-opus-5-5`.

To pin a version, use its full name:

```csharp
new ClaudeOptions { Model = "claude-opus-4-8" }
```

`ClaudeEffort` sets how much Claude thinks: `Low`, `Medium`, `High`, `XHigh` or `Max`. Leave `Model` or `Effort` null for
Claude Code's defaults. Both work like enums, and a string converts to either, so a model or level newer than this package
works too. Claude Code doesn't reject an effort level it doesn't know, so a mistyped string goes unnoticed: `ClaudeEffort`'s
levels avoid that.

## Usage, cost and limits

```csharp
Console.WriteLine(result.Usage);      // 915 tokens in (0 cached), 9 out, $0.0003 at API prices
Console.WriteLine(result.RateLimits); // 5-hour 75% used, resets 12/10/2026 9:30 AM, weekly 31% used, resets 12/16/2026 6:00 AM
```

`Usage.CostUsd` is what the query would cost at API prices, as Claude Code counts it. On a plan you don't pay it: queries
use up the plan's limits instead, and `RateLimits` says how much of each is used (`FiveHour`, `Weekly`). It's null when
Claude Code doesn't report them, as with an API key.

A query that fails, as when a limit is reached, throws a `ClaudeException` that has `RateLimits` too, so you can tell when
the limit starts over:

```csharp
catch (ClaudeException e) when (e.RateLimits?.FiveHour is { Utilization: >= 1 } fiveHour)
{
    Console.WriteLine($"Out of plan until {fiveHour.ResetsAt?.ToLocalTime():t}");
}
```

## Messages to running sessions

Pass a message on to a Claude Code session that's running on this machine, such as a chat in VS Code, by its session id:

```csharp
await client.SendSessionMessageAsync(sessionId, "Your usage limit has reset. Please continue where you left off.");
```

The session gets it as a message from another session, and if it's idle, it starts on it right away: that's how a program can
wake a chat that stopped at a usage limit. A session's id names its transcript in `~/.claude/projects`; Claude Code's hooks
get it too, and `claude --resume` takes it.

Only a Claude Code session can send one, with its SendMessage tool, so each message runs Claude Code once, on Haiku, with
SendMessage as its only tool. That takes a few seconds and costs about $0.001 at API prices. It returns once the session has
the message, and throws a `ClaudeException` when the session isn't running or doesn't get it. Getting a message isn't always
acting on it: a session can hold one from another session for its user to approve.

It finds the session in Claude Code's list of running ones (`~/.claude/sessions`, or in `ConfigDirectory` or `CLAUDE_CONFIG_DIR`) and relies on its
messaging between sessions. Claude Code documents neither, so an update could change them.

## Options

| Option | Default | Meaning |
|---|---|---|
| `Model` | Claude Code's | An alias from `ClaudeModel`, or a full model name |
| `Effort` | Claude Code's | A level from `ClaudeEffort` |
| `SystemPrompt` | Claude Code's | Replaces Claude Code's own system prompt, which is written for coding and adds a few thousand tokens to each query |
| `JsonSerializerOptions` | Web defaults | How typed answers are read |
| `Timeout` | 10 minutes | Throws `TimeoutException` after this |
| `CliPath` | Found for you | The `claude` executable. Without it, it's looked for on the PATH, in `~/.local/bin`, and in Claude Code's VS Code extension |
| `ConfigDirectory` | `CLAUDE_CONFIG_DIR`, or `~/.claude` | Claude Code's config folder, which holds its sign-in. Another folder is another account: sign in to it once, with `CLAUDE_CONFIG_DIR` set to it, using `claude auth login` |

Every `QueryAsync` takes a `CancellationToken`. When Claude Code reports an error, such as a model you don't have access to,
`QueryAsync` throws a `ClaudeException` with Claude Code's message. `SendSessionMessageAsync` uses only `Timeout`, `CliPath`
and `ConfigDirectory`.

## How it works

Each query runs `claude -p` once, in a temporary folder, and sends the prompt as JSON on standard input. With `onText`, Claude
Code also prints each piece of the answer as it's written (`--include-partial-messages`). Claude gets your prompt and
system prompt and nothing else: no tools, files, settings, `CLAUDE.md`, plugins, MCP servers or slash commands, and the
conversation isn't saved. Starting Claude Code takes a few seconds, so every query takes at least that long. Queries
count against the same plan limits as using Claude Code yourself, and several can run at once. A session message runs it the
same way, with SendMessage as Claude's only tool.

If `ANTHROPIC_API_KEY` is set, Claude Code uses it instead of your plan, and the API bills you. If Claude Code rejects an
option, update it with `claude update`.
