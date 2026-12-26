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
            Text(111, 93, screen == Page.Options ? "SETTINGS" : "PLAYTEST DATA", 66, Milk, 761, bold);
            Button(1245, 101, 237, 58, "BACK    [ESC]", Cmd.Menu, color: Ivory, size: 22);
            if (screen == Page.Options) OptionsPanel();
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
        Button(970, 631, 489, 54, "PLAYTEST DATA    [D]", Cmd.Research, "Recording is optional. Export local data to compare with bots.");
        bool blocked = playtest?.Blocked == true;
        Lamp(984, 719, blocked ? Red : Lime, blocked || settings.Logging);
        Text(1003, 707, blocked ? "Check playtest data" : settings.Logging ? "Recording locally" : "Recording off", 19, Pale, 254);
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
            Mid(171,405,1258,"This removes the local playtest records. Exported files and your game save stay intact.",24,Milk);
            Button(402,522,370,75,"CANCEL",Cmd.Menu,size:25);
            Button(828,522,370,75,"CLEAR HISTORY",Cmd.ConfirmDelete,color:Red,size:25);
            return;
        }
        Bevel(new(110,204,1370,184), Case);
        Lamp(150,249,on?Lime:Pale,on,9);
        Text(179,229,blocked?"HISTORY UNREADABLE":on?"RECORDING LOCALLY":"RECORDING OFF",32,on?Lime:Milk,576,bold);
        Button(1069,226,377,66,settings.Logging?"STOP RECORDING":"RECORD RUNS",Cmd.Adjust,id:(int)Dial.Logging+1,color:on?Ivory:Sky,size:22,enabled:!blocked || settings.Logging);
        Wrap(145,293,871,"Optional. Keep up to 20 runs on this device. Includes seeds, difficulty, decisions, active play time, machine layouts and outcomes.",21,Milk);
        Mid(1058,321,396,$"{count} / 20 RUNS",21,Pale,mono);
        Text(117,425,"PLAYTEST HISTORY",24,Milk,598);
        Wrap(117,466,690,blocked ? "Recording paused. Back up playtests-v1.json in the user data folder, then clear local history to reset it." : "No names or account details. Nothing uploads automatically. Turning recording off keeps the existing history. Practice is excluded.",20,Pale);
        Button(874,443,291,59,"EXPORT JSON",Cmd.ExportLog,color:Lime,size:21,enabled:count>0);
        Button(1188,443,292,59,"CLEAR HISTORY",Cmd.DeleteLog,size:21,enabled:blocked || count>0);
        Line(110,568,1483,568,Steel,1);
        Text(117,596,"DIAGNOSTICS",24,Milk);
        Wrap(117,633,690,"Export build, system and error details for troubleshooting. This separate report omits game saves and playtest history.",20,Pale);
        Button(874,610,606,59,"EXPORT DIAGNOSTICS",Cmd.Diagnostics,size:21);
        Line(110,724,1483,724,Steel,1);
        Text(117,762,"Import the exported JSON in Lab → Playtests, or share it directly with the developer.",20,Sky,1012);
        Button(1188,746,292,54,"OPEN FOLDER",Cmd.OpenFolder,size:20);
    }
}
