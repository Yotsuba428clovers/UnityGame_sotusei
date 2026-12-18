using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Enemy))]
public sealed class EnemyStatusVisual : MonoBehaviour
{
    [Range(0,1)] public float multiplyStrength=.9f;
    [Range(0,1)] public float screenStrength=.2f;
    [Range(0,1)] public float emissionStrength=.18f;
    static readonly string[] ColorProperties={"_BaseColor","_Color","_1st_ShadeColor","_2nd_ShadeColor"};
    sealed class Slot
    {
        public Material material;
        public readonly Dictionary<string,Color> colors=new Dictionary<string,Color>();
        public Color emission, toonEmission;
        public Texture emissionMap, toonEmissionMap;
        public bool emissionKeyword, simpleKeyword, animationKeyword;
    }
    readonly List<Slot> slots=new List<Slot>();
    readonly List<Renderer> models=new List<Renderer>();
    Enemy enemy;
    GameObject status;
    float nextStatusSpark;
    float statusPhase;
    Text sigil;
    Image sigilPlate;
    Image softHpBack, softHp, softWardBack, softWardTrail, softWardFill, softWardMark;
    float trailingWard = -1f;
    const float SoftBarWidth = 54f;
    Text wardTag;
    Image timer;
    readonly List<Image> wardPips = new List<Image>();
    static readonly string[] Glyphs = { "▲", "❄", "ϟ", "↻" };

    bool hasPreviousColor;
    Color previousColor;

