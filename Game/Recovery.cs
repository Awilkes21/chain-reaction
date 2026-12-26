using System.Text.Json;
using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    RecoveryLog? journal;
    SaveSource saveSource;
    string saveStatus = "No writes yet";

    void RestoreShift()
    {
        if (audit) return;
        if (!capture)
        {
            journal = new RecoveryLog();
            journal.Attach(Path.GetDirectoryName(file)!);
        }
        var saved = Recovery.Load(file);
        saveSource = saved.Source;
        if (saved.Run != null)
        {
            live = saved.Run;
            bool restored = reel.Restore(saved.Document!, live);
            last = reel.Clips.LastOrDefault()?.Result;
            if (saved.Source == SaveSource.Backup)
                Notify(restored ? "Recovered your previous autosave." : "Backup recovered. Earlier replays were incompatible.");
            else if (!restored) Notify("Saved run loaded. Earlier replays were incompatible.");
        }
        else if (saved.Source == SaveSource.Damaged)
            Notify("No readable save. A new run will keep the damaged file separately.");
        else if (saved.Source == SaveSource.Unavailable)
            Notify("Could not access the save. Check the user data folder.");
    }

    void PersistShift()
    {
        try
        {
            Recovery.Store(reel.Encode(live), file);
            saveStatus = "Saved";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            journal?.SaveFailed(ex);
            saveStatus = "Failed";
            Notify("Save failed. Check the user data folder.");
        }
    }

    void DetachDiagnostics()
    {
        journal?.Detach();
        journal?.Dispose();
        journal = null;
    }

    bool ExportDiagnostics()
    {
        if (audit || capture || journal == null) return false;
        try
        {
            WriteDiagnostics(Path.GetDirectoryName(file)!, journal);
            Notify("Saved exports/diagnostics.txt in the user data folder.");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Notify("Could not export diagnostics. Check the user data folder.");
            return false;
        }
    }

    void WriteDiagnostics(string directory, RecoveryLog log)
    {
        var folder = Directory.CreateDirectory(Path.Combine(directory, "exports"));
        string report = $"""
            Chain Reaction v{ReleaseInfo.Version}
            Platform: {OS.GetName()} / {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}
            Runtime: .NET {System.Environment.Version}
            Display: {DisplayServer.GetName()} / {DisplayServer.WindowGetMode()} / {DisplayServer.WindowGetSize()}
            Audio: {AudioServer.GetDriverName()}
            Startup save: {saveSource}
            Last autosave: {saveStatus}
            {log.Summary()}
            """;
        Saves.WriteEncoded(report, Path.Combine(folder.FullName, "diagnostics.txt"));
    }

    // Runs in both the editor and the unpacked Windows build under --audit.
    // Exercise the actual Godot logger and its shutdown path outside user://.
    void CheckRecovery()
    {
        if (!audit) throw new InvalidOperationException();
        var directory = Directory.CreateTempSubdirectory("ChainReaction-audit-");
        try
        {
            string path = Path.Combine(directory.FullName, "test.json");
            Recovery.Store(Saves.Encode(new Run(27)), path);
            Recovery.Store(Saves.Encode(new Run(28)), path);
            File.WriteAllText(path, "{truncated");
            if (Recovery.Load(path) is not { Source: SaveSource.Backup, Run.S.Seed: 27 })
                throw new Exception("Backup recovery");
            using var check = new RecoveryLog();
            check.Attach(directory.FullName);
            try { check.SaveFailed(new IOException("private-note")); }
            finally { check.Detach(); }
            using var next = new RecoveryLog();
            next.Attach(directory.FullName);
            try
            {
                WriteDiagnostics(directory.FullName, next);
                string text = File.ReadAllText(Path.Combine(directory.FullName, "exports", "diagnostics.txt"));
                if (!text.Contains("IOException") || text.Contains("private-note") || !text.Contains("clean exit: False"))
                    throw new Exception("Diagnostic persistence or redaction");
            }
            finally { next.Detach(); }
            GD.Print($"Recovery passed. Chain Reaction v{ReleaseInfo.Version}.");
        }
        finally { directory.Delete(recursive: true); }
    }
}
