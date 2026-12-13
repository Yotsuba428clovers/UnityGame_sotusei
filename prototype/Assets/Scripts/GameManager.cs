using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// ゲーム進行(撃破数・コンボ・クリア/ゲームオーバー・リスタート)
public class GameManager : MonoBehaviour
{
    public enum GameState { Playing, Cleared, GameOver }

    public static GameManager Instance { get; private set; }

    public const int KillGoal = 100;
    const int ComboPoints = 85, PerfectDodgePoints = 450;
    public float victoryDuration = 1.25f;
    public float resultSlideDuration = .55f;
    public bool ResultVisible { get; private set; }
    public float ClearTime { get; private set; }
    float runSeconds;

    public GameState State { get; private set; } = GameState.Playing;
    public int Kills { get; private set; }
    public int Coins { get; private set; }
    public float LastCoinAt { get; private set; } = float.NegativeInfinity;
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int PerfectDodges { get; private set; }
    public int ReactionsTriggered { get; private set; }
    public float DamageTaken { get; private set; }
    public int LiveScore => State == GameState.Playing ? CalculateScore(false) : FinalScore;
    public int PreviousBestScore { get; private set; }
    public bool IsNewBestScore => !BattleLoadout.IsTutorial && FinalScore > PreviousBestScore;
    public int FinalScore { get; private set; }
    public string FinalRank { get; private set; } = "C";
    public int RankBonusCoins { get; private set; }
    public float ElapsedTime => runSeconds;
    public bool IsEndless => BattleLoadout.IsEndless;
    public string BannerText { get; private set; } = "";
    public float BannerRemaining { get { return Mathf.Max(0f, bannerUntil - Time.unscaledTime); } }
    public bool ComboActive { get { return Time.time < comboExpire; } }

