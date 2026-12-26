using Godot;
using Circuit;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    const int Rows = 12;
    int TracePages => ((trace?.Events.Count ?? 1) + Rows - 1) / Rows;

    void SheetView()
    {
        targets.Clear();
        Box(0, 0, 1600, 900, Alpha(Black, .8f));
        Bevel(new(171, 77, 1258, 746), Case);
        Bevel(new(198, 166, 1204, 628), Ink, true);
        string title = sheet switch
        {
            Sheet.Press => "CELL PRESS",
            Sheet.Bosses => "BOSS FORECAST",
            Sheet.Guide => "OPERATOR GUIDE",
            Sheet.Kits => viewInstalled ? "INSTALLED MODS" : "MOD KITS",
            Sheet.Draft => "CELL DRAFT",
            Sheet.Book => "BLUEPRINTS  /  DECK",
            Sheet.Trace => trace == last ? "LAST SHOT" : "SHOT PREVIEW",
            _ => "SET UP A RUN"
        };
        Text(206, 101, title, 36, Milk, 550, bold);
        Button(1216, 99, 178, 46, "CLOSE   [ESC]", Cmd.Close);
        switch (sheet)
        {
            case Sheet.Restart:
                Mid(245, 197, 1110, "SELECT DIFFICULTY     [← / →]", 21, Pale, mono);
                foreach (var level in Enum.GetValues<Difficulty>())
                {
                    bool active = pendingLevel == level;
                    Button(275 + (int)level * 266, 245, 252, 66, level.ToString().ToUpperInvariant(), Cmd.Level,
                        id: (int)level, color: active ? Amber : null, size: 26);
                }
                Mid(254, 337, 1092, pendingLevel switch
                {
                    Difficulty.Classic => "Original quotas and bosses. Learn the circuit at your own pace.",
                    Difficulty.Standard => "Tougher late quotas. Check the grid for this seed’s bosses.",
                    Difficulty.Overtime => "Faster quota growth and a tighter budget. Build for the last three rounds.",
                    _ => "Extreme quotas after Brownout. Plan for storage and repeated amplification."
                }, 24, Milk);
                int cut = Schedules.BasePay(pendingLevel, 3) == 4 ? 4 : 5;
                string pay = pendingLevel == Difficulty.Classic ? "$5 base pay throughout" : $"$4 base pay from round {cut}";
                Mid(250, 380, 1100, $"FINAL QUOTA   {Num(Schedules.Quota(pendingLevel, 8))}     /     {pay}", 21, Sky, mono);
                Mid(234, 454, 1132, $"Current seed   {S.Seed:00000000}     /     Starting a run replaces the saved shift.", 20, Pale);
                Button(461, 495, 302, 68, "RETRY SEED", Cmd.Retry, "Use the current seed with the selected difficulty.");
                Button(813, 495, 302, 68, "NEW RUN", Cmd.New, color: Orange, size: 31);
                Mid(258, 608, 1084, "To play a specific seed, type up to eight digits.", 21, Pale);
                Bevel(new(461, 656, 302, 64), Black, true);
                Mid(472, 668, 280, seedEntry.PadRight(8, '_'), 30, Amber, mono);
                Button(813, 656, 302, 64, "PLAY SEED", Cmd.Seeded, enabled: seedEntry.Length > 0);
                break;
            case Sheet.Press: PressSheet(); break;
            case Sheet.Bosses: BossForecast(); break;
            case Sheet.Guide: Guide(); break;
            case Sheet.Kits: KitSheet(); break;
            case Sheet.Draft: DraftSheet(); break;
            case Sheet.Book: Book(); break;
            case Sheet.Trace: ShowTrace(); break;
        }
    }

    void Guide()
    {
        string[] titles = ["01    BEAT THE QUOTA","02    FEED THE BAY","03    BUILD A PATH",
            "04    PATCH BOTH TRACKS","05    WATCH ENERGY","06    ROUTE THE GRID"];
        string[] notes =
        [
            "Reach the displayed output in up to three shots. Clear nine rounds to win. Each unused shot pays $1 extra. Orders pay $2 on clear. In rounds 7–8, meet the order on shot one to avoid half credit above half the quota.",
            "Right-click to link equal numbers (±) or the same special trait. Add magnitudes, keep the first sign and both effects. Mixed traits normally cost 3E. Space fires. Next shows the draw. R redraws once per round.",
            "Drag or click a part, then hover to preview. With Plain 8, put Dynamo after Gain for 44 with Focus or Fork for 24 + 12. Both earn the order. Right-click to bench. Esc cancels. Z undoes edits.",
            "Signals move right through gaps. Click A or B to choose the input. Click a part’s OUT jack to cross tracks. Fork keeps the original and sends half across. Try Relay on that branch. Leave the socket opposite Bus empty to merge both tracks.",
            "Energy refills each shot. Each column runs A before B. A dry part passes through unchanged. Memories last one round. One output gets +50% Focus, or +100% at 5E left. P previews steps. L shows the last shot.",
            "F previews bosses. G opens the grid. Hardwire [H] swaps a core rule and locks the next job. K opens mod kits. C in each shop lets you trim for free, etch, fuse, split or take a rare cell. Changes last the run."
        ];
        Text(680, 110, "V  REPLAY     H  BEST SHOT     M  SOUND", 19, Sky, 504, mono);
        for (int i = 0; i < 6; i++)
        {
            float x = 232 + (i % 2) * 582, y = 202 + (i / 2) * 194;
            Text(x, y, titles[i], 22, Amber, 523, mono);
            Wrap(x, y + 41, 528, notes[i], 20, Milk);
        }
    }

    void Book()
    {
        if (S.Plans.Count == 0) Text(236, 213, "No blueprints yet. Buy one after clearing a round.", 22, Pale);
        for (int i = 0; i < S.Plans.Count; i++)
        {
            var p = Catalog.Prints[S.Plans[i]];
            float x = 230 + i % 2 * 581, y = 192 + i / 2 * 71;
            Text(x, y, p.Name.ToUpperInvariant(), 18, Sky, 511, mono);
            Wrap(x, y + 22, 531, p.Detail, 16, Milk);
        }
        var cells = showPile ? S.Pile.OrderBy(c => c.Value).ThenBy(c => c.Trait).ToList() : S.Cells;
        string caption = showPile ? "DRAW PILE   /   SORTED" : "FULL DECK";
        Text(232, 624, $"{caption}   /   {cells.Count} CELLS", 18, Amber, 491, mono);
        if (game.Playing) Button(1072, 615, 282, 34, showPile ? "SHOW FULL DECK" : "SHOW DRAW PILE", Cmd.Pile, size: 16);
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            float x = 232 + i % 12 * 95, y = 661 + i / 12 * 56;
            CellTile(new(x, y, 84, 47), cell, Cmd.Info, i);
        }
    }

    void ShowTrace()
    {
        var r = trace!;
        if (trace == last)
        {
            Button(439, 99, 160, 46, "REPLAY  [V]", Cmd.Replay, color: Sky);
            Button(1012, 99, 180, 46, "BEST SHOT  [H]", Cmd.Highlight, color: Amber, enabled: best != null);
        }
        Text(624, 107, $"+{Num(r.Score)}   /   {r.Hits} HITS   /   ${r.Cash} EARNED", 22, Lime, 366, mono);
        string[] headers = ["STEP", "PORT", "EVENT", "SOURCE", "BEFORE", "AFTER", "ENERGY", "POINTS"];
        int[] pos = [230, 317, 416, 588, 842, 978, 1116, 1240, 1383];
        for (int j = 0; j < headers.Length; j++) Text(pos[j], 193, headers[j], 17, Pale, 100, mono);
        int i = 0;
        foreach (var e in r.Events.Skip(page * Rows).Take(Rows))
        {
            float y = 231 + i * 39;
            if (i % 2 == 0) Box(219, y - 6, 1160, 36, Case.Darkened(.38f));
            string source = IsRule(e) ? TriggerName(e) : e.Kind == ActionKind.Keep && e.Plan is Plan keep ? Catalog.Prints[keep].Name : e.Cell is Cell cell ? CellName(cell) : e.Plan is Plan plan ? Catalog.Prints[plan].Name :
                e.Kind == ActionKind.Boss ? e.Boss.Title() :
                e.Part is Part p ? Catalog.Parts[p].Name : e.Kind == ActionKind.Travel ? SlotName(e.From) : "";
            string[] cells = [(1+page*Rows+i).ToString("00"),SlotName(e.Slot),e.Kind.ToString().ToUpperInvariant(),
                source,e.Before.ToString(),e.After.ToString(),e.Energy.ToString(),e.Points.ToString()];
            var color = e.Kind switch
            {
                ActionKind.Travel => Pale,
                ActionKind.Core => Violet,
                ActionKind.Boss or ActionKind.Inspection or ActionKind.Mod or ActionKind.Etch or ActionKind.Fusion => Amber,
                ActionKind.Copy or ActionKind.Blueprint or ActionKind.Keep => Sky,
                ActionKind.Output or ActionKind.Focus or ActionKind.Bonus => Lime,
                ActionKind.Bypass or ActionKind.Limit or ActionKind.Burn => Red,
                _ => Milk
            };
            for (int j = 0; j < cells.Length; j++) Text(pos[j], y, cells[j], 18, color, pos[j + 1] - pos[j] - 11, mono);
            i++;
        }
        Text(233, 730, $"PAGE  {page + 1} / {TracePages}    •    Scroll or use arrow keys", 19, Pale, 600, mono);
        Button(1014, 715, 161, 52, "PREVIOUS", Cmd.Page, id: -1, enabled: page > 0);
        Button(1190, 715, 166, 52, "NEXT", Cmd.Page, id: 1, enabled: page + 1 < TracePages);
    }
}
