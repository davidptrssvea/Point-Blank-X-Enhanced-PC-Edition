using System;
using System.IO;
using System.Globalization;
using Artoncode.Core;
using UnityEngine;

// The Unity process never sees player credentials and never makes network calls.
public static class ScoreEvents {
    sealed class Run {
        public string id = Guid.NewGuid().ToString("N");
        public int stageCount, continues;
        public bool pair;
    }
    static readonly Run[] runs = new Run[2];
    static readonly string[] destinations = { Destination("-pbx-p1"), Destination("-pbx-p2") };
    static string Destination(string option) {
#if PROBE
        return "simulation";
#else
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, option);
        if (i < 0 || i + 1 >= args.Length || args[i+1].Length != 32) return "offline";
        foreach (char c in args[i+1]) if ("0123456789abcdef".IndexOf(c) < 0) return "offline";
        return args[i+1];
#endif
    }

    static bool Label(string s) {
        if (String.IsNullOrEmpty(s) || s.Length > 40) return false;
        foreach (char c in s)
            if ("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-".IndexOf(c) < 0) return false;
        return true;
    }

    static void Save(int n, string stage, int points, bool cleared) {
        Run r = runs[n];
        if (r == null || r.stageCount == 0 || points < 0) return;
        GlobalData g = Singleton<GlobalData>.shared();
        string mode = g.isKidsMode ? "KIDS" : g.mode;
        if (!Label(mode) || (stage != "" && !Label(stage))) return;
        string folder = Path.Combine("Save/Scores", destinations[n]);
        Directory.CreateDirectory(folder);
        string id = r.id + "-" + (stage == "" ? "end" : r.stageCount.ToString(CultureInfo.InvariantCulture));
        string json = String.Format(CultureInfo.InvariantCulture,
            "{{\"id\":\"{0}\",\"slot\":{1},\"mode\":\"{2}\",\"stage\":\"{3}\",\"points\":{4},\"continues\":{5},\"players\":{6},\"cleared\":{7},\"device\":\"{8}\"}}",
            id, n + 1, mode, stage, points, r.continues, r.pair ? 2 : 1, cleared ? "true" : "false", PbxDesktop.control[n]);
        string path = Path.Combine(folder, id);
        File.WriteAllText(path + ".tmp", json);
        File.Move(path + ".tmp", path + ".json");
        if(stage=="")PostGame.Record(n,id,mode,PbxDesktop.control[n],points,r.pair,r.continues>0);
        Debug.Log("[Scores] P" + (n+1) + " " + mode + " " + (stage == "" ? "total" : stage) + " " + points);
#if PROBE
        PlayerData live = Player.getPlayer(n == 0 ? "P1" : "P2").playerData;
        int k = 0;
        foreach (PlayerScore s in live.scores) {
            if (s != null && ((int)s.shootCount > 0 || s.getLevelScore() != 0))
                Debug.Log("[PBX] live P" + (n+1) + " stage=" + k + " score=" + s.getLevelScore() +
                    " accuracy=" + s.getAccuracyScore() + " shots=" + (int)s.shootCount);
            ++k;
        }
#endif
    }

    public static void Track(GameTrackingData data) {
        try {
            int n = data.player == "P1" ? 0 : data.player == "P2" ? 1 : -1;
            GlobalData g = Singleton<GlobalData>.shared();
            // The cabinet clears isDemo only AFTER the title screen accepts Start.
            if (n < 0 || g.isLevelTestingMode || (g.isDemo && data.status != GameTrackingStatus.Start)) return;
            if (data.status == GameTrackingStatus.Start) {
                runs[n] = new Run();
                if (runs[1-n] != null) runs[0].pair = runs[1].pair = true;
            } else if (runs[n] != null) {
                if (data.status == GameTrackingStatus.Continue) runs[n].continues++;
                if (data.status == GameTrackingStatus.Result && !String.IsNullOrEmpty(data.stage)) {
                    runs[n].stageCount++;
                    Save(n, data.stage.ToUpperInvariant(), data.totalScore, data.successResult);
                }
                if (data.status == GameTrackingStatus.End) Finish(n, false);
            }
        } catch (Exception e) { Debug.LogWarning("[Scores] " + e.Message); }
    }

    static void Finish(int n, bool completed) {
        if (runs[n] == null) return;
        try {
            Player p = Player.getPlayer(n == 0 ? "P1" : "P2");
            if (p && !p.isInDemo && p.playerData != null && (!completed || p.isPlayerActive())) {
                runs[n].continues = p.playerData.continueCount;
                Save(n, "", p.playerData.getTotalScore(), completed);
            }
        } catch (Exception e) { Debug.LogWarning("[Scores] " + e.Message); }
        finally { runs[n] = null; }
    }

    public static void Complete() { Finish(0, true); Finish(1, true); }
    public static void Clear() { runs[0] = runs[1] = null; PostGame.ResetScores(); }
}
