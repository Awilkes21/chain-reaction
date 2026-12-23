namespace Circuit;

public enum Difficulty { Classic, Standard, Overtime, Redline }

public static class Schedules
{
    static readonly int[] Standard = [255, 400, 670, 1100, 1750, 3000];
    static readonly int[] Overtime = [290, 530, 960, 1700, 3000, 5500];
    static readonly int[] Redline = [360, 760, 1800, 4200, 10200, 23500];

    public static int Quota(Difficulty level, int index) => index < 3 || level == Difficulty.Classic ?
        Run.Rounds[index].Quota : (level switch
        {
            Difficulty.Standard => Standard,
            Difficulty.Overtime => Overtime,
            Difficulty.Redline => Redline,
            _ => throw new ArgumentOutOfRangeException(nameof(level))
        })[index - 3];

    public static int BasePay(Difficulty level, int index) => level switch
    {
        Difficulty.Standard when index >= 4 => 4,
        Difficulty.Overtime or Difficulty.Redline when index >= 3 => 4,
        _ => 5
    };
}
