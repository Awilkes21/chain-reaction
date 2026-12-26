using System.Diagnostics;
using System.Text.Json;
using Circuit;
using Godot;

namespace Works;

// Godot dispatches most script errors through Logger rather than .NET's
// unhandled exception event. Either callback can run on a worker thread.
internal partial class RecoveryLog : Logger
{
    enum Kind { Engine, Script, Shader, Unhandled, Task, Save }
    sealed record Fault(string Version, Kind Kind, string Site, int Line);
    sealed record Journal(bool Running, Fault[] Faults);
    const int Capacity = 12;
    readonly Lock gate = new();
    readonly Queue<Fault> faults = new();
    string path = "";
    bool attached;
    bool interrupted;
    bool persisted;

    public void Attach(string directory)
    {
        path = Path.Combine(directory, "runtime-status.json");
        lock (gate)
        {
            try
            {
                if (new FileInfo(path) is { Exists: true, Length: <= 8192 }
                    && JsonSerializer.Deserialize<Journal>(File.ReadAllText(path)) is { Faults: { Length: <= Capacity } } prior)
                {
                    interrupted = prior.Running;
                    foreach (var f in prior.Faults)
                        if (f != null && Enum.IsDefined(f.Kind) && Allowed(f.Version) && Allowed(f.Site))
                            faults.Enqueue(f);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            attached = true;
            Flush();
        }
        OS.AddLogger(this);
        AppDomain.CurrentDomain.UnhandledException += Crash;
        TaskScheduler.UnobservedTaskException += TaskError;
    }

    public void Detach()
    {
        OS.RemoveLogger(this);
        AppDomain.CurrentDomain.UnhandledException -= Crash;
        TaskScheduler.UnobservedTaskException -= TaskError;
        lock (gate)
        {
            attached = false;
            Flush();
        }
    }

    void Flush()
    {
        // A failure here must never generate a recursive logger call.
        try
        {
            Saves.WriteEncoded(JsonSerializer.Serialize(new Journal(attached, faults.ToArray())), path);
            persisted = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { persisted = false; }
    }

    // No free-form engine messages, exception messages, source paths, seeds
    // or user data are copied into the journal or its human-readable export.
    static bool Allowed(string? value) => value is { Length: > 0 and <= 96 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    void Remember(Kind kind, string site, int line = 0)
    {
        lock (gate)
        {
            if (!attached) return;
            var fault = new Fault(ReleaseInfo.Version, kind, Allowed(site) ? site : "unknown", line);
            if (faults.LastOrDefault() == fault) return;
            if (faults.Count == Capacity) faults.Dequeue();
            faults.Enqueue(fault);
            Flush();
        }
    }

    void Crash(object sender, UnhandledExceptionEventArgs e) => Managed(Kind.Unhandled, e.ExceptionObject as Exception);
    void TaskError(object? sender, UnobservedTaskExceptionEventArgs e) => Managed(Kind.Task, e.Exception.GetBaseException());
    public void SaveFailed(Exception e) => Managed(Kind.Save, e);

    void Managed(Kind kind, Exception? error)
    {
        if (error == null) { Remember(kind, "unknown"); return; }
        var method = new StackTrace(error, false).GetFrames()
            .Select(frame => frame.GetMethod()).FirstOrDefault(m => m?.DeclaringType?.Namespace is "Works" or "Circuit");
        var site = error.GetType().Name;
        if (method != null) site += "." + method.DeclaringType!.Name + "." + method.Name;
        Remember(kind, site);
    }

    public override void _LogError(string function, string file, int line, string code, string rationale,
        bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
    {
        var category = (ErrorType)errorType;
        if (category == ErrorType.Warning) return;
        Remember(category switch
        {
            ErrorType.Script => Kind.Script,
            ErrorType.Shader => Kind.Shader,
            _ => Kind.Engine
        }, function, line);
    }

    public string Summary()
    {
        lock (gate)
        {
            var history = faults.Select(f => $"v{f.Version}  {f.Kind}  {f.Site}  line {f.Line}");
            return $"Previous session had no clean exit: {interrupted}\nJournal writable: {persisted}\n" +
                (faults.Count == 0 ? "No faults recorded." : "Recent faults (oldest first)\n" + string.Join('\n', history));
        }
    }
}
