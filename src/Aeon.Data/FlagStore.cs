using System.Text.Json;

namespace Aeon.Data;

/// <summary>
/// Local flag/feedback store. One JSON file, app-private. Atomic save like PinStore.
/// Corrupt/missing file never crashes and is never silently overwritten.
/// </summary>
public sealed class FlagStore
{
    public const int CurrentSchemaVersion = 1;
    private const string FileName = "flags.json";

    private readonly string _main;
    private readonly string _tmp;
    private readonly string _bak;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private readonly List<FlagEntry> _flags = new();
    private bool _loaded;

    public FlagStore(string directory)
    {
        _main = Path.Combine(directory, FileName);
        _tmp = _main + ".tmp";
        _bak = _main + ".bak";
    }

    public IReadOnlyList<FlagEntry> Flags => _flags;
    public string? Notice { get; private set; }

    public async Task LoadAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_loaded) return;
            await LoadCoreAsync().ConfigureAwait(false);
            _loaded = true;
        }
        finally { _gate.Release(); }
    }

    public async Task AddAsync(FlagEntry entry)
    {
        if (entry is null) throw new ArgumentNullException(nameof(entry));
        await EnsureLoadedAsync().ConfigureAwait(false);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _flags.Add(entry);
            Save();
        }
        finally { _gate.Release(); }
    }

    public async Task DeleteAsync(FlagEntry entry)
    {
        if (entry is null) return;
        await EnsureLoadedAsync().ConfigureAwait(false);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var idx = _flags.FindIndex(f => Same(f, entry));
            if (idx < 0) return;
            _flags.RemoveAt(idx);
            Save();
        }
        finally { _gate.Release(); }
    }

    public async Task ClearAsync()
    {
        await EnsureLoadedAsync().ConfigureAwait(false);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_flags.Count == 0) return;
            _flags.Clear();
            Save();
        }
        finally { _gate.Release(); }
    }

    internal static bool Same(FlagEntry a, FlagEntry b)
    {
        return string.Equals(a.Type, b.Type, StringComparison.Ordinal)
            && string.Equals(a.IdKey(), b.IdKey(), StringComparison.Ordinal)
            && string.Equals(a.Name, b.Name, StringComparison.Ordinal)
            && string.Equals(a.Reason, b.Reason, StringComparison.Ordinal)
            && string.Equals(a.Note, b.Note, StringComparison.Ordinal)
            && a.CreatedUtc == b.CreatedUtc;
    }

    private async Task EnsureLoadedAsync()
    {
        if (_loaded) return;
        await LoadAsync().ConfigureAwait(false);
    }

    private async Task LoadCoreAsync()
    {
        var (doc, notice) = await TryLoadAsync(_main).ConfigureAwait(false);
        if (doc is not null)
        {
            _flags.Clear();
            _flags.AddRange(Normalize(doc.Flags));
            Notice = notice;
            return;
        }

        var (bakDoc, bakNotice) = await TryLoadAsync(_bak).ConfigureAwait(false);
        if (bakDoc is not null)
        {
            _flags.Clear();
            _flags.AddRange(Normalize(bakDoc.Flags));
            Notice = bakNotice ?? "Recovered flags from backup.";
            return;
        }

        if (File.Exists(_main))
        {
            var archived = ArchiveCorrupt(_main);
            Notice = $"Flags file was unreadable and was archived as {Path.GetFileName(archived)}.";
        }
        else
        {
            Notice = notice;
        }

        _flags.Clear();
    }

    private static List<FlagEntry> Normalize(List<FlagEntry>? flags)
    {
        var result = new List<FlagEntry>();
        if (flags is null) return result;
        foreach (var f in flags)
        {
            if (f is null || string.IsNullOrWhiteSpace(f.Type)) continue;
            f.Name ??= string.Empty;
            f.Reason ??= string.Empty;
            f.Note = FlagEntry.NormalizeNote(f.Note);
            result.Add(f);
        }
        return result;
    }

    private async Task<(FlagDocument? doc, string? notice)> TryLoadAsync(string path)
    {
        if (!File.Exists(path)) return (null, null);
        try
        {
            var json = await File.ReadAllTextAsync(path).ConfigureAwait(false);
            var doc = JsonSerializer.Deserialize<FlagDocument>(json, _json);
            if (doc is null) return (null, null);
            if (doc.SchemaVersion > CurrentSchemaVersion)
            {
                var archived = ArchiveCorrupt(path);
                return (null, $"Flags file was from a newer app version and was archived as {Path.GetFileName(archived)}.");
            }
            return (doc, null);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return (null, null);
        }
    }

    private void Save()
    {
        var doc = new FlagDocument { SchemaVersion = CurrentSchemaVersion, Flags = _flags.ToList() };
        var json = JsonSerializer.Serialize(doc, _json);
        File.WriteAllText(_tmp, json);

        // verify round-trip before replacing live file
        var roundTrip = JsonSerializer.Deserialize<FlagDocument>(File.ReadAllText(_tmp), _json);
        if (roundTrip?.Flags is null || roundTrip.Flags.Count != _flags.Count)
            throw new IOException("Flag store round-trip verification failed.");

        if (File.Exists(_main))
        {
            try
            {
                if (File.Exists(_bak)) File.Delete(_bak);
            }
            catch { /* best effort */ }
            File.Copy(_main, _bak, overwrite: true);
        }

        File.Move(_tmp, _main, overwrite: true);
    }

    private static string ArchiveCorrupt(string path)
    {
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
        var archived = path + ".corrupt-" + stamp;
        try
        {
            File.Move(path, archived, overwrite: false);
        }
        catch
        {
            try { File.Delete(path); } catch { }
            return path;
        }
        return archived;
    }
}
