using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// タイトル画面・出撃準備画面の共通3D背景、主人公ポーズ、魔剣の2属性発光、天候変化を制御する
[DefaultExecutionOrder(-20)]
public sealed class TitleShowcaseStage : MonoBehaviour
{
    public static TitleShowcaseStage Instance { get; private set; }

    [Header("Camera Framing")]
    public Camera stageCamera;
    public Vector3 titleCamPos = new Vector3(.12f, 1.38f, -5.65f);
    public Vector3 titleCamEuler = new Vector3(3.2f, -3.5f, 0f);
    public float titleFov = 33f;

    public Vector3 lobbyCamPos = new Vector3(.18f, 1.18f, -5.55f);
    public Vector3 lobbyCamEuler = new Vector3(3.0f, 0f, 0f);
    public float lobbyFov = 34f;

    [Header("Hero & Lighting")]
    public Transform heroRoot;
    public Vector3 titleHeroPos = new Vector3(.92f, .02f, -2.55f);
    public float titleHeroYaw = 189f;
    public Vector3 lobbyHeroPos = new Vector3(-.42f, .02f, -2.65f);
    public float lobbyHeroYaw = 166f;

    public Light sunLight;
    public Light fillLight;
    public Light rimLight;
    public Light swordBurstLight;

    [Header("Sword Renderers")]
    public Transform swordRoot;
    public Transform swordTip;
    public AstellNativePose authoredPose;
    public ParticleSystem ambientMotes;
    public ParticleSystem swordBurstParticles;

    [Header("Swaying Props")]
    public List<Transform> swayingFoliage = new List<Transform>();

    bool inLobby;
    bool inPrepZoom;
    BattleStage activeStage = BattleStage.Meadow;
    Element primaryElement = Element.Fire;
    Element secondaryElement = Element.Wind;

    float lobbyBlend;
    float prepBlend;
    float stormBlend;
    float flashTimer;
    float swordRecoil;
    Color flashColor = new Color(1f, .6f, .25f);

    Material runtimeSky;
    Texture2D runtimeGlowTex;
    Material runtimeMoteMat;
    Material runtimeBurstMat;
    VolumeProfile runtimeProfile;
    Animator heroAnimator;
    Transform spineBone, chestBone, neckBone, headBone;
    Transform rightUpperArm, rightLowerArm, rightHand;
    Transform leftUpperArm, leftLowerArm;
    readonly List<Quaternion> foliageBaseRot = new List<Quaternion>();

    // 空と環境光のパレット（草原遺構 vs 雷嵐の城塞）
    static readonly Color MeadowZenith = new Color(.14f, .44f, .82f);
    static readonly Color MeadowHorizon = new Color(.70f, .86f, .95f);
    static readonly Color MeadowCloud = new Color(.99f, .98f, .94f);
    static readonly Color MeadowFog = new Color(.68f, .84f, .92f);
    static readonly Color MeadowSun = new Color(1f, .95f, .84f);

    static readonly Color StormZenith = new Color(.11f, .12f, .32f);
    static readonly Color StormHorizon = new Color(.28f, .26f, .48f);
    static readonly Color StormCloud = new Color(.46f, .40f, .64f);
    static readonly Color StormFog = new Color(.22f, .24f, .40f);
    static readonly Color StormSun = new Color(.74f, .82f, 1f);

    void Awake()
    {
        Instance = this;
        // 左に主人公・右にモード/編成UIを収め、剣先が左上ヘッダーへ被らない絶妙なカメラ構図
        lobbyCamPos = new Vector3(.18f, 1.16f, -6.08f);
        lobbyCamEuler = new Vector3(3.2f, 0f, 0f);
        lobbyFov = 35f;
        lobbyHeroPos = new Vector3(-.50f, -.04f, -2.55f);
        lobbyHeroYaw = 166f;
    }

