#:project ../Logic/Circuit.csproj
#:property PublishAot=false

using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Circuit;

if (!OperatingSystem.IsWindows() || !File.Exists("export_presets.cfg"))
    throw new InvalidOperationException(@"Run tools\Package.cmd on Windows from this checkout.");

var root = Directory.GetCurrentDirectory();
var godot = Environment.GetEnvironmentVariable("GODOT4") ??
    @"C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe";
var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES") ??
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
if (!File.Exists(godot)) throw new FileNotFoundException("Set GODOT4 to the Godot 4.8 .NET executable.", godot);

// An existing isolated template cache takes precedence over the usual editor home.
var home = Path.Combine(root, ".godot", "releasehome");
const string template = @"Godot\export_templates\4.8.stable.mono\windows_release_x86_64.exe";
if (File.Exists(Path.Combine(home, template)))
{
    Environment.SetEnvironmentVariable("APPDATA", home);
    Environment.SetEnvironmentVariable("LOCALAPPDATA", home);
}
else if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), template)))
    throw new FileNotFoundException("Install the Godot 4.8 .NET Windows release template.", template);

Console.WriteLine($"Chain Reaction v{ReleaseInfo.Version}   {godot}");
if (args is ["--check"]) return;
if (args.Length != 0) throw new ArgumentException("Use --check to inspect prerequisites or omit arguments to package.");

var cache = Directory.CreateDirectory(Path.Combine(root, ".godot"));
var stage = cache.CreateSubdirectory("pack-" + Guid.NewGuid().ToString("N"));
var game = stage.CreateSubdirectory("ChainReaction").FullName;
var data = Path.Combine(game, "data_ChainReaction_windows_x86_64");
var dist = Directory.CreateDirectory(Path.Combine(root, "dist")).FullName;
var name = $"ChainReaction-{ReleaseInfo.Version}-win-x64.zip";
var archive = Path.Combine(stage.FullName, name);
Console.WriteLine($"Staging at {stage.FullName}");

void RunHidden(string exe, string working, string task, params string[] options)
{
    string log = Path.Combine(stage.FullName, task + ".log");
    var info = new ProcessStartInfo(exe)
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        WindowStyle = ProcessWindowStyle.Hidden,
        WorkingDirectory = working,
        ArgumentList = { "--headless", "--audio-driver", "Dummy", "--log-file", log }
    };
    foreach (var option in options) info.ArgumentList.Add(option);
    Console.WriteLine(task);
    using var process = Process.Start(info) ?? throw new IOException("Could not start " + exe);
    if (!process.WaitForExit(300_000))
    {
        process.Kill(entireProcessTree: true);
        throw new TimeoutException($"Timeout. See {log}");
    }
    if (process.ExitCode != 0) throw new IOException($"{task} failed. See {log}");
}

RunHidden(godot, root, "export", "--path", ".", "--export-release", "Windows Desktop", Path.Combine(game, "ChainReaction.exe"));
RunHidden(godot, root, "notices", "--path", ".", "--script", "tools/Credits.gd", "--", game);

using var config = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(data, "ChainReaction.runtimeconfig.json")));
var runtime = config.RootElement.GetProperty("runtimeOptions").GetProperty("includedFrameworks").EnumerateArray()
    .Single(item => item.GetProperty("name").GetString() == "Microsoft.NETCore.App").GetProperty("version").GetString()!;
var source = Path.Combine(packages, "microsoft.netcore.app.runtime.win-x64", runtime);
File.Copy(Path.Combine(source, "LICENSE.TXT"), Path.Combine(game, "DotNet-License.txt"));
File.Copy(Path.Combine(source, "THIRD-PARTY-NOTICES.TXT"), Path.Combine(game, "DotNet-ThirdParty.txt"));
File.WriteAllText(Path.Combine(game, "StartHere.txt"),
    File.ReadAllText("tools/StartHere.txt").Replace("@VERSION@", ReleaseInfo.Version));

foreach (var file in new[] { "ChainReaction.exe", "ChainReaction.pck", "Godot-Notices.txt", @"data_ChainReaction_windows_x86_64\coreclr.dll" })
    if (new FileInfo(Path.Combine(game, file)) is not { Exists: true, Length: > 0 })
        throw new IOException($"Missing or empty {file}");

ZipFile.CreateFromDirectory(game, archive, CompressionLevel.Optimal, true);
var test = stage.CreateSubdirectory("unpacked").FullName;
ZipFile.ExtractToDirectory(archive, test);
var folder = Path.Combine(test, "ChainReaction");
// Exercise the distributed executable. No source project, editor, audio or player save.
RunHidden(Path.Combine(folder, "ChainReaction.exe"), folder, "audit", "--", "--audit");
var audit = Path.Combine(stage.FullName, "audit.log");
var report = File.ReadAllText(audit);
if (!report.Contains($"Recovery passed. Chain Reaction v{ReleaseInfo.Version}.") ||
    !report.Contains("guided practice, route, export and clear verified.") ||
    !report.Contains("Audit passed.") || report.Contains("ERROR:"))
    throw new InvalidDataException("The exported build failed verification. See " + audit);

using var input = File.OpenRead(archive);
string digest = Convert.ToHexString(SHA256.HashData(input));
input.Close();
var output = Path.Combine(dist, name);
File.Move(archive, output, overwrite: true);
File.WriteAllText(output + ".sha256", $"{digest}  {name}\n");
File.Copy(audit, output + ".audit.log", overwrite: true);
Console.WriteLine($"Verified {output}\nSHA256 {digest}");
if (stage.Parent?.FullName == cache.FullName && stage.LinkTarget == null) stage.Delete(recursive: true);
