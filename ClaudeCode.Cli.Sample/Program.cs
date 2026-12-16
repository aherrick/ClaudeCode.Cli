using ClaudeCode.Cli;

// Tries the package with the Claude Code on this machine: Haiku at low effort, so it uses little of the plan.
//   dotnet run                  asks a question, showing the answer as it's written, then asks for a typed answer
//   dotnet run -- photo.jpg     also asks about a photo
var client = new ClaudeClient(
    new ClaudeOptions
    {
        Model = ClaudeModel.Haiku,
        Effort = ClaudeEffort.Low,
        SystemPrompt = "Answer in one short sentence.",
    }
);

var hello = await client.QueryAsync("Hello, Claude! Who are you?", Console.Write);
Console.WriteLine();
Console.WriteLine($"{hello.Model}: {hello.Usage}, {hello.Duration.TotalSeconds:F1}s");
Console.WriteLine($"Plan limits: {hello.RateLimits?.ToString() ?? "not reported"}");

var city = await client.QueryAsync<City>("What's the largest city in Japan?", City.Schema);
Console.WriteLine($"{city.Data.Name}, {city.Data.Country}: population {city.Data.Population:N0}");

if (args is [var photo])
{
    var picture = await client.QueryAsync(["What's in this picture?", ClaudeContent.Image(photo)]);
    Console.WriteLine(picture.Text);
    Console.WriteLine(picture.Usage);
}

record City(string Name, string Country, long Population)
{
    public const string Schema = """
        {
          "type": "object",
          "properties": {
            "name": { "type": "string" },
            "country": { "type": "string" },
            "population": { "type": "integer" }
          },
          "required": ["name", "country", "population"],
          "additionalProperties": false
        }
        """;
}
