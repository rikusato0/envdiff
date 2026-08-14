using System.Text.Json.Serialization;

namespace EnvDiff;

/// <summary>One difference as it appears in <c>--json</c> output.</summary>
public sealed record DiffEntry(string Key, string Kind, string? Left, string? Right);

/// <summary>The whole <c>--json</c> payload.</summary>
public sealed record DiffReport(string Left, string Right, bool Same, IReadOnlyList<DiffEntry> Differences);

/// <summary>
/// Source-generated serialisation for <see cref="DiffReport"/>.
/// </summary>
/// <remarks>
/// Reflection-based <c>JsonSerializer</c> cannot survive trimming, and this
/// tool publishes trimmed. The generator emits the metadata at compile time so
/// the single-file binary stays small and the JSON keeps working.
/// </remarks>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DiffReport))]
internal sealed partial class ReportJsonContext : JsonSerializerContext;