    void Start()
    {
        if (stageCamera == null) stageCamera = Camera.main;

        var skyShader = Shader.Find("Prototype/Soft Day Sky");
        if (skyShader != null)
        {
            runtimeSky = new Material(skyShader);
            runtimeSky.SetFloat("_CloudCoverage", .50f);
            runtimeSky.SetFloat("_CloudSpeed", 5.2f);
            runtimeSky.SetVector("_SunDirection", new Vector4(-.42f, .58f, .68f, 0f));
            RenderSettings.skybox = runtimeSky;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .0045f;
        RenderSettings.ambientMode = AmbientMode.Trilight;

        var volume = gameObject.GetComponent<Volume>();
        if (volume == null) volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 5f;
        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = runtimeProfile;
        var bloom = runtimeProfile.Add<UnityEngine.Rendering.Universal.Bloom>();
        bloom.intensity.Override(.32f);
        bloom.threshold.Override(1.05f);
        var colorAdj = runtimeProfile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>();
        colorAdj.contrast.Override(7f);
        colorAdj.saturation.Override(6f);

        SetupHeroRig();
        ApplyAuthoredPose();
        SetupSoftParticleTextures();

        foliageBaseRot.Clear();
        for (int i = 0; i < swayingFoliage.Count; i++)
            foliageBaseRot.Add(swayingFoliage[i] != null ? swayingFoliage[i].localRotation : Quaternion.identity);

        ApplyLoadoutVisuals(BattleLoadout.Primary, BattleLoadout.Secondary, false);
        ApplyAtmosphereImmediate(0f);
        UpdateCameraAndHero(0f, true);
    }

    void SetupHeroRig()
    {
        if (heroRoot == null) return;

        heroAnimator = heroRoot.GetComponentInChildren<Animator>();
        if (heroAnimator != null)
        {
            heroAnimator.applyRootMotion = false;
            heroAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            heroAnimator.speed = .62f;
            if (heroAnimator.isHuman)
            {
                spineBone = heroAnimator.GetBoneTransform(HumanBodyBones.Spine);
                chestBone = heroAnimator.GetBoneTransform(HumanBodyBones.Chest);
                neckBone = heroAnimator.GetBoneTransform(HumanBodyBones.Neck);
                headBone = heroAnimator.GetBoneTransform(HumanBodyBones.Head);
                rightUpperArm = heroAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightLowerArm = heroAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightHand = heroAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                leftUpperArm = heroAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                leftLowerArm = heroAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            }
        }

    }

    void ApplyAuthoredPose()
    {
        if (!authoredPose || !heroAnimator) return;
        var joints = authoredPose.Bind(heroAnimator.transform);
        if (joints == null)
        {
            Debug.LogWarning("Astell showcase pose does not match the character rig.", this);
            authoredPose = null;
            return;
        }
        heroAnimator.enabled = false;
        var model = heroAnimator.transform;
        var offset = model.localPosition;
        offset.y = 0f;
        model.localPosition = offset;
        authoredPose.Apply(joints, 0f);
        // Ground the posed shoe geometry, not the lowest moving bone or the weapon.
        float sole = float.PositiveInfinity;
        var shoeMesh = new Mesh();
        foreach (var renderer in heroRoot.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!renderer.name.StartsWith("shoes_", System.StringComparison.OrdinalIgnoreCase)) continue;
            renderer.BakeMesh(shoeMesh);
            foreach (Vector3 v in shoeMesh.vertices)
                sole = Mathf.Min(sole, renderer.transform.TransformPoint(v).y);
        }
        Destroy(shoeMesh);
        if (!float.IsInfinity(sole)) model.position += Vector3.up * (heroRoot.position.y - sole + .005f);
    }

    void SetupSoftParticleTextures()
    {
        const int size = 64;
        runtimeGlowTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        float center = (size - 1) * .5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float d2 = dx * dx + dy * dy;
                float a = Mathf.Clamp01(Mathf.Exp(-d2 * 4.2f) - .02f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        runtimeGlowTex.SetPixels(pixels);
        runtimeGlowTex.Apply();

        runtimeMoteMat = CreateSoftParticleMat(runtimeGlowTex);
        runtimeBurstMat = CreateSoftParticleMat(runtimeGlowTex);
        if (ambientMotes != null)
            ambientMotes.GetComponent<ParticleSystemRenderer>().sharedMaterial = runtimeMoteMat;
        if (swordBurstParticles != null)
            swordBurstParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial = runtimeBurstMat;
    }

    static Material CreateSoftParticleMat(Texture2D tex)
    {
        Shader sh = Shader.Find("Sprites/Default");
        var mat = new Material(sh);
        mat.mainTexture = tex;
        return mat;
    }

    public void SetLobbyMode(bool lobbyOpen, BattleStage stage)
    {
        inLobby = lobbyOpen;
        if (!lobbyOpen) inPrepZoom = false;
        activeStage = stage;
    }

    public void SetPrepMode(bool prepOpen)
    {
        inPrepZoom = prepOpen;
    }

    public void SetStageAtmosphere(BattleStage stage)
    {
        activeStage = stage;
    }

    public void TriggerTitleCrestPulse()
    {
        flashColor = new Color(.72f, 1f, .88f);
        flashTimer = 1f;
        swordRecoil = .85f;
        EmitSwordParticles(flashColor, 18);
    }

    public void ApplyLoadoutVisuals(Element first, Element second, bool triggerFlash, Element flashedElement = Element.Fire)
    {
        primaryElement = first;
        secondaryElement = second;
        if (heroRoot)
        {
            var preview = triggerFlash ? flashedElement : first;
            heroRoot.GetComponentInChildren<AstellWardrobe>(true)?.SetElement(preview);
            heroRoot.GetComponentInChildren<AstellSwordGrip>(true)?.SetPresentationElement(preview);
        }


        if (triggerFlash)
        {
            flashColor = ElementUtil.GetColor(flashedElement);
            flashTimer = 1f;
            swordRecoil = 1f;
            EmitSwordParticles(flashColor, 22);
        }
    }

    void EmitSwordParticles(Color tint, int count)
    {
        if (swordBurstParticles == null) return;
        var main = swordBurstParticles.main;
        main.startColor = new ParticleSystem.MinMaxGradient(
            Color.Lerp(tint, Color.white, .35f),
            tint);
        swordBurstParticles.Emit(count);
    }


    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        float t = Time.unscaledTime;

        float targetLobby = inLobby ? 1f : 0f;
        lobbyBlend = Mathf.Lerp(lobbyBlend, targetLobby, 1f - Mathf.Exp(-7.5f * dt));

        float targetPrep = (inLobby && inPrepZoom) ? 1f : 0f;
        prepBlend = Mathf.Lerp(prepBlend, targetPrep, 1f - Mathf.Exp(-6.5f * dt));

        float targetStorm = (inLobby && activeStage == BattleStage.Storm) ? 1f : 0f;
        stormBlend = Mathf.Lerp(stormBlend, targetStorm, 1f - Mathf.Exp(-4.8f * dt));

        ApplyAtmosphereImmediate(stormBlend);
        UpdateCameraAndHero(t, false);
        UpdateWindAndFoliage(t);
        UpdateSwordFlash(dt, t);
    }

