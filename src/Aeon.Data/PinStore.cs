using System.Text.Json;

namespace Aeon.Data;

/// <summary>
/// Local pin state. One small JSON file, app-private. Atomic save like WorkoutStore:
/// tmp -> verify round-trip -> backup -> rename. Corrupt/missing file never crashes and
/// is never silently overwritten; corrupt main is archived and backup is tried.
/// </summary>
public sealed class PinStore
{
    public const int CurrentSchemaVersion = 1;
    private const string FileName = "pins.json";

    private readonly string _main;
    private readonly string _tmp;
    private readonly string _bak;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private readonly List<PinEntry> _pins = new();
    private bool _loaded;

    public PinStore(string directory)
    {
        _main = Path.Combine(directory, FileName);
        _tmp = _main + ".tmp";
        _bak = _main + ".bak";
    }

    public IReadOnlyList<PinEntry> Pins => _pins;
    public string? Notice { get; private set; }
    internal string MainPath => _main;

    public event EventHandler? Changed;

    public async Task<IReadOnlyList<PinEntry>> SnapshotAsync()
    {
        await _gate.WaitAsync();
        try { return _pins.Select(Clone).ToList(); }
        finally { _gate.Release(); }
    }

    private static PinEntry Clone(PinEntry p) => new() { Type = p.Type ?? "", Id = p.Id.Clone(), Name = p.Name ?? "" };

    private void RaiseChanged()
    {
        try { Changed?.Invoke(this, EventArgs.Empty); } catch { /* listeners must not break store */ }
    }

    public async Task LoadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_loaded) return;
            _loaded = true;
            _pins.Clear();
            Notice = null;

            var doc = await TryReadAsync(_main);

            if (doc is { SchemaVersion: > CurrentSchemaVersion })
            {
                var arch = await ArchiveAsync(_main, $"v{doc.SchemaVersion}");
                Notice = $"pins file from a newer app version - kept as {Path.GetFileName(arch)}";
                doc = null;
            }
            else if (doc is null && File.Exists(_main))
            {
                var arch = await ArchiveAsync(_main, "corrupt");
                Notice = $"unreadable pins.json - kept as {Path.GetFileName(arch)}";
            }

            if (doc is null && File.Exists(_bak))
            {
                var bak = await TryReadAsync(_bak);
                if (bak is { SchemaVersion: <= CurrentSchemaVersion })
                {
                    doc = bak;
                    Notice = Notice is null ? "pins restored from backup" : Notice + " - restored from backup";
                }
                else
                {
                    Notice = Notice is null ? "pins backup unreadable - starting empty" : Notice + " - backup unreadable";
                }
            }

            if (doc?.Pins is not null)
            {
                foreach (var p in doc.Pins)
                {
                    if (p is null || string.IsNullOrWhiteSpace(p.Type)) continue;
                    _pins.Add(p);
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> ToggleComplexAsync(int id, string name, IReadOnlyDictionary<string, int>? redirects = null)
        => await ToggleAsync(pins => PinRules.ToggleComplex(pins, id, name, redirects), () => PinRules.IsComplexPinned(_pins, id, redirects));

    public async Task<bool> ToggleConditioningAsync(int id, string name)
        => await ToggleAsync(pins => PinRules.ToggleConditioning(pins, id, name), () => PinRules.IsConditioningPinned(_pins, id));

    public async Task<bool> ToggleDayWorkoutAsync(int id, string name)
        => await ToggleAsync(pins => PinRules.ToggleDayWorkout(pins, id, name), () => PinRules.IsDayWorkoutPinned(_pins, id));

    public async Task<bool> ToggleProgramAsync(Program program, IReadOnlyList<Program>? allPrograms = null)
        => await ToggleAsync(pins => PinRules.ToggleProgram(pins, program, allPrograms), () => PinRules.IsProgramPinned(_pins, program, allPrograms));

    public async Task<bool> ToggleWorkoutAsync(string id, string name)
        => await ToggleAsync(pins => PinRules.ToggleWorkout(pins, id, name), () => PinRules.IsWorkoutPinned(_pins, id));

    public async Task<bool> ToggleCareCardAsync(string cardId, string name)
        => await ToggleAsync(pins => PinRules.ToggleCareCard(pins, cardId, name), () => PinRules.IsCareCardPinned(_pins, cardId));

    private async Task<bool> ToggleAsync(Func<List<PinEntry>, List<PinEntry>> mutate, Func<bool> isPinned)
    {
        await _gate.WaitAsync();
        try
        {
            var before = _pins.ToList();
            var after = mutate(before);
            _pins.Clear();
            _pins.AddRange(after);
            try
            {
                await PersistAsync();
            }
            catch
            {
                _pins.Clear();
                _pins.AddRange(before);
                throw;
            }
            RaiseChanged();
            return isPinned();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ReplaceAllAsync(IEnumerable<PinEntry> pins)
    {
        await _gate.WaitAsync();
        try
        {
            var before = _pins.ToList();
            _pins.Clear();
            foreach (var p in pins ?? Array.Empty<PinEntry>())
            {
                if (p is null || string.IsNullOrWhiteSpace(p.Type)) continue;
                _pins.Add(p);
            }
            try
            {
                await PersistAsync();
            }
            catch
            {
                _pins.Clear();
                _pins.AddRange(before);
                throw;
            }
            _loaded = true;
            RaiseChanged();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task PersistAsync()
    {
        var json = JsonSerializer.Serialize(new PinDocument { SchemaVersion = CurrentSchemaVersion, Pins = _pins }, _json);
        await File.WriteAllTextAsync(_tmp, json);

        var check = JsonSerializer.Deserialize<PinDocument>(await File.ReadAllTextAsync(_tmp));
        if (check?.Pins is null
            || check.SchemaVersion != CurrentSchemaVersion
            || check.Pins.Count != _pins.Count)
        {
            try { File.Delete(_tmp); } catch (IOException) { }
            throw new IOException("pins.json failed verification after write - existing file untouched");
        }

        if (File.Exists(_main))
        {
            File.Copy(_main, _bak, overwrite: true);
        }
        File.Move(_tmp, _main, overwrite: true);
    }

    private async Task<PinDocument?> TryReadAsync(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var doc = JsonSerializer.Deserialize<PinDocument>(await File.ReadAllTextAsync(path));
            return doc?.Pins is null ? null : doc;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    private Task<string> ArchiveAsync(string path, string tag)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var target = $"{path}.{tag}-{stamp}";
        var suffix = 0;
        while (File.Exists(target))
        {
            target = $"{path}.{tag}-{stamp}-{++suffix}";
        }
        File.Move(path, target);
        return Task.FromResult(target);
    }
}
