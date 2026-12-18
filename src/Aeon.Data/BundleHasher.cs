using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Aeon.Data;

/// <summary>
/// Reproduces, in C#, the exact hash that scripts/build_bundle.py computes, so the
/// client can verify what it downloaded instead of trusting it.
///
/// build_bundle.py does:
///     payload = json.dumps({k: bundle[k] for k in keys if k in bundle},
///                         sort_keys=True, ensure_ascii=False,
///                         separators=(",", ":"))
///     version = hashlib.sha256(payload.encode("utf-8")).hexdigest()[:16]
///
/// Four things must match exactly, and each is a silent-wrong-answer trap:
///
///  1. Keys sorted RECURSIVELY. sort_keys=True sorts at every level, not just the top.
///  2. No whitespace anywhere (separators=(",", ":")).
///  3. Non-ASCII left as raw UTF-8 (ensure_ascii=False). System.Text.Json escapes
///     non-ASCII to \uXXXX by default, which would emit "\u2014" where Python writes
///     a literal em-dash. This is not hypothetical: 7 complexes and 1 concept in the
///     live bundle contain U+2014. JavaScriptEncoder.UnsafeRelaxedJsonEscaping is
///     required, and is safe here because we are verifying a file we then parse,
///     never embedding this string into HTML.
///  4. Hash the selected CONTENT arrays only - "version" and "generated_at" are
///     excluded, because they are metadata about the build, not part of its content.
///     Including them would make the hash self-referential and unverifiable.
///
/// V2 hashes six keys (complexes, circuits, conditioning, concepts, complex_redirects,
/// programs) so a change to redirects or programs bumps the version. V3 adds day_workouts;
/// V4 adds care (a nested object whose authored array order is preserved). V1 is the
/// legacy four-key hash; MatchesServedVersion accepts V1-V4 so an app built after this
/// change can verify both old and new bundles.
///
/// Note on key ordering: Python sorts strings by Unicode code point; .NET's ordinal
/// comparer orders by UTF-16 code unit. These differ only above the BMP. Every key in
/// this bundle is ASCII, so the two agree - but a future non-ASCII field name would
/// break this silently, so verification compares against the served version rather than
/// trusting it.
/// </summary>
public static class BundleHasher
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        SkipValidation = true,
        // Critical: without this, non-ASCII becomes \uXXXX and the hash never matches.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Canonicalise arbitrary bundle JSON bytes into the exact string Python's
    /// json.dumps(sort_keys=True, ensure_ascii=False, separators=(",", ":")) would
    /// produce for the same value.
    /// </summary>
    public static string Canonicalize(ReadOnlySpan<byte> json)
    {
        using var doc = JsonDocument.Parse(json.ToArray());
        var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            WriteCanonical(writer, doc.RootElement);
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement el)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                // Ordinal sort of every key, matching Python's sort_keys=True.
                foreach (var prop in el.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(prop.Name);
                    WriteCanonical(writer, prop.Value);
                }
                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in el.EnumerateArray())   // order preserved, never sorted
                {
                    WriteCanonical(writer, item);
                }
                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                writer.WriteStringValue(el.GetString());
                break;

            case JsonValueKind.Number:
                // Emit the source literal verbatim rather than round-tripping through a
                // double, so 5 stays "5" and never becomes "5.0" or "5E0".
                writer.WriteRawValue(el.GetRawText(), skipInputValidation: true);
                break;

            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;
            default:
                writer.WriteNullValue();
                break;
        }
    }

    /// <summary>
    /// Canonicalise only the selected content arrays, dropping version/generated_at.
    ///
    /// The top-level keys are emitted in ORDINAL SORT order, not in the order they
    /// appear in the file and not in the declaration order. Python's sort_keys=True
    /// sorts the outer object too. Hardcoding any other order - including "the
    /// natural reading order" - silently produces a different hash.
    ///
    /// Only keys PRESENT in the bundle are emitted. This matches the Python side
    /// ({k: bundle[k] for k in keys if k in bundle}) and allows the same function to
    /// verify legacy-shaped bundles.
    /// </summary>
    private static string CanonicalizePayloadOnly(ReadOnlySpan<byte> json, IReadOnlyList<string> keys)
    {
        using var doc = JsonDocument.Parse(json.ToArray());
        var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            foreach (var name in keys.OrderBy(n => n, StringComparer.Ordinal))
            {
                if (!doc.RootElement.TryGetProperty(name, out var arr))
                {
                    continue;
                }
                writer.WritePropertyName(name);
                WriteCanonical(writer, arr);
            }
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>Legacy four-key payload set (released app builds).</summary>
    public static readonly string[] PayloadKeysV1 = { "complexes", "circuits", "conditioning", "concepts" };

    /// <summary>Six-key payload set (adds redirects and programs).</summary>
    public static readonly string[] PayloadKeysV2 = { "complexes", "circuits", "conditioning", "concepts", "complex_redirects", "programs" };

    /// <summary>Seven-key payload set (adds day_workouts).</summary>
    public static readonly string[] PayloadKeysV3 = { "complexes", "circuits", "conditioning", "concepts", "complex_redirects", "programs", "day_workouts" };

    /// <summary>Eight-key payload set (adds care). Arrays inside care keep their authored order.</summary>
    public static readonly string[] PayloadKeysV4 = { "complexes", "circuits", "conditioning", "concepts", "complex_redirects", "programs", "day_workouts", "care" };

    /// <summary>Backward-compat name: the current (V4) payload key set.</summary>
    public static IReadOnlyList<string> PayloadKeys => PayloadKeysV4;

    /// <summary>SHA-256 of the canonical payload for the given key set, first 16 hex chars - matching Python.</summary>
    public static string ComputeVersion(ReadOnlySpan<byte> bundleJson, IReadOnlyList<string> keys)
    {
        var canonical = CanonicalizePayloadOnly(bundleJson, keys);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    /// <summary>SHA-256 of the canonical V4 payload, first 16 hex chars - matching Python.</summary>
    public static string ComputeVersion(ReadOnlySpan<byte> bundleJson)
        => ComputeVersion(bundleJson, PayloadKeysV4);

    /// <summary>Recompute a bundle's version and compare it to the served version.
    /// V1-V3 are accepted for old bundles; V4 is the current care-aware hash.</summary>
    public static bool MatchesServedVersion(ReadOnlySpan<byte> bundleJson, string servedVersion)
        => ComputeVersion(bundleJson, PayloadKeysV4) == servedVersion
           || ComputeVersion(bundleJson, PayloadKeysV3) == servedVersion
           || ComputeVersion(bundleJson, PayloadKeysV2) == servedVersion
           || ComputeVersion(bundleJson, PayloadKeysV1) == servedVersion;
}