    void LateUpdate()
    {
        if (!authoredPose) PoseHeroWithSword(Time.unscaledTime);
    }

    void ApplyAtmosphereImmediate(float storm)
    {
        if (runtimeSky != null)
        {
            runtimeSky.SetColor("_Zenith", Color.Lerp(MeadowZenith, StormZenith, storm));
            runtimeSky.SetColor("_Horizon", Color.Lerp(MeadowHorizon, StormHorizon, storm));
            runtimeSky.SetColor("_CloudColor", Color.Lerp(MeadowCloud, StormCloud, storm));
            runtimeSky.SetFloat("_CloudCoverage", Mathf.Lerp(.50f, .43f, storm));
        }
        RenderSettings.fogColor = Color.Lerp(MeadowFog, StormFog, storm);
        RenderSettings.ambientSkyColor = Color.Lerp(new Color(.68f, .80f, .93f), new Color(.36f, .42f, .68f), storm);
        RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.64f, .70f, .70f), new Color(.32f, .34f, .48f), storm);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(.36f, .40f, .31f), new Color(.20f, .22f, .30f), storm);

        if (sunLight != null)
        {
            sunLight.color = Color.Lerp(MeadowSun, StormSun, storm);
            sunLight.intensity = Mathf.Lerp(1.12f, 1.02f, storm);
        }
        if (rimLight != null)
        {
            rimLight.color = Color.Lerp(new Color(1f, .90f, .68f), new Color(.52f, .82f, 1f), storm);
            rimLight.intensity = Mathf.Lerp(1.35f, 1.75f, storm);
        }
    }

    void UpdateCameraAndHero(float t, bool instant)
    {
        if (stageCamera != null)
        {
            Vector3 breath = new Vector3(Mathf.Sin(t * .55f) * .016f, Mathf.Cos(t * .42f) * .010f, 0f);
            Vector3 prepCamPos = lobbyCamPos + new Vector3(-.08f, .06f, .42f);
            Vector3 baseLobbyCam = Vector3.Lerp(lobbyCamPos, prepCamPos, prepBlend);
            Vector3 targetPos = Vector3.Lerp(titleCamPos, baseLobbyCam, lobbyBlend) + breath;
            Quaternion targetRot = Quaternion.Slerp(Quaternion.Euler(titleCamEuler), Quaternion.Euler(lobbyCamEuler), lobbyBlend);
            stageCamera.transform.SetPositionAndRotation(targetPos, targetRot);
            stageCamera.fieldOfView = Mathf.Lerp(titleFov, Mathf.Lerp(lobbyFov, lobbyFov - 2.5f, prepBlend), lobbyBlend);
        }

        if (heroRoot != null)
        {
            Vector3 prepHeroPos = lobbyHeroPos + new Vector3(-.14f, 0f, .04f);
            Vector3 baseLobbyHero = Vector3.Lerp(lobbyHeroPos, prepHeroPos, prepBlend);
            Vector3 pos = Vector3.Lerp(titleHeroPos, baseLobbyHero, lobbyBlend);
            float yaw = Mathf.LerpAngle(titleHeroYaw, Mathf.LerpAngle(lobbyHeroYaw, lobbyHeroYaw - 8f, prepBlend), lobbyBlend);
            heroRoot.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }
    }

    void UpdateWindAndFoliage(float t)
    {
        // 石畳の周囲の草花・旗を風になびかせる
        float swayAmp = Mathf.Lerp(2.8f, 4.6f, stormBlend);
        for (int i = 0; i < swayingFoliage.Count; i++)
        {
            Transform tr = swayingFoliage[i];
            if (tr == null) continue;
            float phase = t * 1.65f + tr.position.x * .7f + tr.position.z * .45f;
            float pitch = Mathf.Sin(phase) * swayAmp;
            float roll = Mathf.Cos(phase * .83f) * (swayAmp * .65f);
            tr.localRotation = foliageBaseRot[i] * Quaternion.Euler(pitch, 0f, roll);
        }
    }

    void UpdateSwordFlash(float dt, float t)
    {
        if (flashTimer > 0f)
            flashTimer = Mathf.Max(0f, flashTimer - dt * 1.9f);
        if (swordRecoil > 0f)
            swordRecoil = Mathf.Max(0f, swordRecoil - dt * 3.2f);

        if (swordBurstLight != null)
        {
            Color idleTint = Color.Lerp(ElementUtil.GetColor(primaryElement), ElementUtil.GetColor(secondaryElement), .5f);
            float pulse = .55f + .15f * Mathf.Sin(t * 2.2f);
            swordBurstLight.color = Color.Lerp(idleTint, flashColor, flashTimer);
            swordBurstLight.intensity = pulse + Mathf.Sin(flashTimer * Mathf.PI) * 4.2f;
            if (swordRoot != null)
                swordBurstLight.transform.position = swordRoot.position + Vector3.up * .25f - heroRoot.forward * .18f;
        }
    }

    void PoseHeroWithSword(float t)
    {
        if (heroRoot == null) return;

        float recoilKick = Mathf.Sin(swordRecoil * Mathf.PI);
        float breathe = Mathf.Sin(t * 1.35f);

        // 胸と頭をカメラへ自然な角度で向け、シルエットを立てる
        if (spineBone != null)
            spineBone.localRotation *= Quaternion.Euler(2f, -6f, 0f);
        if (chestBone != null)
            chestBone.localRotation *= Quaternion.Euler(-3f + recoilKick * -3.5f, -8f + recoilKick * 5f, 2f);
        if (neckBone != null)
            neckBone.localRotation *= Quaternion.Euler(2f, 10f, 0f);
        if (headBone != null)
            headBone.localRotation *= Quaternion.Euler(3f + breathe * .8f, 12f, -2f);

        // 左腕：開きすぎを抑えて自然な立ち姿へ整える
        if (leftUpperArm != null)
            leftUpperArm.localRotation *= Quaternion.Euler(4f, 6f, -24f);
        if (leftLowerArm != null)
            leftLowerArm.localRotation *= Quaternion.Euler(8f, -14f, -10f);

        // 右腕：髪の房の外側へ柄と鍔を出し、顔・髪・刀身のシルエットがすべて綺麗に見える角度にする
        if (rightUpperArm != null)
            rightUpperArm.localRotation *= Quaternion.Euler(-22f - recoilKick * 7f, -18f, 28f + recoilKick * 6f);
        if (rightLowerArm != null)
            rightLowerArm.localRotation *= Quaternion.Euler(-26f - recoilKick * 12f, 14f, 16f);

        if (swordRoot != null && rightHand != null)
        {
            Vector3 bladeDir = (
                heroRoot.right * (.58f + recoilKick * .05f) +
                heroRoot.up * (.64f + breathe * .012f + recoilKick * .05f) +
                heroRoot.forward * .28f
            ).normalized;
            // Astell's sword is skinned: pose its root joint, never the renderer.
            if (swordTip != null)
            {
                Vector3 currentAxis = swordTip.position - swordRoot.position;
                if (currentAxis.sqrMagnitude > .00001f)
                    swordRoot.rotation = Quaternion.FromToRotation(currentAxis, bladeDir) * swordRoot.rotation;
                swordRoot.position = rightHand.position + bladeDir * .095f;
            }
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (runtimeSky != null) Destroy(runtimeSky);
        if (runtimeMoteMat != null) Destroy(runtimeMoteMat);
        if (runtimeBurstMat != null) Destroy(runtimeBurstMat);
        if (runtimeGlowTex != null) Destroy(runtimeGlowTex);
        if (runtimeProfile != null)
        {
            foreach (var c in runtimeProfile.components) if (c != null) Destroy(c);
            Destroy(runtimeProfile);
        }
    }
}
