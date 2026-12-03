using UnityEngine;
using UnityEngine.SceneManagement;

public enum BattleStage { Meadow, Storm }
public enum BattleMode { Standard, Endless, Tutorial }

// シーン遷移と再挑戦の間、選択した戦場・2属性・モードを保持する
public static class BattleLoadout
{
    public const float FocusedReactionMultiplier = 1.35f;
    static bool deployed;
    static BattleStage chosenStage;
    static BattleMode chosenMode;
    static Element primary, secondary;

    public static BattleStage SelectedStage => deployed ? chosenStage : StageForScene(SceneManager.GetActiveScene().name);
    public static BattleMode SelectedMode => deployed ? chosenMode : BattleMode.Standard;
    public static bool IsEndless => SelectedMode == BattleMode.Endless;
    public static bool IsTutorial => SelectedMode == BattleMode.Tutorial;
    public static Element Primary => deployed ? primary : RecommendedPrimary(SelectedStage);
    public static Element Secondary => deployed ? secondary : RecommendedSecondary(SelectedStage);

    public static string SceneName(BattleStage stage) => stage == BattleStage.Storm ? "StormCourt" : "battleScene";
    public static BattleStage StageForScene(string sceneName) => sceneName == "StormCourt" ? BattleStage.Storm : BattleStage.Meadow;
    public static Element RecommendedPrimary(BattleStage stage) => stage == BattleStage.Storm ? Element.Ice : Element.Fire;
    public static Element RecommendedSecondary(BattleStage stage) => stage == BattleStage.Storm ? Element.Lightning : Element.Wind;

    public static void GetForScene(string sceneName, out Element first, out Element second)
    {
        BattleStage stage = StageForScene(sceneName);
        bool useSelection = deployed && chosenStage == stage;
        first = useSelection ? primary : RecommendedPrimary(stage);
        second = useSelection ? secondary : RecommendedSecondary(stage);
    }

    public static void Select(BattleStage stage, Element first, Element second, BattleMode mode = BattleMode.Standard)
    {
        chosenStage = stage;
        chosenMode = mode;
        primary = first;
        secondary = second;
        deployed = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        deployed = false;
        chosenMode = BattleMode.Standard;
    }
}
