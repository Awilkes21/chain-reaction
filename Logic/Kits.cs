using System.Numerics;

namespace Circuit;

[Flags]
public enum Mod
{
    None = 0, Sideband = 1, Compressor = 2, Recall = 4, Short = 8,
    Reflow = 16, Inverter = 32, Resonance = 64, Overclock = 128
}

public sealed record Kit(string Name, Part Part, string Detail, string Hint);

public static class Kits
{
    public const int Price = 5;
    public const int SecondBatch = 3; // after clearing round four
    public static readonly IReadOnlyDictionary<Mod, Kit> All = new Dictionary<Mod, Kit>
    {
        [Mod.Sideband] = new("Sideband", Part.Relay,
            "The first copy to hit a Relay each shot sends its tripled value down both tracks.",
            "Put Relay on the branch from a Fork or feed it a Twin."),
        [Mod.Compressor] = new("Compressor", Part.Bus,
            "Once per shot, a Bus that merges signals spends 2 extra energy to double the sum if it can.",
            "Leave the socket opposite Bus empty to pull both lanes into one focused output."),
        [Mod.Recall] = new("Recall", Part.Delay,
            "Once per shot, a Delay or Vault releasing memory on B also sends the stored value down A.",
            "Charge a store late in your chain, then move it to the start of B."),
        [Mod.Short] = new("Dead short", Part.Coil,
            "Once per shot, a non-Fuse part that spends your last energy on its activation hits again for free.",
            "End on Coil to build up hits, or drain the last 2E with Gain."),
        [Mod.Reflow] = new("Reflow", Part.Fuse,
            "On single-cell shots, the first Fuse to burn returns to its socket after the shot.",
            "Feed one non-Live cell to reuse the ×6 burn. Link for a bigger hit at the cost of the Fuse."),
        [Mod.Inverter] = new("Inverter", Part.Rectifier,
            "Each shot, the first working part wired across tracks flips the sign of its result.",
            "Send a positive signal across into Rectifier for a triple, or score negatives with Polarity."),
        [Mod.Resonance] = new("Resonance", Part.Gate,
            "Link equal magnitudes for free. On that shot the first working Even gate sends its result down both tracks.",
            "Look for matching numbers, even with opposite signs. Try a Relay on the copy."),
        [Mod.Overclock] = new("Overclock", Part.Dice,
            "Crossed Jitters cost 3 extra energy and always roll ×4. Straight Jitters roll normally.",
            "Check the roll first. Cross a weak roll when you have energy to spare.")
    };

    static readonly Mod Known = All.Keys.Aggregate(Mod.None, (mask, mod) => mask | mod);
    public static bool Valid(Mod mods) => (mods & ~Known) == 0 && BitOperations.PopCount((uint)mods) <= 2;

    // An independent shuffle preserves the existing stock, route and draft streams.
    // Both batches are fixed at the start and cannot overlap or be rerolled.
    internal static Mod[] Deal(uint seed)
    {
        var deck = All.Keys.Order().ToArray();
        new Dice(seed ^ 0x930b52afu).Shuffle(deck);
        return deck;
    }

    public static int Cost(Part part, bool retrofit, bool crossed, Mod mods) =>
        Catalog.Cost(part, retrofit) + (part == Part.Dice && crossed && (mods & Mod.Overclock) != 0 ? 3 : 0);

    public static bool Resonant(Feed feed, Mod mods) =>
        (mods & Mod.Resonance) != 0 && feed.Partner is Cell other && feed.Lead.LinksWith(other) &&
        Math.Abs((long)feed.Lead.Value) == Math.Abs((long)other.Value);

    public static int LinkCost(Feed feed, Mod mods) => Resonant(feed, mods) ? 0 : feed.LinkCost;
}

public sealed partial class Run
{
    // Only compute the extra deal for players or experiments using kits.
    private Mod[]? kits;
    private Mod[] KitDeck => kits ??= Kits.Deal(S.Seed);
    public IReadOnlyList<Mod> KitOffers
    {
        get
        {
            if (!Shopping) return [];
            int start = S.Index < Kits.SecondBatch ? 0 : 3;
            var batch = KitDeck[start..(start + 3)];
            return batch.Any(mod => (S.Mods & mod) != 0) ? [] : batch;
        }
    }

    private bool ValidKits()
    {
        if (S.Mods == Mod.None) return true;
        if (!Kits.Valid(S.Mods)) return false;
        int cleared = S.Index + (Shopping || S.Phase == Phase.Won ? 1 : 0);
        if (cleared == 0) return false;
        var first = KitDeck[0] | KitDeck[1] | KitDeck[2];
        var second = cleared > Kits.SecondBatch ? KitDeck[3] | KitDeck[4] | KitDeck[5] : Mod.None;
        return (S.Mods & ~(first | second)) == 0 &&
            BitOperations.PopCount((uint)(S.Mods & first)) <= 1 &&
            BitOperations.PopCount((uint)(S.Mods & second)) <= 1;
    }

    public bool Install(Mod mod)
    {
        if (!KitOffers.Contains(mod)) return Fail("Kit unavailable.");
        if (S.Cash < Kits.Price) return Fail("Insufficient cash.");
        if (!AddPart(Kits.All[mod].Part)) return false;
        S.Cash -= Kits.Price;
        S.Mods |= mod;
        return true;
    }

    private bool AddPart(Part part)
    {
        int empty = Array.IndexOf(S.Rack.Bench, null);
        if (empty < 0) return Fail("Bench full. Sell a spare first.");
        S.Rack.Bench[empty] = new(part, JitterId: part == Part.Dice ? ++S.JittersIssued : 0);
        return true;
    }
}
