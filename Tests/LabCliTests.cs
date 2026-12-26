using System.Diagnostics;
using System.Text.Json;

namespace Circuit.Tests;

public class LabCliTests
{
    // Exercise the real entry point without sharing console state across tests.
    private static async Task<(int Code, string Output, string Error)> Run(params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add("Lab.dll");
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output, await error);
    }

    [Fact]
    public async Task FullLauncherArgumentListMatchesDirectRedlineStudy()
    {
        string[] args = ["study", "1", "37000001", "expert", "evolved", "contextual", "reinforced",
            "--model", "Models/reinforced.json", "--redline"];
        var direct = await Run(args);
        var launcher = await Run(["lab", .. args]);
        Assert.Equal(0, direct.Code);
        Assert.Equal(0, launcher.Code);
        Assert.Contains("Study Redline seeds 37000001+1", launcher.Output);
        foreach (var profile in args[3..7]) Assert.Contains($"{profile} 37000001+1 clear=", launcher.Output);
        Assert.Equal(direct.Output.Split("Elapsed ")[0], launcher.Output.Split("Elapsed ")[0]);
    }

    [Theory]
    [InlineData("evaluate", "redline", "expert=", "evolved=")]
    [InlineData("evaluate-context", "contextual", "evolved=", "contextual=")]
    [InlineData("evaluate-rl", "reinforced", "contextual=", "reinforced=")]
    public async Task EvaluationsCompareAgainstTheExpectedParent(string command, string file, string baseline, string candidate)
    {
        var run = await Run(command, $"Models/{file}.json", "1", "66000001");
        Assert.Equal(0, run.Code);
        Assert.Contains("Paired Redline seeds 66000001+1", run.Output);
        Assert.Contains($"all n=1 {baseline}", run.Output);
        Assert.Contains(candidate, run.Output);
    }

    [Fact]
    public async Task InvalidExperimentsFailBeforePlaying()
    {
        string[][] cases = [
            ["trace", "1", "contextual"],
            ["study", "1", "7", "reinforced", "--model", "Models/redline.json"],
            ["pressure", "2", "4294967295", "expert"],
            ["evaluate-rl", "Models/reinforced.json", "2", "21000000"],
            ["evaluate-r1", "Models/reinforced.json"]
        ];
        foreach (var args in cases)
        {
            var run = await Run(args);
            Assert.Equal(2, run.Code);
            Assert.NotEmpty(run.Error);
            Assert.DoesNotContain("Elapsed ", run.Output);
        }
    }

    [Fact]
    public void PublishedModelsHaveIdenticalEmbeddedParentsAndPortableSerialization()
    {
        string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Models", name + ".json"));
        var routes = ReinforcedModel.Load(Path.Combine(AppContext.BaseDirectory, "Models", "reinforced.json"));
        Assert.Equal(Read("reinforced"), JsonSerializer.Serialize(routes, TrainingCheckpoint.Json));
        Assert.Equal(Read("contextual"), JsonSerializer.Serialize(routes.Parent, TrainingCheckpoint.Json));
        Assert.Equal(Read("redline"), JsonSerializer.Serialize(routes.Parent.Parent, TrainingCheckpoint.Json));
    }
}
