using System.Collections.Generic;
using UnityEngine;

// オープンワールド戦場（草原遺構・雷嵐の城塞）の風揺れ・かがり火・雷晶の鼓動、およびエンドレスモード覚醒演出を制御
public sealed class FieldAtmosphereController : MonoBehaviour
{
    public bool isStormCourt;
    public List<Transform> swayingProps = new List<Transform>();
    public List<Transform> floatingIslands = new List<Transform>();
    public List<Light> accentLights = new List<Light>();
    public List<Renderer> glowingRenderers = new List<Renderer>();

    readonly List<Quaternion> baseSwayRot = new List<Quaternion>();
    readonly List<float> swayAmp = new List<float>();
    readonly List<Vector3> baseIslandPos = new List<Vector3>();
    readonly List<float> baseLightIntensity = new List<float>();
    readonly List<Color> baseEmission = new List<Color>();
    readonly List<MaterialPropertyBlock> propBlocks = new List<MaterialPropertyBlock>();

    Texture2D glowTex;
    Material moteMat;
    ParticleSystem ambientMotes;
    bool endlessActive;
    bool savedRenderState;
    Color savedFogColor;
    float savedFogDensity;

    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    void Start()
    {
        endlessActive = BattleLoadout.IsEndless;

        baseSwayRot.Clear();
        swayAmp.Clear();
        for (int i = 0; i < swayingProps.Count; i++)
        {
            Transform tr = swayingProps[i];
            baseSwayRot.Add(tr != null ? tr.localRotation : Quaternion.identity);
            float amp = tr != null && tr.name.Contains("Banner") ? 2.6f
                      : tr != null && tr.name.Contains("Tree") ? 1.15f
                      : 2.0f;
            swayAmp.Add(amp);
        }

        baseIslandPos.Clear();
        for (int i = 0; i < floatingIslands.Count; i++)
            baseIslandPos.Add(floatingIslands[i] != null ? floatingIslands[i].localPosition : Vector3.zero);

        baseLightIntensity.Clear();
        for (int i = 0; i < accentLights.Count; i++)
            baseLightIntensity.Add(accentLights[i] != null ? accentLights[i].intensity : 1f);

        baseEmission.Clear();
        propBlocks.Clear();
        for (int i = 0; i < glowingRenderers.Count; i++)
        {
            Renderer r = glowingRenderers[i];
            Color em = Color.black;
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionColorId))
                em = r.sharedMaterial.GetColor(EmissionColorId);
            baseEmission.Add(em);
            propBlocks.Add(new MaterialPropertyBlock());
        }

        SpawnAmbientMotes();
        if (endlessActive) ApplyEndlessAtmosphere();
    }

    void ApplyEndlessAtmosphere()
    {
        savedRenderState = true;
        savedFogColor = RenderSettings.fogColor;
        savedFogDensity = RenderSettings.fogDensity;

        if (isStormCourt)
        {
            RenderSettings.fogColor = Color.Lerp(savedFogColor, new Color(.18f, .30f, .52f), .38f);
            RenderSettings.fogDensity = savedFogDensity * 1.12f;
        }
        else
        {
            RenderSettings.fogColor = Color.Lerp(savedFogColor, new Color(.74f, .86f, .92f), .25f);
            RenderSettings.fogDensity = savedFogDensity * .95f;
        }
    }

    void SpawnAmbientMotes()
    {
        const int size = 32;
        glowTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[size * size];
        float c = (size - 1) * .5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float a = Mathf.Clamp01(Mathf.Exp(-(dx * dx + dy * dy) * 4.5f) - .02f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        glowTex.SetPixels(px);
        glowTex.Apply();

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        moteMat = new Material(sh) { name = "Field Ambient Motes" };
        if (moteMat.HasProperty("_BaseMap")) moteMat.SetTexture("_BaseMap", glowTex);
        else moteMat.mainTexture = glowTex;
        if (moteMat.HasProperty("_BaseColor")) moteMat.SetColor("_BaseColor", Color.white);
        if (moteMat.HasProperty("_Surface")) moteMat.SetFloat("_Surface", 1f);
        if (moteMat.HasProperty("_Blend")) moteMat.SetFloat("_Blend", 2f);

        // Runtime-created URP materials do not get the inspector's blend setup.
        // Respect the radial texture's alpha and never write a square into depth.
        moteMat.SetOverrideTag("RenderType", "Transparent");
        moteMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (moteMat.HasProperty("_SrcBlend"))
            moteMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (moteMat.HasProperty("_DstBlend"))
            moteMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        if (moteMat.HasProperty("_ZWrite")) moteMat.SetFloat("_ZWrite", 0f);
        moteMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        var go = new GameObject("Field Ambient Motes");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, 3.2f, 2f);

        ambientMotes = go.AddComponent<ParticleSystem>();
        var main = ambientMotes.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = endlessActive ? 90 : 48;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.18f, endlessActive ? .55f : .35f);
        main.startSize = new ParticleSystem.MinMaxCurve(.09f, endlessActive ? .24f : .18f);

        Color colA = isStormCourt
            ? new Color(.45f, .90f, 1f, .88f)
            : new Color(1f, .95f, .68f, .82f);
        Color colB = isStormCourt
            ? (endlessActive ? new Color(.78f, .52f, 1f, .92f) : new Color(.58f, .76f, 1f, .72f))
            : (endlessActive ? new Color(.48f, 1f, .84f, .90f) : new Color(.66f, .98f, .78f, .75f));
        main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);

        var emission = ambientMotes.emission;
        emission.rateOverTime = endlessActive ? 14f : 7f;

        var shape = ambientMotes.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = isStormCourt ? new Vector3(36f, 7f, 36f) : new Vector3(52f, 8f, 52f);

        var vel = ambientMotes.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-.35f, .25f);
        vel.y = new ParticleSystem.MinMaxCurve(.12f, endlessActive ? .45f : .28f);
        vel.z = new ParticleSystem.MinMaxCurve(-.25f, .25f);

        var colLife = ambientMotes.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.9f, .22f), new GradientAlphaKey(.85f, .78f), new GradientAlphaKey(0f, 1f) });
        colLife.color = grad;

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.maxParticleSize = .032f; // Limit foreground motes near the lens.
        psr.sharedMaterial = moteMat;
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void Update()
    {
        float t = Time.time;
        float windMul = (isStormCourt ? 1.45f : 1.0f) * (endlessActive ? 1.25f : 1.0f);

        for (int i = 0; i < swayingProps.Count; i++)
        {
            Transform tr = swayingProps[i];
            if (tr == null) continue;
            float amp = swayAmp[i] * windMul;
            float phase = t * 1.45f + tr.position.x * .23f + tr.position.z * .19f;
            float pitch = Mathf.Sin(phase) * amp;
            float roll = Mathf.Cos(phase * .78f) * amp * .7f;
            tr.localRotation = baseSwayRot[i] * Quaternion.Euler(pitch, 0f, roll);
        }

        for (int i = 0; i < floatingIslands.Count; i++)
        {
            Transform tr = floatingIslands[i];
            if (tr == null) continue;
            float bob = Mathf.Sin(t * .65f + i * 1.35f) * .45f;
            tr.localPosition = baseIslandPos[i] + Vector3.up * bob;
        }

        float lightBoost = endlessActive ? 1.45f : 1.0f;
        for (int i = 0; i < accentLights.Count; i++)
        {
            Light l = accentLights[i];
            if (l == null) continue;
            float flicker = 1f + Mathf.Sin(t * 6.2f + i * 2.1f) * .08f + Mathf.Sin(t * 11.7f + i * .9f) * .05f;
            l.intensity = baseLightIntensity[i] * lightBoost * flicker;
        }

        float emBoost = endlessActive ? 1.75f : 1.0f;
        for (int i = 0; i < glowingRenderers.Count; i++)
        {
            Renderer r = glowingRenderers[i];
            if (r == null) continue;
            Color em = baseEmission[i];
            if (em.maxColorComponent <= .001f) continue;
            float pulse = .88f + .24f * Mathf.Sin(t * (isStormCourt ? 2.4f : 1.6f) + i * .75f);
            var pb = propBlocks[i];
            pb.SetColor(EmissionColorId, em * (emBoost * pulse));
            r.SetPropertyBlock(pb);
        }
    }

    void OnDestroy()
    {
        if (savedRenderState)
        {
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
        }
        if (moteMat != null) Destroy(moteMat);
        if (glowTex != null) Destroy(glowTex);
    }
}
