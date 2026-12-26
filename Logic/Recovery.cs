using System.Text;
using System.Text.Json;

namespace Circuit;

public enum SaveSource { Missing, Primary, Backup, Damaged, Unavailable }

// Preserve the exact document for the desktop replay extension. A valid run
// still loads if its optional replay data no longer matches the current rules.
public sealed record RecoveredSave(SaveSource Source, Run? Run = null, string? Document = null);

public static class Recovery
{
    // A complete reel has at most 27 snapshots, each limited to 64 KiB by ShotReel.
    // Allow additional space for the outer JSON and escaped strings.
    const int MaxBytes = 4 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);

    public static RecoveredSave Load(string path)
    {
        var current = Read(path);
        if (current.Run != null) return current;
        var backup = Read(path + ".bak");
        if (backup.Run != null) return backup with { Source = SaveSource.Backup };
        if (current.Source == SaveSource.Unavailable || backup.Source == SaveSource.Unavailable)
            return new(SaveSource.Unavailable);
        return current.Source == SaveSource.Damaged ? current : backup;
    }

    static RecoveredSave Read(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length > MaxBytes) return new(SaveSource.Damaged);
            using var reader = new StreamReader(file, Utf8, detectEncodingFromByteOrderMarks: false);
            var json = reader.ReadToEnd();
            if (json.StartsWith('\uFEFF')) json = json[1..];
            return new(SaveSource.Primary, Saves.Decode(json), json);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(SaveSource.Missing);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or ArgumentException
            or OverflowException or IndexOutOfRangeException or InvalidOperationException or KeyNotFoundException)
        {
            return new(SaveSource.Damaged);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(SaveSource.Unavailable);
        }
    }

    public static void Store(string json, string path)
    {
        if (Utf8.GetByteCount(json) > MaxBytes) throw new InvalidDataException("Save exceeds the size limit.");
        _ = Saves.Decode(json);
        // Never rotate a damaged primary onto the last working backup, or assume
        // that a file locked by another process can safely be overwritten.
        string? previous = Read(path).Source switch
        {
            SaveSource.Primary => path + ".bak",
            SaveSource.Damaged => path + ".rejected",
            SaveSource.Missing => null,
            _ => throw new IOException("Cannot verify the previous save.")
        };
        Saves.WriteEncoded(json, path, previous);
    }
}
