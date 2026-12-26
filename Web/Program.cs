using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using ConsoleDemo;

[SupportedOSPlatform("browser")]
public static partial class Bridge
{
    private static readonly Session Game = new();
    public static void Main() { }

    [JSExport]
    public static string Act(string action, int a, int b) => Game.Act(action, a, b);

    [JSExport]
    public static string Solution() => Game.Solution();

    [JSExport]
    public static double Fit(int from, int to) => Game.Fit(from, to);
}
