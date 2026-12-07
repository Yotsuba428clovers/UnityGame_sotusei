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
    float nextWarning, nextSlam;
    Color flashColor;
    Image flash;
    Image damageFlash;
    Image crisisEdgeL, crisisEdgeR, crisisEdgeT, crisisEdgeB;
    PlayerCombat cachedPlayer;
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
        // 雷テーマカラー厳守：雷ヒットは黄色ではなくカタログの紫ヒットを使用
        if (catalog != null && catalog.elementHitMagic != null && catalog.elementHitMagic.Length > 2 && catalog.elementHitMagic[2] != null)
            strikeEffects[2] = catalog.elementHitMagic[2];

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

        // 低HP（35%以下）時に画面四辺が脈動するスリル演出用クリムゾン・ビネット
        crisisEdgeL = CreateCrisisEdge(go.transform, "Crisis L", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, .5f), new Vector2(54f, 0f));
        crisisEdgeR = CreateCrisisEdge(go.transform, "Crisis R", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, .5f), new Vector2(54f, 0f));
        crisisEdgeT = CreateCrisisEdge(go.transform, "Crisis T", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(.5f, 1f), new Vector2(0f, 44f));
        crisisEdgeB = CreateCrisisEdge(go.transform, "Crisis B", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 44f));
    }

    static Image CreateCrisisEdge(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 size)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = img.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        img.color = Color.clear;
        img.raycastTarget = false;
        return img;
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

    // 通常コンボの斬撃弧（装備中の属性色を上品に乗せ、強攻撃の鮮烈さとのメリハリを保つ）
    public static void PlayLightSlashFx(Vector3 pos, Vector3 forward, int step, Element? equippedElement = null)
    {
        var self = Instance;
        if (self == null || self.catalog == null) return;
        Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
        Vector3 center = pos + Vector3.up * 1.05f + forward * .75f;
        Color softCol = equippedElement.HasValue
            ? Color.Lerp(ElementUtil.GetColor(equippedElement.Value), Color.white, .36f)
            : new Color(.68f, .92f, 1f);

        if (step >= 3)
        {
            // 3段目：斬り上げ（斜め縦軌道 70°＋装備属性の淡い発光弧）
            CustomCombatVfx.SpawnCrescentWave(pos, forward, softCol, 2.25f, 70f, 1.9f, .25f);
            GameObject spiral = self.catalog.cfxrSwordThinSpiralPlain != null
                ? self.catalog.cfxrSwordThinSpiralPlain
                : (self.catalog.cfxrSwordSpiral != null && self.catalog.cfxrSwordSpiral.Length > 2 ? self.catalog.cfxrSwordSpiral[2] : null);
            if (spiral != null)
                Fx.PlayTinted(spiral, pos + Vector3.up * 1.05f + forward * .45f, look * Quaternion.Euler(0f, 0f, 70f), .76f, softCol, .90f, .52f);
            if (self.catalog.lightFinisherSlash != null)
                Fx.PlayTinted(self.catalog.lightFinisherSlash, center, look * Quaternion.Euler(20f, 0f, 0f), .60f, softCol, .78f, .48f);
        }
        else
        {
            // 1段目・2段目：完全水平の横薙ぎ払い（装備属性の鋭い細軌跡を重ねる）
            bool rev = step == 2;
            Quaternion etfxRot = look * Quaternion.Euler(90f, rev ? 180f : 0f, rev ? -10f : 10f);
            Quaternion namuRot = look * Quaternion.Euler(0f, rev ? 180f : 0f, rev ? -10f : 10f);
            GameObject namu = rev ? self.catalog.namuLightSlash2 : self.catalog.namuLightSlash1;
            if (namu != null)
                Fx.PlayTinted(namu, center, namuRot, .56f, softCol, .62f, .42f);
            if (self.catalog.lightSlash != null)
                Fx.PlayTinted(self.catalog.lightSlash, center, etfxRot, .52f, softCol, .76f, .42f);
            if (self.catalog.cfxrSwordThinSpiralPlain != null)
                Fx.PlayTinted(self.catalog.cfxrSwordThinSpiralPlain, pos + Vector3.up * 1.02f, look * Quaternion.Euler(0f, rev ? 180f : 0f, rev ? -8f : 8f), .58f, softCol, .86f, .40f);
        }
    }

    // 属性強攻撃・分岐フィニッシュ（既存アセット多層斬撃 × Tripo 3D属性造形・テーマカラー100%厳守）
    public static void PlayElementSlashFx(Vector3 pos, Vector3 forward, Element element, bool branch)
    {
        var self = Instance;
        if (self == null) return;
        Color elemCol = ElementUtil.GetColor(element);
        float rollDeg = branch ? -8f : -16f;
        CustomCombatVfx.SpawnCrescentWave(pos, forward, elemCol, branch ? 2.75f : 2.25f, rollDeg, branch ? 2.3f : 1.8f, .27f);
        if (self.catalog == null) return;
        int idx = (int)element;
        Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
        Vector3 slashPos = pos + Vector3.up * 1.05f + forward * .75f;
        Vector3 impactPt = pos + forward * (branch ? 2.55f : 2.05f);

        // 1) 氷専用の横水飛沫斬撃
        if (self.catalog.namuElementSlash != null && idx < self.catalog.namuElementSlash.Length && self.catalog.namuElementSlash[idx] != null)
            Fx.Play(self.catalog.namuElementSlash[idx], slashPos, look * Quaternion.Euler(0f, 0f, rollDeg), branch ? .78f : .64f, .55f);

        // 2) Cartoon FX Remaster 水平360°螺旋剣軌跡（炎/氷は純正色、雷は紫染め、風はエメラルド染め）
        if (self.catalog.cfxrSwordSpiral != null && idx < self.catalog.cfxrSwordSpiral.Length && self.catalog.cfxrSwordSpiral[idx] != null)
        {
            Quaternion spiralRot = look * Quaternion.Euler(0f, 0f, rollDeg);
            float sc = branch ? .90f : .74f;
            if (element == Element.Lightning || element == Element.Wind)
                Fx.PlayTinted(self.catalog.cfxrSwordSpiral[idx], pos + Vector3.up * 1.0f, spiralRot, sc, elemCol, .96f, .62f);
            else
                Fx.Play(self.catalog.cfxrSwordSpiral[idx], pos + Vector3.up * 1.0f, spiralRot, sc, .62f);
        }

        // 3) Epic Toon FX 属性斬撃＋属性剣波（4属性純正カラー）
        if (self.catalog.elementSlash != null && idx < self.catalog.elementSlash.Length && self.catalog.elementSlash[idx] != null)
        {
            Quaternion etfxRot = look * Quaternion.Euler(branch ? 90f : 76f, 0f, rollDeg);
            Fx.Play(self.catalog.elementSlash[idx], slashPos, etfxRot, branch ? .74f : .60f, .55f);
        }
        if (self.catalog.elementSwordWave != null && idx < self.catalog.elementSwordWave.Length && self.catalog.elementSwordWave[idx] != null)
            Fx.Play(self.catalog.elementSwordWave[idx], slashPos + forward * .35f, look, branch ? .78f : .56f, .58f);

        // 4) Tripo 3D立体属性エフェクト造形（原神・リリンク着想の空間演出）
        SpawnTripoElementSignature(impactPt, element, branch ? .92f : .58f, branch);

        // 分岐フィニッシュ時は属性魔法陣＋クリーンなノヴァリングを地面へ添える
        if (branch)
        {
            if (self.catalog.elementNova != null && idx < self.catalog.elementNova.Length && self.catalog.elementNova[idx] != null)
                Fx.Play(self.catalog.elementNova[idx], impactPt + Vector3.up * .25f, Quaternion.identity, .68f, .72f);
            PlayElementMagicCircle(self.catalog, impactPt, element, .62f, .72f);
        }

        if (self.catalog.elementSwingSfx != null && idx < self.catalog.elementSwingSfx.Length && self.catalog.elementSwingSfx[idx] != null)
            self.audioSource.PlayOneShot(self.catalog.elementSwingSfx[idx], self.soundVolume * (branch ? .88f : .68f));
    }

    // 属性別のTripo 3D立体造形スポーン（強攻撃・派生・カウンター・反応から共通利用）
    public static void SpawnTripoElementSignature(Vector3 pos, Element element, float scale, bool intense)
    {
        switch (element)
        {
            case Element.Fire:
                CustomCombatVfx.SpawnFirePillar(pos, scale, intense ? .88f : .66f);
                break;
            case Element.Ice:
                CustomCombatVfx.SpawnIceSpire(pos, scale * .95f, intense ? .94f : .72f, intense);
                break;
            case Element.Lightning:
                CustomCombatVfx.SpawnThunderLance(pos, scale * .92f, intense ? .74f : .58f, 16f);
                break;
            case Element.Wind:
                CustomCombatVfx.SpawnWindCyclone(pos, scale * 1.05f, intense ? .92f : .70f, intense ? 2 : 1);
                break;
        }
    }

    static void PlayElementMagicCircle(BattleVfxAudioCatalog cat, Vector3 pos, Element element, float scale, float duration)
    {
        if (cat == null || cat.elementMagicCircle == null) return;
        int idx = (int)element;
        if (idx >= cat.elementMagicCircle.Length || cat.elementMagicCircle[idx] == null) return;
        Color col = ElementUtil.GetColor(element);
        Vector3 ground = pos;
        if (ArenaGeometry.SampleMeadowFloor(pos, out var floor)) ground.y = floor.point.y + .14f;
        else ground.y += .14f;
        Fx.PlayTinted(cat.elementMagicCircle[idx], ground, Quaternion.identity, scale * .72f, col, .95f, duration);
    }

    // 炎ULT専用：4本のTripo紅蓮火柱が包囲噴出＋立体紅蓮魔法陣＋螺旋火炎斬撃＋火の粉雨
    public static void FireUltImpact(Vector3 position, Vector3 forward)
    {
        var self = Instance;
        Color fireCol = ElementUtil.GetColor(Element.Fire);
        Vector3 dir = forward.sqrMagnitude > .01f ? forward.normalized : Vector3.forward;
        Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
        // 4) 炎ULTは純紅蓮の3D火柱＋立体魔法陣＋螺旋火炎で視界とテーマカラーを完全維持
        if (self != null && self.catalog != null)
        {
            if (self.catalog.elementSwordSpin != null && self.catalog.elementSwordSpin[0] != null)
                Fx.Play(self.catalog.elementSwordSpin[0], position + Vector3.up * 1.05f, look, 1.30f, .88f);
            if (self.catalog.elementSwordWave != null && self.catalog.elementSwordWave[0] != null)
                Fx.Play(self.catalog.elementSwordWave[0], position + Vector3.up * 1.0f + dir * 1.2f, look, 1.20f, .75f);
            if (self.catalog.elementNova != null && self.catalog.elementNova[0] != null)
                Fx.Play(self.catalog.elementNova[0], position + Vector3.up * .45f, Quaternion.identity, 1.25f, 1.05f);
            if (self.catalog.elementSoulGhost != null && self.catalog.elementSoulGhost[0] != null)
                Fx.Play(self.catalog.elementSoulGhost[0], position + Vector3.up * 1.1f, Quaternion.identity, 1.25f, 1.35f);
            if (self.catalog.cfxrSparksRain != null)
                Fx.PlayTinted(self.catalog.cfxrSparksRain, position + Vector3.up * 1.6f, Quaternion.identity, 1.15f, fireCol, .95f, 1.25f);
        }

        // 4方向へ噴き上がるTripo紅蓮火柱＋中央の立体紅蓮魔法陣（視界中央は開けて敵を視認可能）
        CustomCombatVfx.SpawnArcaneSigil(position, fireCol, 1.65f, 1.10f, false, default, 125f);
        for (int i = 0; i < 4; i++)
        {
            float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 ringPos = position + (Quaternion.Euler(0f, i * 90f + 45f, 0f) * dir) * 3.6f;
            CustomCombatVfx.SpawnFirePillar(ringPos, 1.12f, 1.05f);
        }
        CustomCombatVfx.SpawnShockwaveDome(position, fireCol, 6.0f, .46f);
        CombatPulse.Create(position + Vector3.up * .25f, fireCol, 7.0f, .44f);
    }

    // コンボ〆の特殊属性切替攻撃「シフトスラッシュ！」（3D立体魔法陣＋回転属性斬り・リリンク風）
    public static void ShiftSlashImpact(Vector3 position, Vector3 forward, Element newElement)
    {
        var self = Instance;
        Color col = ElementUtil.GetColor(newElement);
        int idx = (int)newElement;

        if (self != null)
        {
            self.flashColor = Color.Lerp(col, Color.white, .35f);
            self.flashAlpha = Mathf.Max(self.flashAlpha, .15f);

            if (self.catalog != null)
            {
                Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
                if (self.catalog.cfxrSwordSpiral != null && idx < self.catalog.cfxrSwordSpiral.Length && self.catalog.cfxrSwordSpiral[idx] != null)
                {
                    if (newElement == Element.Lightning || newElement == Element.Wind)
                        Fx.PlayTinted(self.catalog.cfxrSwordSpiral[idx], position + Vector3.up * 1.0f, look, .98f, col, .96f, .68f);
                    else
                        Fx.Play(self.catalog.cfxrSwordSpiral[idx], position + Vector3.up * 1.0f, look, .98f, .68f);
                }
                if (self.catalog.elementShiftWhirlwind != null && idx < self.catalog.elementShiftWhirlwind.Length && self.catalog.elementShiftWhirlwind[idx] != null)
                    Fx.Play(self.catalog.elementShiftWhirlwind[idx], position + Vector3.up * 1.0f, look, 1.02f, .70f);
                if (self.catalog.elementSwordSpin != null && idx < self.catalog.elementSwordSpin.Length && self.catalog.elementSwordSpin[idx] != null)
                    Fx.Play(self.catalog.elementSwordSpin[idx], position + Vector3.up * 1.02f, look, .86f, .65f);
                if (self.catalog.elementNova != null && idx < self.catalog.elementNova.Length && self.catalog.elementNova[idx] != null)
                    Fx.Play(self.catalog.elementNova[idx], position + Vector3.up * .25f, Quaternion.identity, .84f, .75f);
                PlayElementMagicCircle(self.catalog, position, newElement, .85f, .75f);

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

        CustomCombatVfx.SpawnArcaneSigil(position, col, 1.25f, .78f, false, default, 230f);
        CombatPulse.Create(position + Vector3.up * .35f, col, 3.8f, .32f);
        CustomCombatVfx.SpawnCrescentWave(position, forward, col, 2.85f, 6f, 2.4f, .30f);
        if (self != null && self.cachedPlayer != null)
            CustomCombatVfx.SpawnCharacterAfterimage(self.cachedPlayer.transform, col, .55f);
        DamagePopup.SpawnText(position + Vector3.up * 2.25f,
            UiLanguage.Pick("特殊切替斬り！", "SHIFT SLASH!"),
            Color.Lerp(col, Color.white, .32f), true);
    }

    // 属性反応発動時（2色共鳴3D魔法陣＋属性ゴースト＋クリーンなノヴァ＋十字斬り火花・リリンク/スタレ風）
    public static void ReactionImpact(Vector3 position, Element opener, Element finisher, bool focusedBonus, bool wardBroken)
    {
        var self = Instance;
        int idx = (int)finisher;
        Color col = ElementUtil.GetColor(finisher);
        // 2色共鳴の3D立体魔法陣（起点属性の外輪 × 発動属性の逆回転内輪）
        CustomCombatVfx.SpawnDualReactionSigil(position, opener, finisher, focusedBonus ? 1.18f : 1.0f);

        if (self != null)
        {
            self.flashColor = Color.Lerp(col, Color.white, .35f);
            self.flashAlpha = Mathf.Max(self.flashAlpha, wardBroken ? .18f : .12f);

            if (self.catalog != null)
            {
                // 属性ゴースト（魂）がふわっと舞い上がる演出
                if (self.catalog.elementSoulGhost != null && idx < self.catalog.elementSoulGhost.Length && self.catalog.elementSoulGhost[idx] != null)
                    Fx.Play(self.catalog.elementSoulGhost[idx], position + Vector3.up * .95f, Quaternion.identity, focusedBonus ? 1.05f : .90f, 1.25f);
                if (self.catalog.elementReactionBurst != null && idx < self.catalog.elementReactionBurst.Length && self.catalog.elementReactionBurst[idx] != null)
                    Fx.Play(self.catalog.elementReactionBurst[idx], position + Vector3.up * .85f, Quaternion.identity, focusedBonus ? .95f : .78f, 1.05f);
                if (self.catalog.elementSwordHitCrit != null && idx < self.catalog.elementSwordHitCrit.Length && self.catalog.elementSwordHitCrit[idx] != null)
                    Fx.Play(self.catalog.elementSwordHitCrit[idx], position + Vector3.up * 1.1f, Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity, .78f, .60f);
                if (self.catalog.cfxrSwordCrossHit != null && idx < self.catalog.cfxrSwordCrossHit.Length && self.catalog.cfxrSwordCrossHit[idx] != null)
                {
                    if (finisher == Element.Lightning)
                        Fx.PlayTinted(self.catalog.cfxrSwordCrossHit[idx], position + Vector3.up * 1.05f, Quaternion.identity, .85f, col, .95f, .65f);
                    else
                        Fx.Play(self.catalog.cfxrSwordCrossHit[idx], position + Vector3.up * 1.05f, Quaternion.identity, .85f, .65f);
                }

                if (self.catalog.elementReactionSfx != null && idx < self.catalog.elementReactionSfx.Length && self.catalog.elementReactionSfx[idx] != null)
                    self.audioSource.PlayOneShot(self.catalog.elementReactionSfx[idx], self.soundVolume * 1.0f);
                if (wardBroken)
                {
                    if (self.catalog.wardBreakBurst != null)
                        Fx.Play(self.catalog.wardBreakBurst, position + Vector3.up * 1.05f, Quaternion.identity, .95f, .95f);
                    if (self.catalog.cfxrFallingStars != null)
                        Fx.PlayTinted(self.catalog.cfxrFallingStars, position + Vector3.up * 1.2f, Quaternion.identity, .90f, col, .75f, 1.10f);
                    if (self.catalog.wardBreakSparkleSfx != null)
                        self.audioSource.PlayOneShot(self.catalog.wardBreakSparkleSfx, self.soundVolume * 1.0f);
                    if (self.catalog.wardBreakSharpSfx != null)
                        self.audioSource.PlayOneShot(self.catalog.wardBreakSharpSfx, self.soundVolume * .9f);
                }
            }

            self.audioSource.PlayOneShot(self.reactionBurst, self.soundVolume * (wardBroken ? 1.15f : 1.0f));
            if (wardBroken) self.audioSource.PlayOneShot(self.wardShatterClip, self.soundVolume * 1.05f);
            CameraFollow.Punch(wardBroken ? 3.2f : 2.2f, .24f);
            CameraFollow.Shake(wardBroken ? .28f : .18f, .16f);
            Rumble.Play(.24f, wardBroken ? .78f : .56f, .16f);
        }

        StatusCutIn.ShowReaction(opener, finisher, focusedBonus, wardBroken);
        HUD.PushFeed(wardBroken ? "WARD BREAK" : "REACTION",
            ElementReactions.Name(opener, finisher),
            wardBroken ? new Color(1f, .86f, .32f) : ElementUtil.GetColor(finisher));
        if (wardBroken)
        {
            CustomCombatVfx.SpawnArcaneSigil(position + Vector3.up * 1.2f, new Color(1f, .88f, .36f), 1.35f, .88f, true, default, 240f);
            CombatPulse.Create(position + Vector3.up * .75f, new Color(1f, .86f, .32f), 3.2f, .36f);
            DamagePopup.SpawnText(position + Vector3.up * 2.45f, UiLanguage.Pick("結界破壊！", "WARD BREAK!"), new Color(1f, .90f, .35f), true);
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
        var ground = CombatPulse.Create(position, self.justDodgeColor, 3.2f, .48f);
        if (ground != null) ground.name = "Just Dodge Ground Ring";
        if (self.cachedPlayer == null) self.cachedPlayer = FindFirstObjectByType<PlayerCombat>();
        if (self.cachedPlayer != null)
            CustomCombatVfx.SpawnCharacterAfterimage(self.cachedPlayer.transform, self.justDodgeColor, .65f);
        var halo = CombatPulse.Create(position + Vector3.up, Color.white, 1.55f, .34f);
        if (halo != null)
        {
            halo.name = "Just Dodge Halo";
            halo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
        Color elemDodgeCol = Color.Lerp(ElementUtil.GetColor(element), Color.white, .22f);
        CustomCombatVfx.SpawnArcaneSigil(position + Vector3.up * 1.05f, elemDodgeCol, 1.05f, .64f, true, default, 280f);
        if (self.catalog != null)
        {
            int idx = (int)element;
            if (self.catalog.cfxrJustDodgeGlow != null)
                Fx.PlayTinted(self.catalog.cfxrJustDodgeGlow, position + Vector3.up * 1.0f, Quaternion.identity, .90f, elemDodgeCol, .70f, .65f);
            if (self.catalog.elementNova != null && idx < self.catalog.elementNova.Length && self.catalog.elementNova[idx] != null)
                Fx.Play(self.catalog.elementNova[idx], position + Vector3.up * .35f, Quaternion.identity, .78f, .70f);
            if (self.catalog.shiftSlashFlashSfx != null)
                self.audioSource.PlayOneShot(self.catalog.shiftSlashFlashSfx, self.soundVolume * .92f);
        }
        self.audioSource.PlayOneShot(self.shiftChimeClip, self.soundVolume * .95f);
        CameraFollow.Punch(3.8f, .34f);
        Rumble.Play(.25f, .52f, .16f);

        DamagePopup.SpawnText(position + Vector3.up * 2.15f,
            UiLanguage.Pick("ジャスト回避！", "PERFECT DODGE!"),
            Color.Lerp(elemDodgeCol, Color.white, .28f), true);
        StatusCutIn.ShowStatus("PERFECT DODGE", "ジャスト回避！", "PERFECT DODGE!",
            "今だ！攻撃 [□ / △] でカウンター反撃！",
            "Strike now [□ / △] for Counter Slash!", element, 2);
        HUD.PushFeed("DODGE", UiLanguage.Pick("ジャスト回避！", "PERFECT DODGE!"), self.justDodgeColor);
    }

    // ジャスト回避直後の高速反撃「カウンター反撃！」演出（ZZZパリィ反撃着想：立体紋章＋属性造形＋星屑火花）
    public static void CounterSlashImpact(Vector3 position, Vector3 forward, Element element)
    {
        var self = Instance;
        Color elemCol = ElementUtil.GetColor(element);
        Color col = Color.Lerp(elemCol, Color.white, .16f);
        int idx = (int)element;

        if (self != null)
        {
            self.flashColor = Color.Lerp(elemCol, Color.white, .45f);
            self.flashAlpha = Mathf.Max(self.flashAlpha, .22f);
            if (self.catalog != null)
            {
                Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
                if (self.catalog.cfxrSwordSpiral != null && idx < self.catalog.cfxrSwordSpiral.Length && self.catalog.cfxrSwordSpiral[idx] != null)
                {
                    if (element == Element.Lightning || element == Element.Wind)
                        Fx.PlayTinted(self.catalog.cfxrSwordSpiral[idx], position + Vector3.up * 1.0f, look, 1.10f, elemCol, .96f, .72f);
                    else
                        Fx.Play(self.catalog.cfxrSwordSpiral[idx], position + Vector3.up * 1.0f, look, 1.10f, .72f);
                }
                if (self.catalog.elementShiftWhirlwind != null && idx < self.catalog.elementShiftWhirlwind.Length && self.catalog.elementShiftWhirlwind[idx] != null)
                    Fx.Play(self.catalog.elementShiftWhirlwind[idx], position + Vector3.up * 1.0f, look, 1.12f, .75f);
                if (self.catalog.elementSwordSpin != null && idx < self.catalog.elementSwordSpin.Length && self.catalog.elementSwordSpin[idx] != null)
                    Fx.Play(self.catalog.elementSwordSpin[idx], position + Vector3.up * 1.05f, look, .95f, .68f);
                if (self.catalog.elementSoulGhost != null && idx < self.catalog.elementSoulGhost.Length && self.catalog.elementSoulGhost[idx] != null)
                    Fx.Play(self.catalog.elementSoulGhost[idx], position + Vector3.up * 1.05f + forward * .8f, Quaternion.identity, 1.0f, 1.20f);
                if (self.catalog.cfxrFallingStars != null)
                    Fx.PlayTinted(self.catalog.cfxrFallingStars, position + Vector3.up * 1.2f, Quaternion.identity, .82f, elemCol, .88f, .90f);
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

        CustomCombatVfx.SpawnArcaneSigil(position, elemCol, 1.35f, .82f, false, default, -260f);
        SpawnTripoElementSignature(position + forward * 2.2f, element, .96f, true);
        CombatPulse.Create(position + Vector3.up * .35f, elemCol, 4.2f, .34f);
        CustomCombatVfx.SpawnCrescentWave(position, forward, elemCol, 3.0f, 10f, 2.6f, .30f);
        CustomCombatVfx.SpawnCrescentWave(position, forward, Color.white, 2.6f, -10f, 2.3f, .26f);
        CustomCombatVfx.SpawnShatterShards(position, col, 10, 4.0f);
        DamagePopup.SpawnText(position + Vector3.up * 2.35f,
            UiLanguage.Pick("カウンター反撃！", "COUNTER SLASH!"),
            Color.Lerp(elemCol, Color.white, .32f), true);
    }

    public static void Special(PlayerCombat caster, Element element, Vector3 position)
    {
        var self = Instance;
        if (self == null) return;
        self.ultimateCaster = caster;
        self.ultimateColor = ElementUtil.GetColor(element);
        if (!self.cutIn) self.cutIn = UltimateCutIn.Create(self.transform);
        self.cutIn.transform.parent.gameObject.SetActive(true);
        self.cutIn.DrawFrame(element, self.ultimateColor, 0f);
        // 必殺技発動構えの足元に属性3D立体魔法陣＆魔方陣パーティクルを展開
        CustomCombatVfx.SpawnArcaneSigil(position, self.ultimateColor, 1.50f, 1.05f, false, default, 140f);
        PlayElementMagicCircle(self.catalog, position, element, 1.05f, 1.05f);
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

    public static void StrikeImpact(Vector3 position, Element? element, bool accent, float scale, GameObject fallback, Element? displayElement = null)
    {
        var self = Instance;
        if (self == null) return;
        Element visualElem = element ?? displayElement ?? Element.Fire;
        Color col = ElementUtil.GetColor(visualElem);
        int idx = (int)visualElem;
        GameObject prefab = null;

        if (accent && element.HasValue && self.catalog != null && self.catalog.elementSwordHitCrit != null && idx < self.catalog.elementSwordHitCrit.Length)
            prefab = self.catalog.elementSwordHitCrit[idx];
        if (prefab == null && self.catalog != null && self.catalog.elementHitMagic != null && idx < self.catalog.elementHitMagic.Length)
            prefab = self.catalog.elementHitMagic[idx];
        if (prefab == null) prefab = self.strikeEffects[idx];
        if (prefab == null) prefab = fallback;

        Quaternion facing = Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
        float safeScale = Mathf.Clamp(scale, .35f, .95f);
        Fx.Play(prefab, position, facing, safeScale * (element.HasValue ? .52f : .42f), .55f);
        if (accent)
        {
            Color burstCol = element.HasValue ? col : Color.Lerp(col, Color.white, .25f);
            CustomCombatVfx.SpawnAnimeImpactBurst(position, burstCol, Mathf.Clamp(safeScale * 1.15f, .85f, 1.35f));
            if (self.catalog != null && self.catalog.cfxrSwordCrossHit != null && element.HasValue)
            {
                if (idx < self.catalog.cfxrSwordCrossHit.Length && self.catalog.cfxrSwordCrossHit[idx] != null)
                {
                    if (element.Value == Element.Lightning)
                        Fx.PlayTinted(self.catalog.cfxrSwordCrossHit[idx], position, facing, .74f, col, .95f, .52f);
                    else
                        Fx.Play(self.catalog.cfxrSwordCrossHit[idx], position, facing, .74f, .52f);
                }
            }
        }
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
        float scale = 1f;
        if (ultimateCaster && ultimateCaster.IsUltimateWindup)
        {
            // 雷ULT後半の瞬間移動・範囲斬撃カットインは高速モーションブラーを活かすため 0.78x でキレ良く進行
            scale = (ultimateCaster.UltimateElement == Element.Lightning && ultimateCaster.UltimateWindupProgress > .24f) ? .78f : .20f;
        }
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

        // 低HPスリル演出（HP 35% 以下で心拍リズムの赤ビネット）
        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerCombat>();
        float crisisA = 0f;
        if (cachedPlayer != null && !cachedPlayer.IsDead && GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Playing)
        {
            float ratio = cachedPlayer.Hp / Mathf.Max(1f, cachedPlayer.maxHp);
            if (ratio <= .35f)
            {
                float severity = Mathf.InverseLerp(.35f, .10f, ratio);
                float pulse = .45f + .55f * Mathf.Pow(.5f + .5f * Mathf.Sin(Time.unscaledTime * (5.2f + severity * 3.5f)), 2f);
                crisisA = (.14f + severity * .22f) * pulse;
            }
        }
        Color cc = new Color(.92f, .08f, .12f, crisisA);
        if (crisisEdgeL != null) crisisEdgeL.color = crisisEdgeR.color = crisisEdgeT.color = crisisEdgeB.color = cc;
    }

    void LateUpdate()
    {
        if (!cutIn || !cutIn.transform.parent.gameObject.activeSelf) return;
        if (ultimateCaster && ultimateCaster.IsUltimateWindup)
        {
            cutIn.DrawFrame(ultimateCaster.UltimateElement, ultimateColor, ultimateCaster.UltimateWindupProgress);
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
