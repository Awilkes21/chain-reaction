using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    void DrawConsole()
    {
        Bevel(new(20, 18, 1560, 864), Case);
        foreach (int x in new[] { 43, 1557 })
            foreach (int y in new[] { 41, 859 }) Screw(x, y);
        Bevel(new(62, 56, 1476, 788), Ink, true, 5);
        if (screen == Page.Home) HomePanel();
        else
        {
            string title = screen switch
            {
                Page.Options => "SETTINGS",
                Page.Sharing or Page.ConfirmErase => "ONLINE SHARING",
                _ => "PLAYTEST DATA"
            };
            Text(111, 93, title, 66, Milk, 951, bold);
            Button(1245, 101, 237, 58, "BACK    [ESC]", Cmd.Menu, color: Ivory, size: 22);
            if (screen == Page.Options) OptionsPanel();
            else if (screen is Page.Sharing or Page.ConfirmErase) SharingPanel();
            else DataPanel();
        }
        Text(70, 852, $"CHAIN REACTION     /     v{ReleaseInfo.Version}", 16, Pale, 561, mono);
        for (int n = 0; n < 20; n++) Box(1305 + 11 * n, 853, 6, 15, Steel.Darkened(.33f));
    }

    void HomePanel()
    {
        // Painted lettering and a physical signal path share the game palette.
        Box(103, 107, 71, 6, Orange);
        Text(194, 96, "NINE ROUNDS    /    THREE SHOTS PER ROUND", 21, Pale, 665, mono);
        Text(95, 123, "CHAIN", 166, Milk, 557, bold);
        Text(95, 277, "REACTION", 166, Orange, 750, bold);
        Vector2[] wave = [new(565,224),new(635,224),new(671,161),new(727,280),new(756,224),new(862,224)];
        DrawPolyline(wave, Orange, 14, true);
        Jack(565,224,Milk,14);
        Jack(862,224,Milk,14);
        Text(108, 488, "Wire a machine. Fire a cell. Beat the quota.", 32, Milk, 770);
        DemoPath();

        Bevel(new(931, 93, 567, 716), Case);
        Screw(949, 111); Screw(1480, 111);
        Screw(949, 791); Screw(1480, 791);
        bool over = S.Phase is Phase.Lost or Phase.Won;
        var lamp = saveStatus == "Failed" ? Red : started ? Lime : Amber;
        Bevel(new(968, 131, 493, 112), Black, true);
        Lamp(998, 161, lamp, true, 6);
        string status = !started ? "READY" : over ? S.Phase == Phase.Won ? "SHIFT COMPLETE" : "QUOTA MISSED" :
            game.Shopping ? "SUPPLY COUNTER" : "RUN IN PROGRESS";
        Text(1020, 146, status, 20, lamp, 286, mono);
        Text(1326, 146, started ? $"R{S.Index + 1:00} / 09" : "R01 / 09", 19, Pale, 118, mono);
        Text(988, 186, S.Difficulty.ToString().ToUpperInvariant(), 26, Milk, 194, bold);
        Text(1194, 191, $"SEED  {S.Seed:00000000}", 20, Sky, 250, mono);
        var primary = !started ? "START RUN" : over ? "VIEW RESULTS" : "CONTINUE";
        Button(970, 267, 489, 80, primary + "     [ENTER]", Cmd.Resume,
            "Use the displayed seed and difficulty. Progress saves locally.", color: Orange, size: 32);
        Button(970, 369, 489, 61, "PRACTICE CIRCUIT    [T]", Cmd.Learn,
            "Try one guided round. Your saved run stays intact.", color: settings.Practiced ? Ivory : Sky, size: 23);
        Text(978, 442, settings.Practiced ? "Replay the lesson without changing your save." :
            "New here? Learn the controls in one round.", 19, Milk, 474);
        Button(970, 488, 489, 54, "NEW RUN   /   CHOOSE SEED    [N]", Cmd.Restart, "Choose difficulty and seed. Start a fresh run.", size: 20);
        Button(970, 559, 234, 55, "SETTINGS   [O]", Cmd.Options, size: 20);
        Button(1224, 559, 235, 55, "GUIDE   [F1]", Cmd.Help, size: 20);
        Button(970, 631, 489, 54, "PLAYTEST DATA    [D]", Cmd.Research, "Optional online sharing, local recording and diagnostic exports.");
        bool blocked = playtest?.Blocked == true;
        bool sharing = uploads?.Enabled == true;
        Lamp(984, 719, blocked ? Red : sharing ? Sky : Lime, blocked || settings.Logging || sharing);
        Text(1003, 707, sharing ? "Online sharing on" : uploads?.HasConsent == true ? "Online sharing paused" :
            uploads?.Deleting == true ? "Deletion pending" :
            blocked ? "Check playtest data" : settings.Logging ? "Recording locally" :
            uploads?.CanEnable == true ? "Optional online playtest" : "Recording off", 19, Pale, 254);
        Button(1273, 703, 186, 50, "QUIT", Cmd.Quit);
        string problem = saveStatus == "Failed" ? "Autosave failed" :
            !started && saveSource == SaveSource.Unavailable ? "Save unavailable" :
            !started && saveSource == SaveSource.Damaged ? "Damaged save" :
            saveSource == SaveSource.Backup && saveStatus != "Saved" ? "Backup loaded" : "";
        if (problem != "") Text(977, 749, problem, 18, Amber, 275);
    }

    void DemoPath()
    {
        // A miniature of the opening puzzle. Bias and Gain turn eight into 24,
        // then Fork keeps 24 and sends 12 to the other outlet.
        Bevel(new(105, 572, 770, 206), Case);
        Bevel(new(117, 584, 746, 182), Black, true);
        Screw(134, 600); Screw(846, 600); Screw(134, 749); Screw(846, 749);
        float t = settings.Reduced ? 5 : time % 5.2f;
        void Path(Vector2 a, Vector2 b, Color tint, float start, float length)
        {
            DrawLine(a,b,tint.Darkened(.62f),8,true);
            DrawLine(a,b,tint,3,true);
            float u = (t - start) / length;
            if (u < 0 || u >= 1) return;
            var pos = a.Lerp(b,u);
            Disc(pos.X,pos.Y,11,Alpha(tint,.4f)); Disc(pos.X,pos.Y,6,Milk);
        }
        Path(new(169,666),new(312,666),Amber,0,.7f);
        Path(new(312,666),new(469,666),Amber,.7f,.75f);
        Path(new(469,666),new(626,666),Amber,1.45f,.75f);
        Path(new(626,666),new(799,666),Amber,2.2f,.85f);
        Path(new(626,666),new(755,725),Sky,2.2f,.63f);
        Path(new(755,725),new(799,725),Sky,2.83f,.22f);
        for (int n = 0; n < 3; n++)
        {
            float x = 254 + n * 157;
            var c = n == 0 ? Amber : n == 1 ? Orange : Sky;
            bool on = t >= .7f + .75f * n;
            Bevel(new(x,610,116,110), Ivory);
            Box(x+5,615,106,27,c);
            Mid(x+5,617,106,n==0 ? "BIAS" : n==1 ? "GAIN" : "FORK",18,Ink,mono);
            Bevel(new(x+11,648,94,41),Ink,true);
            Mid(x+12,652,92,n==0 ? "+4" : n==1 ? "×2" : "1 + ½",25,c,mono);
            Lamp(x+58,704,c,on);
            Jack(x,666,c,9); Jack(x+116,666,c,9);
        }
        Mid(142,610,54,"IN",18,Pale,mono);
        Jack(169,666,Amber); Mid(139,689,60,"8",24,Milk,mono);
        Mid(767,610,64,"OUT",18,Pale,mono);
        Jack(799,666,Amber); Jack(799,725,Sky);
        Mid(813,654,41,t>=3.05f?"24":"–",20,Amber,mono);
        Mid(813,713,41,t>=3.05f?"12":"–",20,Sky,mono);
    }

    void OptionsPanel()
    {
        Button(912, 101, 295, 58, settings.Muted ? "UNMUTE   [M]" : "MUTE   [M]", Cmd.Sound, size: 21);
        void Row(Dial d, string title, string note, string value, bool canDown = true, bool canUp = true)
        {
            float y = 198 + 84 * (int)d;
            Line(110,y-7,1483,y-7,Steel,1);
            Text(117,y+11,title,24,Milk,300);
            Text(448,y+13,note,20,Pale,596);
            int id = (int)d + 1;
            Button(1080,y+3,69,57,"−",Cmd.Adjust,id:-id,size:26,enabled:canDown);
            Bevel(new(1163,y+3,235,57),Black,true);
            Mid(1167,y+16,227,value,22,canDown || canUp ? Amber : Pale,mono);
            Button(1413,y+3,69,57,"+",Cmd.Adjust,id:id,size:26,enabled:canUp);
        }
        Row(Dial.Master,"Master volume","All sounds, including menu clicks.", $"{settings.Master}%",settings.Master>0,settings.Master<100);
        Row(Dial.Effects,"Machine effects","Firing, components, score and round results.", $"{settings.Effects}%",settings.Effects>0,settings.Effects<100);
        Row(Dial.Speed,"Animation speed","S cycles speeds during a run. Replays have their own rate.",Rates[speed]);
        Row(Dial.Mode,"Display mode","Press F11 to switch at any time.",settings.Fullscreen?"FULLSCREEN":"WINDOWED");
        Row(Dial.Motion,"Motion","Reduced skips live animation and stops screen shake.",settings.Reduced?"REDUCED":"FULL");
        Row(Dial.Shake,"Screen shake","Impact intensity during large reactions.", settings.Reduced?"OFF":$"{settings.Shake}%",
            !settings.Reduced && settings.Shake>0,!settings.Reduced && settings.Shake<100);
        Row(Dial.Zoom,"Game interface","Move to a screen edge to pan. Menus and practice stay at 100%.",$"{settings.Zoom}%",settings.Zoom>100,settings.Zoom<150);
        Text(116,794,settings.Muted ? "Sound is muted. Press M to hear changes." : "Preferences apply immediately and stay on this computer.",19,settings.Muted?Amber:Sky,1256);
    }

    void DataPanel()
    {
        int count = playtest?.Count ?? 0;
        bool blocked = playtest?.Blocked == true;
        bool on = settings.Logging && !blocked;
        if (screen == Page.ConfirmClear)
        {
            Mid(171,310,1258,"CLEAR LOCAL HISTORY?",49,Amber,bold);
            Mid(171,405,1258,"This removes local history only. Your save, exports and any online sharing stay intact.",24,Milk);
            Button(402,522,370,75,"CANCEL",Cmd.Menu,size:25);
            Button(828,522,370,75,"CLEAR HISTORY",Cmd.ConfirmDelete,color:Red,size:25);
            return;
        }
        bool sharing = uploads?.Enabled == true;
        Bevel(new(110,196,1370,141), Case);
        Lamp(148,238,Sky,sharing,9);
        Text(177,217,"ONLINE PLAYTEST",30,sharing?Sky:Milk,735,bold);
        Text(143,273,uploads?.Status ?? "Online sharing unavailable.",21,Pale,869);
        Button(1050,231,396,66,"ONLINE SHARING",Cmd.Sharing,"Review data, opt in, stop sharing or delete uploads.",color:Sky,size:22);
        Lamp(146,397,Lime,on,8);
        Text(174,379,blocked?"HISTORY UNREADABLE":on?"LOCAL RECORDING ON":"LOCAL RECORDING OFF",28,on?Lime:Milk,500,bold);
        Text(687,384,$"{count} / 20 RUNS",19,Pale,177,mono);
        Wrap(120,432,691,blocked ? "Recording paused. Back up playtests-v1.json, then clear history to reset local recording." :
            "Keep seeds, decisions, play time, layouts and results on this device. Local recording is independent of online sharing. Export JSON to inspect runs in Lab.",21,Pale);
        Button(874,381,606,59,settings.Logging?"STOP LOCAL RECORDING":"RECORD RUNS LOCALLY",Cmd.Adjust,id:(int)Dial.Logging+1,color:on?Ivory:Lime,size:21,enabled:!blocked || settings.Logging);
        Button(874,463,291,56,"EXPORT JSON",Cmd.ExportLog,size:21,enabled:count>0);
        Button(1188,463,292,56,"CLEAR HISTORY",Cmd.DeleteLog,size:21,enabled:blocked || count>0);
        Line(110,565,1483,565,Steel,1);
        Text(117,602,"DIAGNOSTICS",25,Milk);
        Wrap(117,649,690,"Export build, system and error details for troubleshooting. This separate report omits game saves and playtest history.",20,Pale);
        Button(874,607,606,59,"EXPORT DIAGNOSTICS",Cmd.Diagnostics,size:21);
        Button(874,691,606,56,"OPEN EXPORT FOLDER",Cmd.OpenFolder,size:20);
    }

    void SharingPanel()
    {
        if (uploads == null) return;
        if (screen == Page.ConfirmErase)
        {
            Mid(171,263,1258,"DELETE ONLINE RUNS?",46,Amber,bold);
            Mid(171,349,1258,uploads.Destination,22,Sky,mono);
            Mid(171,413,1258,"Stop sharing and delete uploads linked to this playtest ID. This cannot be undone.",24,Milk);
            Mid(171,459,1258,"Your local history and save stay intact. Offline deletion retries while the game is open.",22,Pale);
            Button(402,555,370,75,"CANCEL",Cmd.Menu,size:25);
            Button(828,555,370,75,"STOP AND DELETE",Cmd.ConfirmErase,color:Red,size:25);
            return;
        }
        Bevel(new(110,193,1370,134),Case);
        Lamp(146,233,Sky,uploads.Enabled,9);
        Text(178,216,uploads.Status,25,Milk,1275,bold);
        string address = uploads.Destination;
        // Keep the full receiving host visible, including the effective suffix.
        for (int i = 0; i < address.Length; i += 102)
            Text(145,253 + 21*(i/102),address.Substring(i,Math.Min(102,address.Length-i)),18,Sky,1297,mono);

        void Detail(int y, string heading, string description)
        {
            Text(121,y,heading,23,Milk,295,bold);
            Wrap(460,y,981,description,21,Pale);
        }
        Detail(361,"YOUR CHOICE","Help balance the game by sharing new runs with the developer. Playing offline, practice and local recording work without sharing.");
        Detail(441,"WHAT IS SENT","Build, seed, difficulty, shots, layouts, decisions, time spent and results. A random playtest ID links your runs. No name, account, device ID, diagnostics or old history.");
        Detail(536,"HOW IT WORKS","Automatic uploads after actions. Up to 20 queued runs retry when connected. Online runs are kept for 90 days. Practice is always excluded.");
        Detail(618,"YOUR CONTROLS","Stopping clears the queue. Delete removes online runs and resets the playtest ID. Keep this profile until deletion succeeds.");
        Button(120,727,635,66,uploads.HasConsent?"STOP SHARING":"SHARE NEW RUNS",uploads.HasConsent?Cmd.StopSharing:Cmd.Share,
            color:uploads.HasConsent?Ivory:Sky,size:23,enabled:uploads.HasConsent || uploads.CanEnable);
        Button(788,727,692,66,uploads.Deleting?"DELETION PENDING":"DELETE ONLINE RUNS",Cmd.Erase,
            size:23,enabled:uploads.CanDelete);
    }
}
