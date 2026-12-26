using Works;

namespace Circuit.Tests;

public class PreferencesTests
{
    [Fact]
    public void DefaultsArePrivateAndDamagedFilesDoNotEnableLogging()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            Assert.False(Preferences.Load(path, out bool recovered).Logging);
            Assert.False(recovered);
            foreach (string json in new[] { "null", "{\"Logging\":true,", "{\"Logging\":1}", new string('x', 4100) })
            {
                File.WriteAllText(path, json);
                Assert.False(Preferences.Load(path, out recovered).Logging);
                Assert.True(recovered);
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SettingsRoundTripAndUnsafeRangesAreClamped()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            var initial = new Preferences { Speed = 5, Fullscreen = true, Master = -1, Logging = true, Zoom = 800 };
            Assert.True(initial.Store(path));
            Assert.False(File.Exists(path + ".tmp"));
            Assert.Equal(initial with { Speed = 3, Master = 0, Zoom = 150 }, Preferences.Load(path, out _));
            Assert.True(new Preferences().Store(path));
            Assert.False(Preferences.Load(path, out _).Logging);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReducedMotionAndMuteOverrideWithoutLosingStoredLevels()
    {
        var p = new Preferences { Master = 50, Effects = 40, Reduced = true, Shake = 80 };
        Assert.Equal(.5f, p.Gain(true));
        Assert.Equal(.2f, p.Gain(false));
        Assert.Equal(0, p.Impact);
        Assert.Equal(.8f, (p with { Reduced = false }).Impact);
        Assert.Equal(0, (p with { Muted = true }).Gain(true));
    }
}