    float comboExpire, bannerUntil;
    int previousBestCombo;
    RunManager run;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        // リザルトを開く前に保存が完了するので、比較対象は出撃時の値を使う。
        var scores = SaveManager.Load().ScoresFor(BattleLoadout.SelectedStage);
        PreviousBestScore = scores.BestFor(BattleLoadout.SelectedMode);
        previousBestCombo = scores.ComboAtBest(BattleLoadout.SelectedMode);
        run = GetComponent<RunManager>();
        if (run == null) run = gameObject.AddComponent<RunManager>();
    }

    public void AddCombo(int n)
    {
        if (!ComboActive) Combo = 0;
        Combo += n;
        MaxCombo = Mathf.Max(MaxCombo, Combo);
        comboExpire = Time.time + 2.5f;
    }

    public void AddCoins(int amount)
    {
        if (State != GameState.Playing || amount <= 0) return;
        Coins += amount;
        LastCoinAt = Time.unscaledTime;
    }

    public void RecordPerfectDodge()
    {
        if (State != GameState.Playing) return;
        PerfectDodges++;
    }

    public void RecordReaction()
    {
        if (State != GameState.Playing) return;
        ReactionsTriggered++;
    }

    public void RecordPlayerDamage(float amount)
    {
        if (State != GameState.Playing || amount <= 0f) return;
        DamageTaken += amount;
    }

    int CalculateScore(bool cleared)
    {
        int killPts = Kills * 120;
        int comboPts = MaxCombo * ComboPoints;
        int dodgePts = PerfectDodges * PerfectDodgePoints;
        int reactionPts = ReactionsTriggered * 160;
        int clearPts = cleared ? 4000 : 0;
        int speedPts = cleared ? Mathf.Max(0, Mathf.RoundToInt((240f - ClearTime) * 18f)) : 0;
        int damagePenalty = Mathf.Min(2500, Mathf.RoundToInt(DamageTaken * 4f));
        return Mathf.Max(0, killPts + comboPts + dodgePts + reactionPts + clearPts + speedPts - damagePenalty);
    }

    public void EvaluateRunScore(bool cleared)
    {
        FinalScore = CalculateScore(cleared);

        if (cleared)
            FinalRank = FinalScore >= 16500 ? "S" : FinalScore >= 12500 ? "A" : FinalScore >= 8500 ? "B" : "C";
        else
            FinalRank = FinalScore >= 12000 ? "S" : FinalScore >= 7500 ? "A" : FinalScore >= 3800 ? "B" : "C";

        RankBonusCoins = FinalRank == "S" ? 40 : FinalRank == "A" ? 25 : FinalRank == "B" ? 15 : 5;
    }

    // 増分は該当項目の得点だけ。被ダメージや時間で変動する最終点は予測しない。
    public string NextRunTip()
    {
        if (BattleLoadout.IsTutorial) return "";
        if (PreviousBestScore > FinalScore && previousBestCombo > MaxCombo)
        {
            int gain = (previousBestCombo - MaxCombo) * ComboPoints;
            return UiLanguage.Pick($"ベスト時の{previousBestCombo}コンボを狙え（コンボ点 +{gain:N0}）",
                $"Match best run: {previousBestCombo} hits (+{gain:N0} combo pts)");
        }

        if (MaxCombo == 0)
            return UiLanguage.Pick($"敵をまとめて斬って3コンボ（コンボ点 {3 * ComboPoints}）",
                $"Hit 3 foes in one swing ({3 * ComboPoints} combo pts)");
        if (PerfectDodges == 0)
            return UiLanguage.Pick($"攻撃直前に回避しよう（ジャスト回避1回{PerfectDodgePoints}点）",
                $"Dodge just before impact ({PerfectDodgePoints} pts each)");

        int extra = PreviousBestScore > 0 && FinalScore <= PreviousBestScore
            ? Mathf.Clamp((PreviousBestScore - FinalScore) / ComboPoints + 1, 1, 5) : 5;
        return UiLanguage.Pick($"次は最大{MaxCombo + extra}コンボを狙え（コンボ点 +{extra * ComboPoints}）",
            $"Aim for a {MaxCombo + extra}-hit combo (+{extra * ComboPoints} combo pts)");
    }

    public void ShowBanner(string text, float seconds)
    {
        BannerText = text;
        bannerUntil = Time.unscaledTime + seconds;
    }

    public void OnEnemyKilled(Enemy e)
    {
        if (State != GameState.Playing) return;
        if (IsEndless)
        {
            Kills++;
            if (e.isBoss)
            {
                AddCoins(25);
                ShowBanner(UiLanguage.Pick("ボス撃破！ +25 コイン", "BOSS DEFEATED! +25 COINS"), 1.6f);
            }
            return;
        }
        if (!e.isBoss)
        {
            Kills++;
            return;
        }
        if (Kills >= KillGoal)
        {
            State = GameState.Cleared;
            ClearTime = runSeconds;
            ShowBanner("STAGE CLEAR", 1.05f);
            StartCoroutine(VictoryRoutine(e));
        }
    }

    IEnumerator VictoryRoutine(Enemy boss)
    {
        // Let the last attack finish tallying its hits before recording the result.
        yield return null;
        run.Finish(true);
        var player = FindFirstObjectByType<PlayerCombat>();
        if (player == null) { ResultVisible = true; yield break; }
        player.EndCombat();
        var camera = Camera.main;
        var follow = camera != null ? camera.GetComponent<CameraFollow>() : null;
        while (boss != null) yield return null;
        player.CelebrateVictory();
        if (follow != null) follow.BeginVictory(player.transform);
        yield return WaitPresentation(victoryDuration);
        float elapsed = 0;
        while (elapsed < resultSlideDuration)
        {
            if (SettingsMenu.IsOpen) { yield return null; continue; }
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / Mathf.Max(.01f, resultSlideDuration)));
            if (follow != null) follow.SetResultFraming(progress);
            yield return null;
        }
        if (follow != null) follow.SetResultFraming(1f);
        ResultVisible = true;
    }

    public void GameOver()
    {
        if (State != GameState.Playing) return;
        State = GameState.GameOver;
        ClearTime = runSeconds;
        run.Finish(false);
        var player = FindFirstObjectByType<PlayerCombat>();
        if (player != null) player.EndCombat();
        ResultVisible = true;
    }

    IEnumerator WaitPresentation(float duration)
    {
        float elapsed = 0;
        while (elapsed < duration)
        {
            if (!SettingsMenu.IsOpen) elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    public void RestartBattle()
    {
        run.RestartRun();
    }

    public void ReturnToTitle()
    {
        if (SettingsMenu.BlocksGameplay || SceneLoader.IsLoading) return;
        Time.timeScale = 1f;
        SceneLoader.Load("TitleScene");
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (SettingsMenu.BlocksGameplay) return;
        if (State == GameState.Playing) runSeconds += Time.deltaTime;
        if (State == GameState.Playing) return;
        if (State == GameState.Cleared && !ResultVisible) return;
        bool key = Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
        if (key) RestartBattle();
    }
}
