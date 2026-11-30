using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 戦闘のBGM、ドーパミン刺激SE、Epic Toon FX厳選エフェクト、画面フラッシュ、カットイン演出を統合管理する
public class CombatPresentation : MonoBehaviour
{
    public AudioClip swingSound, hitSound, warningSound, slamSound, specialSound;
    [Range(0, 1)] public float soundVolume = .48f;
    public static CombatPresentation Instance { get; private set; }
    public Material effectMaterial { get; private set; }

    [Header("ジャスト回避演出")]
    [Range(.1f, 1f)] public float justDodgeTimeScale = .24f;
    [Min(.05f)] public float justDodgeDuration = .48f;
    public Color justDodgeColor = new Color(.45f, .92f, 1f);

    float dodgeStarted, dodgeUntil;
    AudioSource audioSource, pitchedSource, ambience;
    AudioClip[] generated;
    float flashAlpha, nextSound;
    AudioClip strikeClack, strikeThump;
    AudioClip reactionBurst, wardGuardClip, wardShatterClip, coinPickupClip, shiftChimeClip;
    float nextWardGuardSound, nextCoinSound;
    int coinStreak;
    float lastCoinTime = -10f;

    BattleVfxAudioCatalog catalog;
    readonly GameObject[] strikeEffects = new GameObject[4];
    GameObject finishingImpact;
    float nextWarning, nextSlam;
    Color flashColor;
    Image flash;
    Image damageFlash;
    float damageAlpha;
    bool ownsTime;
    PlayerCombat ultimateCaster;
    UltimateCutIn cutIn;
    Color ultimateColor;
    LineRenderer bladeLight;
    Renderer cutInBlade;

    // コイン連続取得時のペンタトニック上昇音階（ド・レ・ミ・ソ・ラ・ド・レ・ミ）
    static readonly float[] CoinScalePitch = { 1.00f, 1.122f, 1.260f, 1.498f, 1.682f, 2.00f, 2.245f, 2.520f };

    void Awake()
    {
        Instance = this;
        catalog = BattleVfxAudioCatalog.Load();
        effectMaterial = new Material(Shader.Find("Sprites/Default"));

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        pitchedSource = gameObject.AddComponent<AudioSource>();
        pitchedSource.playOnAwake = false;

        generated = new[]
        {
            Tone("Blade", .15f, 580f, 110f, .60f),
            Tone("Impact", .22f, 145f, 42f, .52f),
            Tone("Warning", .26f, 360f, 540f, .12f),
            Tone("Slam", .65f, 92f, 24f, .48f),
            Tone("Special", .9f, 210f, 52f, .30f),
            Tone("Arena ambience", 8f, 48f, 48f, .03f)
        };
        strikeClack = Tone("Sword contact", .085f, 880f, 310f, .34f);
        strikeThump = Tone("Sword weight", .17f, 155f, 42f, .32f);
        reactionBurst = ChordTone("Reaction chime", .48f, 523.25f, 659.25f, 783.99f, 130.8f);
        wardGuardClip = Tone("Ward guard", .14f, 1240f, 860f, .16f);
        wardShatterClip = ChordTone("Ward shatter", .52f, 587.33f, 880f, 1174.66f, 110f);
        coinPickupClip = Tone("Coin pickup", .13f, 1046.5f, 1568f, .04f);
        shiftChimeClip = ChordTone("Shift slash chime", .36f, 659.25f, 987.77f, 1318.5f, 164.8f);

        StatusCutIn.Create(transform);

        string[] colors = { "Red", "Blue", "Yellow", "Green" };
        for (int i = 0; i < colors.Length; i++)
            strikeEffects[i] = Resources.Load<GameObject>("SwordHitMini" + colors[i]);
        finishingImpact = Resources.Load<GameObject>("SwordHitYellowCritical");

        ambience = gameObject.AddComponent<AudioSource>();
        ambience.clip = generated[5];
        ambience.loop = true;
        ambience.volume = .06f;
        ambience.Play();

        gameObject.AddComponent<AudioVolumeChannel>().Configure(ambience, AudioVolumeChannel.Bus.Bgm);
        gameObject.AddComponent<AudioVolumeChannel>().Configure(audioSource, AudioVolumeChannel.Bus.Effects);
        gameObject.AddComponent<AudioVolumeChannel>().Configure(pitchedSource, AudioVolumeChannel.Bus.Effects);

        // 戦場に応じた疾走アクションBGMを自動再生
        bool isStorm = BattleLoadout.StageForScene(SceneManager.GetActiveScene().name) == BattleStage.Storm;
        GameMusicPlayer.Play(isStorm ? GameMusicPlayer.Track.BattleStorm : GameMusicPlayer.Track.BattleMeadow);

        var go = new GameObject("Combat Screen Flash", typeof(Canvas));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15;
        var image = new GameObject("Flash", typeof(RectTransform), typeof(Image));
        image.transform.SetParent(go.transform, false);
        flash = image.GetComponent<Image>();
        flash.raycastTarget = false;
        var r = flash.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.sizeDelta = Vector2.zero;
        flash.color = Color.clear;

        var damage = new GameObject("Damage Flash", typeof(RectTransform), typeof(Image));
        damage.transform.SetParent(go.transform, false);
        damageFlash = damage.GetComponent<Image>();
        damageFlash.raycastTarget = false;
        var dr = damageFlash.rectTransform;
        dr.anchorMin = Vector2.zero;
        dr.anchorMax = Vector2.one;
        dr.sizeDelta = Vector2.zero;
        damageFlash.color = Color.clear;
    }

