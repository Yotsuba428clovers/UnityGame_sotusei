using UnityEngine;

public static class GameSettings
{
    const string Prefix = "ElementShift.Settings.";
    public static float Bgm => PlayerPrefs.GetFloat(Prefix + "Bgm", 1f);
    public static float Effects => PlayerPrefs.GetFloat(Prefix + "Effects", 1f);
    public static float Voice => PlayerPrefs.GetFloat(Prefix + "Voice", 1f);
    public static float Sensitivity => PlayerPrefs.GetFloat(Prefix + "Sensitivity", 140f);
    public static bool Vibration => PlayerPrefs.GetInt(Prefix + "Vibration", 1) != 0;
    public static bool FirstPerson(bool fallback) => PlayerPrefs.GetInt(Prefix + "FirstPerson", fallback ? 1 : 0) != 0;
    public static void SetFloat(string key, float value) { PlayerPrefs.SetFloat(Prefix + key, value); }
    public static void SetInt(string key, int value) { PlayerPrefs.SetInt(Prefix + key, value); }
    public static int GetInt(string key, int fallback) => PlayerPrefs.GetInt(Prefix + key, fallback);

    public static void ApplyGraphics()
    {
        // SettingsMenu starts again on every scene load. Keep an already active
        // pipeline and display intact; still restore real changes on startup.
        if (PlayerPrefs.HasKey(Prefix + "Quality"))
        {
            int quality = Mathf.Clamp(GetInt("Quality", 0), 0, QualitySettings.names.Length - 1);
            if (QualitySettings.GetQualityLevel() != quality)
                QualitySettings.SetQualityLevel(quality, true);
        }

        int width = GetInt("Width", 0);
        int height = GetInt("Height", 0);
        if (width <= 0 || height <= 0) return;
        var mode = GetInt("Fullscreen", 1) != 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        if (Screen.width != width || Screen.height != height || Screen.fullScreenMode != mode)
            Screen.SetResolution(width, height, mode);
    }
}
