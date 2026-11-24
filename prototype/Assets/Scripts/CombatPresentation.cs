using UnityEngine;
using UnityEngine.UI;

// Shared presentation for audio, impact effects and the perfect-dodge slowdown.
public class CombatPresentation : MonoBehaviour
{
    public AudioClip swingSound, hitSound, warningSound, slamSound, specialSound;
    [Range(0,1)] public float soundVolume=.35f;
    public static CombatPresentation Instance { get; private set; }
    public Material effectMaterial { get; private set; }
    [Header("ジャスト回避演出")]
    [Range(.1f, 1f)] public float justDodgeTimeScale = .35f;
    [Min(.05f)] public float justDodgeDuration = .3f;
    public Color justDodgeColor = new Color(.45f, .9f, 1f);
    float dodgeStarted, dodgeUntil;
    AudioSource audioSource, ambience;
    AudioClip[] generated;
    float flashAlpha, nextSound;
    AudioClip strikeClack, strikeThump;
    readonly GameObject[] strikeEffects = new GameObject[4];
    GameObject finishingImpact;
    float nextWarning,nextSlam;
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
    void Awake()
    {
        Instance=this;
        effectMaterial=new Material(Shader.Find("Sprites/Default"));
        audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;
        generated=new[]{Tone("Blade",.16f,520,90,.65f),Tone("Impact",.22f,135,45,.55f),Tone("Warning",.28f,340,520,.12f),Tone("Slam",.65f,85,25,.48f),Tone("Special",.9f,190,50,.32f),Tone("Arena ambience",8,48,48,.045f)};
        strikeClack=Tone("Sword contact",.09f,760f,260f,.38f);
        strikeThump=Tone("Sword weight",.16f,160f,48f,.34f);
        string[] colors = { "Red", "Blue", "Yellow", "Green" };
        for (int i = 0; i < colors.Length; i++)
            strikeEffects[i] = Resources.Load<GameObject>("SwordHitMini" + colors[i]);
        finishingImpact = Resources.Load<GameObject>("SwordHitYellowCritical");
        ambience=gameObject.AddComponent<AudioSource>();ambience.clip=generated[5];ambience.loop=true;ambience.volume=.12f;ambience.Play();
        gameObject.AddComponent<AudioVolumeChannel>().Configure(ambience, AudioVolumeChannel.Bus.Bgm);
        gameObject.AddComponent<AudioVolumeChannel>().Configure(audioSource, AudioVolumeChannel.Bus.Effects);
        var go=new GameObject("Combat Screen Flash",typeof(Canvas));go.transform.SetParent(transform,false);
        var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=15;
        var image=new GameObject("Flash",typeof(RectTransform),typeof(Image));image.transform.SetParent(go.transform,false);
        flash=image.GetComponent<Image>();flash.raycastTarget=false;
        var r=flash.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.sizeDelta=Vector2.zero;flash.color=Color.clear;
        var damage=new GameObject("Damage Flash",typeof(RectTransform),typeof(Image));
        damage.transform.SetParent(go.transform,false);
        damageFlash=damage.GetComponent<Image>();damageFlash.raycastTarget=false;
        var dr=damageFlash.rectTransform;dr.anchorMin=Vector2.zero;dr.anchorMax=Vector2.one;dr.sizeDelta=Vector2.zero;
        damageFlash.color=Color.clear;
    }
    static AudioClip Tone(string name,float seconds,float start,float end,float noise)
    {
        const int rate=22050;int length=Mathf.CeilToInt(seconds*rate);var samples=new float[length];
        var random=new System.Random(name.Length*123);float phase=0,filtered=0;
        for(int i=0;i<length;i++)
        {
            float p=i/(float)length;phase+=2*Mathf.PI*Mathf.Lerp(start,end,p)/rate;
            filtered=Mathf.Lerp(filtered,(float)random.NextDouble()*2-1,.18f);
            float envelope=name=="Arena ambience"?.6f:Mathf.Min(1,p*40)*Mathf.Pow(1-p,2);
            samples[i]=(Mathf.Sin(phase)*(1-noise)+filtered*noise)*envelope*.45f;
        }
        var clip=AudioClip.Create(name,length,1,rate,false);clip.SetData(samples,0);return clip;
    }
    public static void Sound(int kind,Vector3 position)
    {
        var self=Instance;if(self==null)return;
        if(kind<2 && Time.unscaledTime<self.nextSound)return;
        if(kind==2 && Time.unscaledTime<self.nextWarning)return;
        if(kind==3 && Time.unscaledTime<self.nextSlam)return;
        if(kind<2)self.nextSound=Time.unscaledTime+.055f;
        if(kind==2)self.nextWarning=Time.unscaledTime+.12f;
        if(kind==3)self.nextSlam=Time.unscaledTime+.1f;
        AudioClip[] overrides={self.swingSound,self.hitSound,self.warningSound,self.slamSound,self.specialSound};
        var clip=overrides[kind]!=null?overrides[kind]:self.generated[kind];
        float distance=Camera.main!=null?Vector3.Distance(Camera.main.transform.position,position):0;
        float volume=self.soundVolume*Mathf.Clamp01(1-distance/42f);
        self.audioSource.PlayOneShot(clip,volume);
    }
    public static void PlayerDamage()
    {
        var self=Instance;if(self==null)return;
        self.damageAlpha=.24f;
        self.damageFlash.color=new Color(.85f,.015f,.025f,self.damageAlpha);
    }
    public static void JustDodge(Vector3 position)
    {
        var self=Instance;
        if(self==null)return;
        self.dodgeStarted=Time.unscaledTime;
        self.dodgeUntil=self.dodgeStarted+Mathf.Max(.05f,self.justDodgeDuration);
        self.flashColor=self.justDodgeColor;
        self.flashAlpha=.08f;
        var ground=CombatPulse.Create(position,self.justDodgeColor,2.8f,.4f);
        if(ground!=null)ground.name="Just Dodge Ground Ring";
        var halo=CombatPulse.Create(position+Vector3.up,Color.white,1.25f,.28f);
        if(halo!=null)
        {
            halo.name="Just Dodge Halo";
            halo.transform.rotation=Quaternion.Euler(90,0,0);
        }
        CameraFollow.Punch(3,.25f);
    }
    public static void Special(PlayerCombat caster, Element element, Vector3 position)
    {
        var self=Instance;if(self==null)return;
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
            self.bladeLight.widthCurve = new AnimationCurve(new Keyframe(0f,.025f), new Keyframe(.10f,.025f),
                new Keyframe(.13f,.062f), new Keyframe(.78f,.043f), new Keyframe(1f,0f));
            self.bladeLight.positionCount = 9;
        }
        if (self.bladeLight)
        {
            self.bladeLight.enabled = true;
            self.cutInBlade.forceRenderingOff = true;
            self.bladeLight.startColor = self.ultimateColor;
            self.bladeLight.endColor = Color.white;
        }
        self.flashColor=self.ultimateColor;self.flashAlpha=.12f;
        Sound(4,position);
    }
    public static void Impact(Vector3 position,Color color,bool heavy)
    {
        CombatPulse.Create(position,color,heavy?1.6f:.65f,heavy?.35f:.19f);
        if(Instance==null)return;
        Sound(1,position);
    }
    public static void StrikeImpact(Vector3 position, Element? element, bool accent, float scale, GameObject fallback)
    {
        var self = Instance;
        if (self == null) return;
        var prefab = accent ? self.finishingImpact : null;
        if (prefab == null) prefab = self.strikeEffects[(int)(element ?? Element.Lightning)];
        if (prefab == null) prefab = fallback;
        Quaternion facing = Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
        Fx.Play(prefab, position, facing, scale);
    }

    public static void StrikeSound(bool heavy, float volume)
    {
        var self = Instance;
        if (self == null) return;
        var clip = self.hitSound != null ? self.hitSound : self.strikeClack;
        self.audioSource.PlayOneShot(clip, self.soundVolume * volume);
        if (heavy) self.audioSource.PlayOneShot(self.strikeThump, self.soundVolume * volume);
    }
    public static void LightningArc(Vector3 from, Vector3 to, Color color)
    {
        if (Instance == null) return;
        var arc = new GameObject("Chain lightning");
        var line = arc.AddComponent<LineRenderer>();
        line.sharedMaterial = Instance.effectMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.positionCount = 6;
        line.startWidth = .12f;
        line.endWidth = .07f;
        line.startColor = Color.Lerp(color, Color.white, .65f);
        line.endColor = color;
        line.SetPosition(0, from);
        for (int i = 1; i < 5; i++)
            line.SetPosition(i, Vector3.Lerp(from, to, i / 5f) + Random.insideUnitSphere * .27f);
        line.SetPosition(5, to);
        Destroy(arc, .15f);
    }
    void Update()
    {
        if (SettingsMenu.IsOpen || Time.timeScale == 0f) return;
        float scale = ultimateCaster && ultimateCaster.IsUltimateWindup ? .20f : 1f;
        if(Time.unscaledTime<dodgeUntil)
        {
            float progress=Mathf.Clamp01((Time.unscaledTime-dodgeStarted)/Mathf.Max(.05f,justDodgeDuration));
            float dodgeScale=Mathf.Lerp(justDodgeTimeScale,1f,Mathf.SmoothStep(0,1,progress));
            scale=Mathf.Min(scale,dodgeScale);
        }
        if(scale<1){Time.timeScale=scale;ownsTime=true;}
        else if(ownsTime){Time.timeScale=1;ownsTime=false;}
        flashAlpha=Mathf.MoveTowards(flashAlpha,0,Time.unscaledDeltaTime*.45f);
        flash.color=new Color(flashColor.r,flashColor.g,flashColor.b,flashAlpha);
        damageAlpha=Mathf.MoveTowards(damageAlpha,0,Time.unscaledDeltaTime*.8f);
        damageFlash.color=new Color(.85f,.015f,.025f,damageAlpha);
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
                    bladeLight.SetPosition(i, cutInBlade.transform.TransformPoint(Vector3.forward * Mathf.Lerp(-.47f,.56f,t)));
                }
            }
            return;
        }
        cutIn.transform.parent.gameObject.SetActive(false);
        if (bladeLight) bladeLight.enabled = false;
        if (cutInBlade) cutInBlade.forceRenderingOff = false;
        flashColor = Color.Lerp(ultimateColor, Color.white, .7f);
        flashAlpha = .22f;
        ultimateCaster = null;
    }
    void OnDestroy()
    {
        if(Instance==this){Instance=null;if(ownsTime)Time.timeScale=1;}
        if(effectMaterial!=null)Destroy(effectMaterial);
        if(generated!=null)foreach(var clip in generated)Destroy(clip);
        if(strikeClack!=null)Destroy(strikeClack);
        if(strikeThump!=null)Destroy(strikeThump);
    }
}
