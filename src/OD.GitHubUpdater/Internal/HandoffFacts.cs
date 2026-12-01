using System.Text.Json;
using System.Text.Json.Serialization;

namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Facts persisted in the working folder so that the auxiliary process can perform the
/// replacement after the host has exited. Nothing comes from the network or from a free path:
/// every element is captured at preparation time.
/// </summary>
internal sealed class HandoffFacts
{
    [JsonPropertyName("targetPath")]
    public string TargetPath { get; init; } = string.Empty;

    [JsonPropertyName("targetOriginalHash")]
    public string? TargetOriginalHash { get; init; }

    [JsonPropertyName("newFilePath")]
    public string NewFilePath { get; init; } = string.Empty;

    [JsonPropertyName("expectedSize")]
    public long ExpectedSize { get; init; }

    [JsonPropertyName("expectedDigest")]
    public string? ExpectedDigest { get; init; }

    [JsonPropertyName("parentProcessId")]
    public int ParentProcessId { get; init; }

    [JsonPropertyName("parentStartTime")]
    [JsonConverter(typeof(DateTimeOffsetConverter))]
    public DateTimeOffset ParentStartTime { get; init; }

    [JsonPropertyName("originalWorkingDirectory")]
    public string OriginalWorkingDirectory { get; init; } = string.Empty;

    [JsonPropertyName("backupPath")]
    public string BackupPath { get; init; } = string.Empty;

    internal static string Serialize(HandoffFacts facts) =>
        JsonSerializer.Serialize(facts, Options);

    internal static HandoffFacts? Deserialize(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<HandoffFacts>(json, Options);
        }
        catch
        {
            return null;
        }
    }

    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };
}

/// <summary>Round-trips a <see cref="DateTimeOffset"/> as an ISO-8601 string with offset.</summary>
internal sealed class DateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString() ?? string.Empty;
        return DateTimeOffset.TryParse(text, null, System.Globalization.DateTimeStyles.RoundtripKind, out var value)
            ? value
            : default;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("o"));
}
