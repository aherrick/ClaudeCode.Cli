using System.Text.Json.Nodes;

namespace ClaudeCode.Cli;

/// <summary>
/// A piece of a prompt: text or an image. A string converts to text, so a prompt can be
/// <c>["What style is this house?", ClaudeContent.Image("house.jpg")]</c>.
/// </summary>
public sealed class ClaudeContent
{
    readonly string? text;
    readonly string? mediaType;
    readonly string? base64;

    ClaudeContent(string? text, string? mediaType = null, string? base64 = null) =>
        (this.text, this.mediaType, this.base64) = (text, mediaType, base64);

    /// <summary>Text.</summary>
    public static ClaudeContent Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(text);
    }

    /// <summary>An image file: JPEG, PNG, GIF or WebP.</summary>
    public static ClaudeContent Image(string path)
    {
        var mediaType = MediaType(path);
        return Image(File.ReadAllBytes(path), mediaType);
    }

    /// <summary>An image's bytes, and its media type: image/jpeg, image/png, image/gif or image/webp.</summary>
    public static ClaudeContent Image(byte[] data, string mediaType)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);
        return new(null, mediaType, Convert.ToBase64String(data));
    }

    /// <summary>Text.</summary>
    public static implicit operator ClaudeContent(string text) => Text(text);

    // The content block that Claude Code passes on to Claude, in the Messages API's shape. A new one each time, because a JSON
    // node can be in only one message, and the same content can go in many.
    internal JsonObject ToBlock() =>
        text is not null
            ? new() { ["type"] = "text", ["text"] = text }
            : new()
            {
                ["type"] = "image",
                ["source"] = new JsonObject
                {
                    ["type"] = "base64",
                    ["media_type"] = mediaType,
                    ["data"] = base64,
                },
            };

    static string MediaType(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => throw new ArgumentException(
                $"Claude reads JPEG, PNG, GIF and WebP images, not {Path.GetFileName(path)}.",
                nameof(path)
            ),
        };
}