    void Awake()
    {
        enemy=GetComponent<Enemy>();
        foreach(var renderer in GetComponentsInChildren<Renderer>(true))
        {
            if(!(renderer is SkinnedMeshRenderer)&&!(renderer is MeshRenderer))continue;
            if(renderer.GetComponent<TextMesh>()!=null)continue;
            models.Add(renderer);
            var materials=renderer.sharedMaterials;
            for(int i=0;i<materials.Length;i++)
            {
                if(materials[i]==null)continue;
                var material=new Material(materials[i]);materials[i]=material;
                var slot=new Slot {material=material};
                foreach(var property in ColorProperties)
                    if(material.HasProperty(property))slot.colors[property]=material.GetColor(property);
                if(material.HasProperty("_EmissionColor"))slot.emission=material.GetColor("_EmissionColor");
                if(material.HasProperty("_Emissive_Color"))slot.toonEmission=material.GetColor("_Emissive_Color");
                if(material.HasProperty("_EmissionMap"))slot.emissionMap=material.GetTexture("_EmissionMap");
                if(material.HasProperty("_Emissive_Tex"))slot.toonEmissionMap=material.GetTexture("_Emissive_Tex");
                slot.emissionKeyword=material.IsKeywordEnabled("_EMISSION");
                slot.simpleKeyword=material.IsKeywordEnabled("_EMISSIVE_SIMPLE");
                slot.animationKeyword=material.IsKeywordEnabled("_EMISSIVE_ANIMATION");
                slots.Add(slot);
            }
            renderer.sharedMaterials=materials;
        }
        BuildLabel();
    }
    void BuildLabel()
    {
        status = new GameObject("Element sigil", typeof(RectTransform), typeof(Canvas));
        status.transform.SetParent(transform, false);
        status.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        status.GetComponent<RectTransform>().sizeDelta = new Vector2(54, 64);
        status.transform.localScale = Vector3.one * (.011f / Mathf.Max(.01f, transform.lossyScale.x));

        var plate = sigilPlate = Shape("Sigil plate", Vector2.zero, new Vector2(39,39));
        plate.rectTransform.localRotation = Quaternion.Euler(0,0,45);
        plate.color = new Color(.025f,.035f,.07f,.94f);
        sigil = new GameObject("Attunement", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        sigil.transform.SetParent(status.transform, false);
        sigil.rectTransform.sizeDelta = new Vector2(52,50);
        sigil.font = UiLanguage.JapaneseFont;
        sigil.fontSize = 33;
        sigil.alignment = TextAnchor.MiddleCenter;
        sigil.raycastTarget = false;
        timer = Shape("Primer time", new Vector2(-17,-17), new Vector2(34,3));
        timer.rectTransform.pivot = new Vector2(0,.5f);

        wardTag = new GameObject("Ward label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        wardTag.transform.SetParent(status.transform, false);
        wardTag.rectTransform.anchoredPosition = new Vector2(0f, -49f);
        wardTag.rectTransform.sizeDelta = new Vector2(150f, 26f);
        wardTag.font = UiLanguage.JapaneseFont;
        wardTag.fontSize = 18;
        wardTag.alignment = TextAnchor.MiddleCenter;
        wardTag.raycastTarget = false;
        var outline = wardTag.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(.02f, .03f, .06f, .95f);
        outline.effectDistance = new Vector2(1.4f, -1.4f);

        status.SetActive(false);
    }

    Image Shape(string name, Vector2 position, Vector2 size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(status.transform, false);
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.raycastTarget = false;
        return image;
    }

    void BuildSoftBars()
    {
        softHpBack = Shape("Ward target HP track", new Vector2(0f,-27f), new Vector2(SoftBarWidth, 5f));
        softHpBack.color = new Color(.018f,.026f,.051f,.88f);
        softHp = SoftBarFill("Ward target HP", -27f, new Color(.85f,.89f,.94f,.91f), 2f);
        softWardBack = Shape("Ward gauge track", new Vector2(0f,-36f), new Vector2(SoftBarWidth, 8f));
        softWardBack.color = new Color(.019f,.043f,.093f,.95f);
        softWardTrail = SoftBarFill("Ward gauge chip trail", -36f, new Color(.52f,.8f,1f,.49f), 5f);
        softWardFill = SoftBarFill("Ward gauge fill", -36f, new Color(.33f,.84f,1f,.99f), 5f);
        softWardMark = Shape("Ward gauge diamond", new Vector2(-33f,-36f), new Vector2(6f,6f));
        softWardMark.color = new Color(.64f,.91f,1f);
        softWardMark.rectTransform.localRotation = Quaternion.Euler(0f,0f,45f);
    }

    Image SoftBarFill(string name, float y, Color color, float height)
    {
        var fill = Shape(name, new Vector2(-SoftBarWidth * .5f + 1.5f,y), new Vector2(SoftBarWidth - 3f,height));
        fill.rectTransform.pivot = new Vector2(0f,.5f);
        fill.color = color;
        return fill;
    }

    static void SetSoftBar(Image bar, float portion)
    {
        float width = (SoftBarWidth - 3f) * Mathf.Clamp01(portion);
        if (!Mathf.Approximately(bar.rectTransform.rect.width, width))
            bar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
    }

    void DrawSoftBars(bool visible)
    {
        if (visible && !softWardBack) BuildSoftBars();
        if (!softWardBack) return;
        softHpBack.enabled = softHp.enabled = softWardBack.enabled =
            softWardFill.enabled = softWardTrail.enabled = softWardMark.enabled = visible;
        if (!visible) { trailingWard = -1f; return; }
        float remaining = Mathf.Clamp01(enemy.WardGauge01);
        trailingWard = trailingWard < 0f || remaining > trailingWard ? remaining :
            Mathf.MoveTowards(trailingWard, remaining, Time.unscaledDeltaTime * 1.85f);
        SetSoftBar(softWardTrail, trailingWard);
        SetSoftBar(softWardFill, remaining);
        SetSoftBar(softHp, enemy.Hp / Mathf.Max(1f,enemy.maxHp));
    }

    public Color CurrentTint { get; private set; }
    public void RefreshNow()
    {
        bool burn=!enemy.IsDead&&enemy.IsBurning;
        bool ice=!enemy.IsDead&&(enemy.IsFrozen||enemy.IsChilled);
        bool shock=!enemy.IsDead&&enemy.IsShocked;
        bool wind=!enemy.IsDead&&enemy.IsWinded;
        bool broken=!enemy.IsDead&&enemy.IsBroken;
        bool active=burn||ice||shock||wind||broken;
        Color tint=Color.clear;
        if(burn)tint=Tint(Element.Fire);
        if(ice)tint=Tint(Element.Ice);
        if(wind)tint=Tint(Element.Wind);
        if(shock)tint=Tint(Element.Lightning);
        // Keep the most recent active effect visible, but freezing always stays blue.
        var latest=enemy.LastAppliedElement;
        if((latest==Element.Fire&&burn)||(latest==Element.Ice&&ice)||(latest==Element.Lightning&&shock)||(latest==Element.Wind&&wind))tint=Tint(latest);
        if(enemy.IsFrozen&&!enemy.IsDead)tint=Tint(Element.Ice);
        if(broken&&!burn&&!ice&&!shock&&!wind)tint=new Color(.65f,.72f,.8f);
        CurrentTint=tint;
        bool hitFlash = enemy.HitFlash;
        Color visualTint = hitFlash ? Color.Lerp(active ? tint : Color.white, Color.white, .45f) : tint;
        if(!hasPreviousColor||visualTint!=previousColor)
        {
            foreach(var slot in slots)Paint(slot,visualTint,active || hitFlash);
            previousColor=visualTint;hasPreviousColor=true;
        }
        Element? primed = enemy.PrimedElement;
        bool resolved = Time.time - enemy.LastReactionAt < .24f;
        bool soft = enemy.IsSoftWard;
        bool hasWard = !enemy.IsDead && enemy.WardRemaining > 0;
        // Keep ward pips/label and the model's ice tint visible instead of enclosing it in a shell.
        bool frozen = !enemy.IsDead && enemy.IsFrozen;
        if (((hasWard && !soft) || frozen) && Time.time >= nextStatusSpark)
        {
            nextStatusSpark = Time.time + .14f;
            statusPhase += 2.39996f;
            EnemySparks.Status(transform.position, Mathf.Clamp(enemy.Radius + .25f, .62f, 2.4f), frozen, statusPhase);
        }

        bool show = !enemy.IsDead && (primed.HasValue || hasWard || resolved);
        if (status.activeSelf != show) status.SetActive(show);
        DrawSoftBars(show && soft && hasWard);
        if (!show) return;

        bool showSigil = !soft || primed.HasValue || resolved;
        sigil.enabled = sigilPlate.enabled = showSigil;
        int capacity = soft ? 0 : enemy.WardCapacity;
        while (wardPips.Count < capacity)
        {
            int i = wardPips.Count;
            wardPips.Add(Shape("Ward segment", new Vector2((i - (capacity-1)*.5f)*17,-32), new Vector2(14,5)));
        }
        for (int i=0; i<wardPips.Count; i++)
        {
            var pip=wardPips[i];
            pip.enabled = enemy.WardRemaining > 0 && i < capacity;
            pip.color = i < enemy.WardRemaining ? new Color(1f,.80f,.34f) : new Color(.21f,.23f,.31f);
        }
        sigil.text = primed.HasValue ? Glyphs[(int)primed.Value] : resolved ? "✦" : "◇";
        sigil.color = primed.HasValue ? ElementUtil.GetColor(primed.Value) :
            resolved ? Color.white : new Color(1f,.80f,.34f);
        if (wardTag != null)
        {
            bool showWardText = hasWard && !soft;
            wardTag.enabled = showWardText;
            if (showWardText)
            {
                wardTag.font = UiLanguage.English ? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") : UiLanguage.JapaneseFont;
                wardTag.text = primed.HasValue
                    ? UiLanguage.Pick("あと1撃で破壊!", "+1 HIT TO BREAK!")
                    : UiLanguage.Pick("結界 (強×2)", "WARD (STRONG×2)");
                wardTag.color = primed.HasValue ? Color.Lerp(sigil.color, Color.white, .35f) : new Color(1f, .86f, .38f);
            }
        }
        timer.enabled = primed.HasValue;
        if (primed.HasValue)
        {
            timer.color = sigil.color;
            timer.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 34f * enemy.PrimeRemaining / ElementReactions.Window);
        }
        float top=transform.position.y+1.65f;
        foreach(var model in models) if(model && model.enabled) top=Mathf.Max(top,model.bounds.max.y);
        status.transform.position = new Vector3(transform.position.x, top+.48f, transform.position.z);
        if(Camera.main) status.transform.rotation = Camera.main.transform.rotation;
    }
    static Color Tint(Element element)
    {
        switch(element)
        {
            case Element.Fire:return new Color(1,.18f,.04f);
            case Element.Ice:return new Color(.14f,.68f,1f);
            case Element.Lightning:return new Color(.68f,.18f,1f); // 雷テーマカラー厳守（紫雷バイオレット）
            default:return new Color(.14f,.96f,.48f);
        }
    }
    void Paint(Slot slot,Color tint,bool active)
    {
        var material=slot.material;
        foreach(var original in slot.colors)
        {
            var color=original.Value;
            if(active)
            {
                // Strong multiply tint retains texture detail; screen lifts dark surfaces.
                var multiplied=color*Color.Lerp(Color.white,tint,multiplyStrength);
                var screen=Color.white-(Color.white-multiplied)*(Color.white-tint*screenStrength);
                color=new Color(screen.r,screen.g,screen.b,original.Value.a);
            }
            material.SetColor(original.Key,color);
        }
        if(material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor",active?slot.emission+tint*emissionStrength:slot.emission);
            if(material.HasProperty("_EmissionMap"))material.SetTexture("_EmissionMap",active?Texture2D.whiteTexture:slot.emissionMap);
            SetKeyword(material,"_EMISSION",active||slot.emissionKeyword);
        }
        if(material.HasProperty("_Emissive_Color"))
        {
            material.SetColor("_Emissive_Color",active?slot.toonEmission+tint*emissionStrength:slot.toonEmission);
            if(material.HasProperty("_Emissive_Tex"))material.SetTexture("_Emissive_Tex",active?Texture2D.whiteTexture:slot.toonEmissionMap);
            SetKeyword(material,"_EMISSIVE_SIMPLE",active||slot.simpleKeyword);
            SetKeyword(material,"_EMISSIVE_ANIMATION",!active&&slot.animationKeyword);
        }
    }
    static void SetKeyword(Material material,string keyword,bool enabled)
    { if(enabled)material.EnableKeyword(keyword);else material.DisableKeyword(keyword); }
    void LateUpdate() { RefreshNow(); }
    void OnValidate() { hasPreviousColor=false; }
    void OnDisable()
    {
        foreach(var slot in slots)Paint(slot,Color.clear,false);
        hasPreviousColor=false;
        if(status!=null)status.SetActive(false);
    }
    void OnDestroy()
    {
        foreach(var slot in slots)if(slot.material!=null)Destroy(slot.material);
    }
}