    static AudioClip Tone(string name, float seconds, float start, float end, float noise)
    {
        const int rate = 22050;
        int length = Mathf.CeilToInt(seconds * rate);
        var samples = new float[length];
        var random = new System.Random(name.Length * 123);
        float phase = 0f, filtered = 0f;
        for (int i = 0; i < length; i++)
        {
            float p = i / (float)length;
            phase += 2f * Mathf.PI * Mathf.Lerp(start, end, p) / rate;
            filtered = Mathf.Lerp(filtered, (float)random.NextDouble() * 2f - 1f, .18f);
            float envelope = name == "Arena ambience" ? .6f : Mathf.Min(1f, p * 45f) * Mathf.Pow(1f - p, 2f);
            samples[i] = (Mathf.Sin(phase) * (1f - noise) + filtered * noise) * envelope * .48f;
        }
        var clip = AudioClip.Create(name, length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    static AudioClip ChordTone(string name, float seconds, float f1, float f2, float f3, float bass)
    {
        const int rate = 22050;
        int length = Mathf.CeilToInt(seconds * rate);
        var samples = new float[length];
        float p1 = 0f, p2 = 0f, p3 = 0f, pb = 0f;
        for (int i = 0; i < length; i++)
        {
            float p = i / (float)length;
            float rise = 1f + p * .14f;
            p1 += 2f * Mathf.PI * (f1 * rise) / rate;
            p2 += 2f * Mathf.PI * (f2 * rise) / rate;
            p3 += 2f * Mathf.PI * (f3 * rise) / rate;
            pb += 2f * Mathf.PI * Mathf.Lerp(bass, bass * .32f, p) / rate;
            // 僅かなアルペジオ遅延で煌びやかな響きを作る
            float e1 = Mathf.Min(1f, p * 65f) * Mathf.Pow(1f - p, 1.6f);
            float e2 = p > .05f ? Mathf.Min(1f, (p - .05f) * 60f) * Mathf.Pow(1f - p, 1.5f) : 0f;
            float e3 = p > .10f ? Mathf.Min(1f, (p - .10f) * 55f) * Mathf.Pow(1f - p, 1.4f) : 0f;
            float bassEnv = Mathf.Min(1f, p * 85f) * Mathf.Pow(1f - p, 3.0f);
            samples[i] = (Mathf.Sin(p1) * .30f * e1 + Mathf.Sin(p2) * .28f * e2 + Mathf.Sin(p3) * .26f * e3 + Mathf.Sin(pb) * .48f * bassEnv) * .60f;
        }
        var clip = AudioClip.Create(name, length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public static void Sound(int kind, Vector3 position)
    {
        var self = Instance;
        if (self == null) return;
        if (kind < 2 && Time.unscaledTime < self.nextSound) return;
        if (kind == 2 && Time.unscaledTime < self.nextWarning) return;
        if (kind == 3 && Time.unscaledTime < self.nextSlam) return;
        if (kind < 2) self.nextSound = Time.unscaledTime + .05f;
        if (kind == 2) self.nextWarning = Time.unscaledTime + .12f;
        if (kind == 3) self.nextSlam = Time.unscaledTime + .1f;
        AudioClip[] overrides = { self.swingSound, self.hitSound, self.warningSound, self.slamSound, self.specialSound };
        var clip = overrides[kind] != null ? overrides[kind] : self.generated[kind];
        float distance = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, position) : 0f;
        float volume = self.soundVolume * Mathf.Clamp01(1f - distance / 42f);
        self.audioSource.PlayOneShot(clip, volume);
    }

    // 通常コンボの斬撃弧（Epic Toon FX）
    public static void PlayLightSlashFx(Vector3 pos, Vector3 forward, int step)
    {
        var self = Instance;
        if (self == null || self.catalog == null) return;
        Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
        if (step >= 3)
        {
            if (self.catalog.lightFinisherSlash != null)
                Fx.Play(self.catalog.lightFinisherSlash, pos + Vector3.up * 1.05f + forward * .85f, look * Quaternion.Euler(0f, 0f, -18f), 1.65f);
            if (self.catalog.lightFinisherSpin != null)
                Fx.Play(self.catalog.lightFinisherSpin, pos + Vector3.up * .95f, look, 1.45f);
        }
        else if (self.catalog.lightSlash != null)
        {
            float roll = step == 2 ? 155f : 18f;
            Fx.Play(self.catalog.lightSlash, pos + Vector3.up * 1.0f + forward * .8f, look * Quaternion.Euler(0f, 0f, roll), 1.45f);
        }
    }

    // 属性強攻撃・分岐フィニッシュの斬撃弧＆属性サウンド（Epic Toon FX）
    public static void PlayElementSlashFx(Vector3 pos, Vector3 forward, Element element, bool branch)
    {
        var self = Instance;
        if (self == null || self.catalog == null) return;
        int idx = (int)element;
        Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
        if (self.catalog.elementSlash != null && idx < self.catalog.elementSlash.Length && self.catalog.elementSlash[idx] != null)
            Fx.Play(self.catalog.elementSlash[idx], pos + Vector3.up * 1.05f + forward * .95f, look, branch ? 1.95f : 1.55f);
        if (branch && self.catalog.elementPillar != null && idx < self.catalog.elementPillar.Length && self.catalog.elementPillar[idx] != null)
            Fx.Play(self.catalog.elementPillar[idx], pos + forward * 2.2f, look, .95f);

        if (self.catalog.elementSwingSfx != null && idx < self.catalog.elementSwingSfx.Length && self.catalog.elementSwingSfx[idx] != null)
            self.audioSource.PlayOneShot(self.catalog.elementSwingSfx[idx], self.soundVolume * (branch ? .85f : .65f));
    }

    // コンボ〆の特殊属性切替攻撃「シフトスラッシュ！」の特大演出＆SE
    public static void ShiftSlashImpact(Vector3 position, Vector3 forward, Element newElement)
    {
        var self = Instance;
        Color col = ElementUtil.GetColor(newElement);
        int idx = (int)newElement;

        if (self != null)
        {
            self.flashColor = Color.Lerp(col, Color.white, .40f);
            self.flashAlpha = Mathf.Max(self.flashAlpha, .18f);

            // Epic Toon FX 360°回転斬撃＋属性ノヴァ
            if (self.catalog != null)
            {
                Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
                if (self.catalog.elementShiftWhirlwind != null && idx < self.catalog.elementShiftWhirlwind.Length && self.catalog.elementShiftWhirlwind[idx] != null)
                    Fx.Play(self.catalog.elementShiftWhirlwind[idx], position + Vector3.up * 1.0f, look, 1.85f);
                if (self.catalog.elementNova != null && idx < self.catalog.elementNova.Length && self.catalog.elementNova[idx] != null)
                    Fx.Play(self.catalog.elementNova[idx], position + Vector3.up * .35f, Quaternion.identity, 1.35f);

                if (self.catalog.shiftSlashFlashSfx != null)
                    self.audioSource.PlayOneShot(self.catalog.shiftSlashFlashSfx, self.soundVolume * .95f);
                if (self.catalog.shiftSlashMagicSfx != null)
                    self.audioSource.PlayOneShot(self.catalog.shiftSlashMagicSfx, self.soundVolume * .78f);
            }
            self.audioSource.PlayOneShot(self.shiftChimeClip, self.soundVolume * .95f);
            CameraFollow.Punch(2.6f, .24f);
            CameraFollow.Shake(.22f, .15f);
            Rumble.Play(.20f, .62f, .14f);
        }

        CombatPulse.Create(position + Vector3.up * .4f, col, 4.6f, .32f);
        DamagePopup.SpawnText(position + Vector3.up * 2.25f,
            UiLanguage.Pick("特殊切替斬り！", "SHIFT SLASH!"),
            Color.Lerp(col, Color.white, .32f), true);
    }

    // 属性反応発動時のドーパミン爆発演出（Epic Toon FX爆発＋ノヴァ＋実WAV＋和音＋カットイン）
    public static void ReactionImpact(Vector3 position, Element opener, Element finisher, bool focusedBonus, bool wardBroken)
    {
        var self = Instance;
        int idx = (int)finisher;
        if (self != null)
        {
            Color col = Color.Lerp(ElementUtil.GetColor(opener), ElementUtil.GetColor(finisher), .55f);
            self.flashColor = Color.Lerp(col, Color.white, .38f);
            self.flashAlpha = Mathf.Max(self.flashAlpha, wardBroken ? .24f : .16f);

            if (self.catalog != null)
            {
                if (self.catalog.elementReactionBurst != null && idx < self.catalog.elementReactionBurst.Length && self.catalog.elementReactionBurst[idx] != null)
                    Fx.Play(self.catalog.elementReactionBurst[idx], position + Vector3.up * .95f, Quaternion.identity, focusedBonus ? 1.55f : 1.25f);
                if (self.catalog.elementNova != null && idx < self.catalog.elementNova.Length && self.catalog.elementNova[idx] != null)
                    Fx.Play(self.catalog.elementNova[idx], position + Vector3.up * .25f, Quaternion.identity, 1.15f);
                if (self.catalog.elementReactionSfx != null && idx < self.catalog.elementReactionSfx.Length && self.catalog.elementReactionSfx[idx] != null)
                    self.audioSource.PlayOneShot(self.catalog.elementReactionSfx[idx], self.soundVolume * 1.0f);
                if (wardBroken)
                {
                    if (self.catalog.wardBreakBurst != null)
                        Fx.Play(self.catalog.wardBreakBurst, position + Vector3.up * 1.1f, Quaternion.identity, 1.5f);
                    if (self.catalog.wardBreakSparkleSfx != null)
                        self.audioSource.PlayOneShot(self.catalog.wardBreakSparkleSfx, self.soundVolume * 1.0f);
                    if (self.catalog.wardBreakSharpSfx != null)
                        self.audioSource.PlayOneShot(self.catalog.wardBreakSharpSfx, self.soundVolume * .9f);
                }
            }

            self.audioSource.PlayOneShot(self.reactionBurst, self.soundVolume * (wardBroken ? 1.15f : 1.0f));
            if (wardBroken) self.audioSource.PlayOneShot(self.wardShatterClip, self.soundVolume * 1.05f);
            CameraFollow.Punch(wardBroken ? 3.4f : 2.3f, .25f);
            CameraFollow.Shake(wardBroken ? .30f : .20f, .17f);
            Rumble.Play(.24f, wardBroken ? .78f : .56f, .16f);
        }

        StatusCutIn.ShowReaction(opener, finisher, focusedBonus, wardBroken);
        if (wardBroken)
        {
            CombatPulse.Create(position + Vector3.up * .8f, new Color(1f, .86f, .32f), 3.6f, .38f);
            DamagePopup.SpawnText(position + Vector3.up * 2.55f, UiLanguage.Pick("結界破壊！", "WARD BREAK!"), new Color(1f, .90f, .35f), true);
        }
    }

    public static void WardDeflect(Vector3 position)
    {
        var self = Instance;
        if (self != null && Time.unscaledTime >= self.nextWardGuardSound)
        {
            self.nextWardGuardSound = Time.unscaledTime + .15f;
            var clip = (self.catalog != null && self.catalog.wardGuardSfx != null) ? self.catalog.wardGuardSfx : self.wardGuardClip;
            self.audioSource.PlayOneShot(clip, self.soundVolume * .95f);
        }
        CombatPulse.Create(position + Vector3.up * 1.1f, new Color(1f, .82f, .32f), 1.4f, .22f);
    }

    // コイン連取時のペンタトニック上昇チャイム（ド・レ・ミ・ソ・ラ・ド…）
    public static void CoinPickup()
    {
        var self = Instance;
        if (self == null || Time.unscaledTime < self.nextCoinSound) return;
        self.nextCoinSound = Time.unscaledTime + .045f;

        if (Time.unscaledTime - self.lastCoinTime > .9f) self.coinStreak = 0;
        else self.coinStreak = Mathf.Min(self.coinStreak + 1, CoinScalePitch.Length - 1);
        self.lastCoinTime = Time.unscaledTime;

        self.pitchedSource.pitch = CoinScalePitch[self.coinStreak];
        self.pitchedSource.PlayOneShot(self.coinPickupClip, self.soundVolume * .62f);
        if (self.catalog != null && self.catalog.coinSparkleSfx != null && self.coinStreak % 3 == 0)
            self.audioSource.PlayOneShot(self.catalog.coinSparkleSfx, self.soundVolume * .35f);
    }

    public static void PlayerDamage()
    {
        var self = Instance;
        if (self == null) return;
        self.damageAlpha = .24f;
        self.damageFlash.color = new Color(.85f, .015f, .025f, self.damageAlpha);
    }

    public static void JustDodge(Vector3 position, Element element = Element.Ice)
    {
        var self = Instance;
        if (self == null) return;
        self.dodgeStarted = Time.unscaledTime;
        self.dodgeUntil = self.dodgeStarted + Mathf.Max(.05f, self.justDodgeDuration);
        self.flashColor = Color.Lerp(self.justDodgeColor, Color.white, .35f);
        self.flashAlpha = .20f;
        var ground = CombatPulse.Create(position, self.justDodgeColor, 3.4f, .46f);
        if (ground != null) ground.name = "Just Dodge Ground Ring";
        var halo = CombatPulse.Create(position + Vector3.up, Color.white, 1.55f, .34f);
        if (halo != null)
        {
            halo.name = "Just Dodge Halo";
            halo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
        if (self.catalog != null)
        {
            int idx = (int)element;
            if (self.catalog.elementNova != null && idx < self.catalog.elementNova.Length && self.catalog.elementNova[idx] != null)
                Fx.Play(self.catalog.elementNova[idx], position + Vector3.up * .4f, Quaternion.identity, 1.05f);
            if (self.catalog.shiftSlashFlashSfx != null)
                self.audioSource.PlayOneShot(self.catalog.shiftSlashFlashSfx, self.soundVolume * .92f);
        }
        self.audioSource.PlayOneShot(self.shiftChimeClip, self.soundVolume * .95f);
        CameraFollow.Punch(3.8f, .34f);
        Rumble.Play(.25f, .52f, .16f);

        DamagePopup.SpawnText(position + Vector3.up * 2.15f,
            UiLanguage.Pick("ジャスト回避！", "PERFECT DODGE!"),
            new Color(.56f, .96f, 1f), true);
        StatusCutIn.ShowStatus("PERFECT DODGE", "ジャスト回避！", "PERFECT DODGE!",
            "今だ！攻撃 [□ / △] でカウンター反撃！",
            "Strike now [□ / △] for Counter Slash!", element, 2);
    }

    // ジャスト回避直後の高速反撃「カウンター反撃！」演出
    public static void CounterSlashImpact(Vector3 position, Vector3 forward, Element element)
    {
        var self = Instance;
        Color col = Color.Lerp(ElementUtil.GetColor(element), new Color(1f, .90f, .46f), .38f);
        int idx = (int)element;

        if (self != null)
        {
            self.flashColor = Color.Lerp(col, Color.white, .5f);
            self.flashAlpha = Mathf.Max(self.flashAlpha, .24f);
            if (self.catalog != null)
            {
                Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
                if (self.catalog.elementShiftWhirlwind != null && idx < self.catalog.elementShiftWhirlwind.Length && self.catalog.elementShiftWhirlwind[idx] != null)
                    Fx.Play(self.catalog.elementShiftWhirlwind[idx], position + Vector3.up * 1.05f, look, 2.2f);
                if (self.catalog.elementReactionBurst != null && idx < self.catalog.elementReactionBurst.Length && self.catalog.elementReactionBurst[idx] != null)
                    Fx.Play(self.catalog.elementReactionBurst[idx], position + Vector3.up * .8f + forward * 1.1f, Quaternion.identity, 1.25f);
                if (self.catalog.shiftSlashMagicSfx != null)
                    self.audioSource.PlayOneShot(self.catalog.shiftSlashMagicSfx, self.soundVolume * 1.05f);
                if (self.catalog.hitMetalSfx != null)
                    self.audioSource.PlayOneShot(self.catalog.hitMetalSfx, self.soundVolume * .95f);
            }
            self.audioSource.PlayOneShot(self.wardShatterClip, self.soundVolume * .90f);
            CameraFollow.Punch(4.4f, .30f);
            CameraFollow.Shake(.32f, .20f);
            Rumble.Play(.40f, .82f, .18f);
        }

        CombatPulse.Create(position + Vector3.up * .35f, col, 5.6f, .38f);
        DamagePopup.SpawnText(position + Vector3.up * 2.35f,
            UiLanguage.Pick("カウンター反撃！", "COUNTER SLASH!"),
            new Color(1f, .92f, .44f), true);
    }

    public static void Special(PlayerCombat caster, Element element, Vector3 position)
    {
        var self = Instance;
        if (self == null) return;
        self.ultimateCaster = caster;
        self.ultimateColor = ElementUtil.GetColor(element);
        if (!self.cutIn) self.cutIn = UltimateCutIn.Create(self.transform);
        self.cutIn.transform.parent.gameObject.SetActive(true);
        self.cutIn.DrawFrame(self.ultimateColor, 0f);
        if (!self.bladeLight && caster.swordRenderers != null && caster.swordRenderers.Length > 0 &&
            caster.swordRenderers[0] != null && caster.swordRenderers[0].name == "MagicSword")
        {
            self.cutInBlade = caster.swordRenderers[0];
            var blade = self.cutInBlade.transform;
            self.bladeLight = new GameObject("ULT blade glint").AddComponent<LineRenderer>();
            self.bladeLight.transform.SetParent(blade, false);
            self.bladeLight.useWorldSpace = true;
            self.bladeLight.sharedMaterial = self.effectMaterial;
            self.bladeLight.widthCurve = new AnimationCurve(new Keyframe(0f, .025f), new Keyframe(.10f, .025f),
                new Keyframe(.13f, .062f), new Keyframe(.78f, .043f), new Keyframe(1f, 0f));
            self.bladeLight.positionCount = 9;
        }
        if (self.bladeLight)
        {
            self.bladeLight.enabled = true;
            self.cutInBlade.forceRenderingOff = true;
            self.bladeLight.startColor = self.ultimateColor;
            self.bladeLight.endColor = Color.white;
        }
        self.flashColor = self.ultimateColor;
        self.flashAlpha = .14f;
        Sound(4, position);
    }

    public static void Impact(Vector3 position, Color color, bool heavy)
    {
        CombatPulse.Create(position, color, heavy ? 1.6f : .65f, heavy ? .35f : .19f);
        if (Instance == null) return;
        Sound(1, position);
    }

    public static void StrikeImpact(Vector3 position, Element? element, bool accent, float scale, GameObject fallback)
    {
        var self = Instance;
        if (self == null) return;
        GameObject prefab = null;
        if (element.HasValue && self.catalog != null && self.catalog.elementHitMagic != null)
        {
            int idx = (int)element.Value;
            if (idx < self.catalog.elementHitMagic.Length) prefab = self.catalog.elementHitMagic[idx];
        }
        if (prefab == null && accent) prefab = self.finishingImpact;
        if (prefab == null) prefab = self.strikeEffects[(int)(element ?? Element.Lightning)];
        if (prefab == null) prefab = fallback;
        Quaternion facing = Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
        Fx.Play(prefab, position, facing, scale * (element.HasValue ? .42f : 1f));
    }

    // コンボ数に応じて心地よく音程が上がるドーパミン・ヒットSE
    public static void StrikeSound(bool heavy, float volume)
    {
        var self = Instance;
        if (self == null) return;
        int combo = GameManager.Instance != null ? GameManager.Instance.Combo : 0;
        float pitch = 1.0f + Mathf.Min(combo, 24) * .014f + Random.Range(-.02f, .02f);

        self.pitchedSource.pitch = pitch;
        var baseClip = self.hitSound != null ? self.hitSound : self.strikeClack;
        self.pitchedSource.PlayOneShot(baseClip, self.soundVolume * volume);

        if (self.catalog != null && self.catalog.hitMetalSfx != null)
            self.pitchedSource.PlayOneShot(self.catalog.hitMetalSfx, self.soundVolume * volume * (heavy ? .58f : .34f));

        if (heavy)
        {
            self.audioSource.PlayOneShot(self.strikeThump, self.soundVolume * volume * 1.15f);
            if (self.catalog != null && self.catalog.hitMiniMagicSfx != null)
                self.audioSource.PlayOneShot(self.catalog.hitMiniMagicSfx, self.soundVolume * volume * .62f);
        }
    }

    public static void LightningArc(Vector3 from, Vector3 to, Color color)
    {
        if (Instance == null) return;
        var arc = new GameObject("Chain lightning");
        var line = arc.AddComponent<LineRenderer>();
        line.sharedMaterial = Instance.effectMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.positionCount = 6;
        line.startWidth = .14f;
        line.endWidth = .08f;
        line.startColor = Color.Lerp(color, Color.white, .70f);
        line.endColor = color;
        line.SetPosition(0, from);
        for (int i = 1; i < 5; i++)
            line.SetPosition(i, Vector3.Lerp(from, to, i / 5f) + Random.insideUnitSphere * .27f);
        line.SetPosition(5, to);
        Destroy(arc, .16f);
    }

    void Update()
    {
        if (SettingsMenu.IsOpen || Time.timeScale == 0f) return;
        float scale = ultimateCaster && ultimateCaster.IsUltimateWindup ? .20f : 1f;
        if (Time.unscaledTime < dodgeUntil)
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - dodgeStarted) / Mathf.Max(.05f, justDodgeDuration));
            float dodgeScale = Mathf.Lerp(justDodgeTimeScale, 1f, Mathf.SmoothStep(0f, 1f, progress));
            scale = Mathf.Min(scale, dodgeScale);
        }
        if (scale < 1f) { Time.timeScale = scale; ownsTime = true; }
        else if (ownsTime) { Time.timeScale = 1f; ownsTime = false; }

        flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.unscaledDeltaTime * .52f);
        flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashAlpha);
        damageAlpha = Mathf.MoveTowards(damageAlpha, 0f, Time.unscaledDeltaTime * .8f);
        damageFlash.color = new Color(.85f, .015f, .025f, damageAlpha);
    }

    void LateUpdate()
    {
        if (!cutIn || !cutIn.transform.parent.gameObject.activeSelf) return;
        if (ultimateCaster && ultimateCaster.IsUltimateWindup)
        {
            cutIn.DrawFrame(ultimateColor, ultimateCaster.UltimateWindupProgress);
            if (bladeLight)
            {
                for (int i = 0; i < bladeLight.positionCount; i++)
                {
                    float t = i / (float)(bladeLight.positionCount - 1);
                    bladeLight.SetPosition(i, cutInBlade.transform.TransformPoint(Vector3.forward * Mathf.Lerp(-.47f, .56f, t)));
                }
            }
            return;
        }
        cutIn.transform.parent.gameObject.SetActive(false);
        if (bladeLight) bladeLight.enabled = false;
        if (cutInBlade) cutInBlade.forceRenderingOff = false;
        flashColor = Color.Lerp(ultimateColor, Color.white, .7f);
        flashAlpha = .24f;
        ultimateCaster = null;
    }

    void OnDestroy()
    {
        if (Instance == this) { Instance = null; if (ownsTime) Time.timeScale = 1f; }
        if (effectMaterial != null) Destroy(effectMaterial);
        if (generated != null) foreach (var clip in generated) if (clip != null) Destroy(clip);
        if (strikeClack != null) Destroy(strikeClack);
        if (strikeThump != null) Destroy(strikeThump);
        if (reactionBurst != null) Destroy(reactionBurst);
        if (wardGuardClip != null) Destroy(wardGuardClip);
        if (wardShatterClip != null) Destroy(wardShatterClip);
        if (coinPickupClip != null) Destroy(coinPickupClip);
        if (shiftChimeClip != null) Destroy(shiftChimeClip);
    }
}
