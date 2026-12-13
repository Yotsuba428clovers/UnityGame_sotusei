using System;
using UnityEngine;

// ラン記録・累積コイン・恒久魔剣強化レベル・最高ランクを永続保存する
public static class SaveManager
{
    const string Key = "Prototype.Musou.Stage01.Records.v1";

    [Serializable]
    public struct StageScores
    {
        public int standard, endless;
        // ハイスコアを出した回の最大コンボ。旧記録の0は比較に使わない。
        public int standardScoreCombo, endlessScoreCombo;

        public int BestFor(BattleMode mode) => mode switch
        {
            BattleMode.Standard => standard,
            BattleMode.Endless => endless,
            _ => 0
        };

        public int ComboAtBest(BattleMode mode) => mode switch
        {
            BattleMode.Standard => standardScoreCombo,
            BattleMode.Endless => endlessScoreCombo,
            _ => 0
        };

        public void Record(BattleMode mode, int score, int maxCombo = 0)
        {
            if (score <= BestFor(mode)) return;
            if (mode == BattleMode.Standard)
            {
                standard = score;
                standardScoreCombo = maxCombo;
            }
            else if (mode == BattleMode.Endless)
            {
                endless = score;
                endlessScoreCombo = maxCombo;
            }
        }
    }

    [Serializable]
    public sealed class Records
    {
        public int runs, clears, bestKills, bestCombo;
        public float bestClearSeconds;
        public RunResult lastResult;

        // ローグライトやり込み用（既存セーブとも後方互換）
        public int bankCoins;
        public int totalCoinsEarned;
        public int bestScore;
        public string bestRank = "";
        public int bestPerfectDodges;

        // 旧セーブの bestScore は戦場・モード不明なので、全体記録のまま残す。
        public StageScores meadowScores, stormScores;

        public StageScores ScoresFor(BattleStage stage) =>
            stage == BattleStage.Storm ? stormScores : meadowScores;

        public int BestScoreFor(BattleStage stage, BattleMode mode) => ScoresFor(stage).BestFor(mode);

        // 恒久魔剣強化レベル（各 0〜5）
        public int atkLv, hpLv, reactLv, gaugeLv, speedLv;
    }

    public static Records Load()
    {
        try
        {
            return JsonUtility.FromJson<Records>(PlayerPrefs.GetString(Key, "{}")) ?? new Records();
        }
        catch (ArgumentException)
        {
            Debug.LogWarning("Run records could not be read. Starting fresh records.");
            return new Records();
        }
    }

    public static void Save(Records data)
    {
        if (data == null) return;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    public static void Record(RunResult result, int coinsEarned = 0, int score = 0, string rank = "", int perfectDodges = 0)
    {
        var data = Load();
        data.runs++;
        if (result.cleared)
        {
            data.clears++;
            if (data.bestClearSeconds <= 0 || result.seconds < data.bestClearSeconds)
                data.bestClearSeconds = result.seconds;
        }
        data.bestKills = Mathf.Max(data.bestKills, result.kills);
        data.bestCombo = Mathf.Max(data.bestCombo, result.maxCombo);
        data.bestPerfectDodges = Mathf.Max(data.bestPerfectDodges, perfectDodges);

        if (coinsEarned > 0)
        {
            data.bankCoins += coinsEarned;
            data.totalCoinsEarned += coinsEarned;
        }
        if (score > data.bestScore)
        {
            data.bestScore = score;
            if (!string.IsNullOrEmpty(rank)) data.bestRank = rank;
        }
        else if (RankOrder(rank) > RankOrder(data.bestRank))
        {
            data.bestRank = rank;
        }

        if (BattleLoadout.SelectedStage == BattleStage.Storm)
            data.stormScores.Record(BattleLoadout.SelectedMode, score, result.maxCombo);
        else
            data.meadowScores.Record(BattleLoadout.SelectedMode, score, result.maxCombo);

        data.lastResult = result;
        Save(data);
    }

    static int RankOrder(string r)
    {
        switch (r)
        {
            case "S": return 4;
            case "A": return 3;
            case "B": return 2;
            case "C": return 1;
            default: return 0;
        }
    }
}
