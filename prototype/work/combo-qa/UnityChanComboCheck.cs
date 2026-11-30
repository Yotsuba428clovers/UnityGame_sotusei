using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class UnityChanComboCheck {
    const string Dir="work/combo-qa", Id="UnityChanCombo.QA";
    static readonly FieldInfo Move=typeof(PlayerCombat).GetField("move",BindingFlags.Instance|BindingFlags.NonPublic),
        Frame=typeof(PlayerCombat).GetField("frame",BindingFlags.Instance|BindingFlags.NonPublic);
    static readonly List<string> log=new List<string>(), seen=new List<string>(), frameTags=new List<string>();
    static readonly float[] span=new float[4], rise=new float[4];
    static readonly Vector3[] starts=new Vector3[4];
    static readonly HashSet<string> clips=new HashSet<string>(); static Animator rig; static int layer; static Quaternion armStart; static float armAngle; static Transform leftArm; static PlayerCombat actor; static Enemy dummy; static Keyboard keys;
    static int stage,pass,lastTick=-1,ticks,commands,release; static float initialHp;
    static string previous="None"; static bool dodged; static Vector3 prevDirection;
    static UnityChanComboCheck(){EditorApplication.update+=Tick;}
    public static void Run(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Expected edit mode");
        SessionState.SetBool(Id,true);SessionState.SetFloat(Id+"Until",(float)EditorApplication.timeSinceStartup+220f);
        File.WriteAllText(Dir+"/status.txt","START"); EditorApplication.EnterPlaymode();
    }
    static void Tap(Key key){InputSystem.QueueStateEvent(keys,new KeyboardState(key));release=Time.frameCount+1;}
    static void Tick(){
        if(!SessionState.GetBool(Id,false))return;
        try{
            if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Id+"Until",0))throw new Exception("Timeout stage "+stage+" "+string.Join(",",seen));
            if(!EditorApplication.isPlaying||Time.frameCount<6||Time.frameCount==lastTick)return;
            lastTick=Time.frameCount;
            if(stage==0){
                stage=1;
                EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
                BattleLoadout.Select(BattleStage.Meadow,Element.Fire,Element.Ice);SceneManager.LoadScene("battleScene");return;
            }
            if(stage==1){
                actor=Object.FindFirstObjectByType<PlayerCombat>();
                if(!actor||Enemy.All.Count<2||Enemy.All.Any(e=>e.Hp<=0))return;
                rig=actor.GetComponentInChildren<Animator>();layer=rig.GetLayerIndex("Sword Combo");if(layer<0)throw new Exception("No Sword Combo layer"); leftArm=rig.isHuman?rig.GetBoneTransform(HumanBodyBones.LeftUpperArm):rig.GetComponentsInChildren<Transform>().FirstOrDefault(b=>b.name=="Character1_LeftArm"); if(!leftArm)throw new Exception("Missing off hand"); armStart=leftArm.localRotation;log.Add("Sword Combo layer "+layer); keys=InputSystem.AddDevice<Keyboard>("ComboCheckKeyboard");
                dummy=Enemy.All[0];foreach(var e in Enemy.All.ToArray())e.gameObject.SetActive(false);
                var follow=Camera.main.GetComponent<CameraFollow>();follow.SetFirstPerson(false);
                Time.captureDeltaTime=1f/45f;
                stage=2;
            }
            if(keys!=null&&Time.frameCount==release)InputSystem.QueueStateEvent(keys,new KeyboardState());
            ++ticks;
            if(stage==2){
                if(ticks<8)return;
                ticks=commands=0;previous="None";seen.Clear();dodged=false;
                if(pass==1 || pass==3){
                    dummy.gameObject.SetActive(true); dummy.SetWard(0);dummy.moveSpeed=0;dummy.attackRange=0;
                    dummy.transform.position=actor.transform.position+actor.transform.forward*2.25f;
                    dummy.maxHp=350f;typeof(Enemy).GetProperty("Hp").SetValue(dummy,350f);initialHp=dummy.Hp;
                }else dummy.gameObject.SetActive(false);
                stage=3;return;
            }
            if(stage!=3)return;
            string move=Move.GetValue(actor).ToString();float f=(float)Frame.GetValue(actor);
            Vector3 direction=actor.swordRenderers[0].transform.forward;
            int step=actor.LightComboStep; if(rig.GetLayerWeight(layer)>.5f){foreach(string clipName in new[]{"Cross Cut","Return Cut","Rising Cut","Element Cleave"}){if(rig.GetCurrentAnimatorStateInfo(layer).IsName("Sword Combo."+clipName)) clips.Add(clipName);} armAngle=Mathf.Max(armAngle,Quaternion.Angle(armStart,leftArm.localRotation));}
            if(move!=previous){
                if(step>0){
                    starts[step]=direction;
                    if(pass==0 && step>1)log.Add("transition "+previous+" -> "+move+" angle="+Vector3.Angle(prevDirection,direction).ToString("F2"));
                }
                seen.Add(move);previous=move;
            }
            if(pass==0 && step>0){
                span[step]=Mathf.Max(span[step],Vector3.Angle(starts[step],direction));
                rise[step]=Mathf.Max(rise[step],direction.y);
            }
            prevDirection=direction;
            if(pass==0&&ticks<=90&&ticks%2==0){
                string tag=ticks.ToString("000")+"-"+move;Capture(tag);frameTags.Add(tag);
            }
            if(commands==0&&ticks>=3){Tap(Key.F);commands++;}
            else if(commands==1&&move=="Light1"&&f>=(pass==2?9f:4.4f)){Tap(pass==2?Key.Space:Key.F);commands++;}
            else if(pass!=2&&commands==2&&move=="Light2"&&f>=5f){Tap(pass==1?Key.G:Key.F);commands++;}
            if(pass==2&&actor.IsDodgingNow)dodged=true;
            if(pass==2&&commands==2&&dodged&&!actor.IsDodgingNow&&move=="None"){Tap(Key.F);commands++;}
            if(ticks<90)return;
            string sequence=string.Join(" ",seen);
            string expected=pass==0||pass==3?"Light1 Light2 Light3 None":pass==1?"Light1 Light2 Branch None":"Light1 None Light1 None";
            if(sequence!=expected)throw new Exception("Pass "+pass+" sequence "+sequence+" expected "+expected+" commands="+commands);
            if(pass==0){
                for(int i=1;i<=3;i++){
                    log.Add("Light"+i+" arc degrees="+span[i].ToString("F1")+" peak vertical="+rise[i].ToString("F2"));
                    if(span[i]<45f)throw new Exception("Missing swing "+i);
                }
                File.WriteAllLines(Dir+"/frames.txt",frameTags);
            }else if(pass==1 || pass==3){
                float delta=initialHp-dummy.Hp;
                float expectedDamage=actor.lightDamage*2+(pass==1?actor.heavyDamage*1.25f*.45f:actor.lightDamage*1.65f); if(Mathf.Abs(delta-expectedDamage)>.01f)throw new Exception("Damage "+delta+" expected "+expectedDamage);
                log.Add((pass==1?"FFG":"FFF")+" damage="+delta);
            }
            log.Add("PASS "+sequence);if(++pass==4){log.Add("Animator states over half weight: "+string.Join(", ", clips)+"; left arm max degrees "+armAngle+"; end weight "+rig.GetLayerWeight(layer)); if(clips.Count!=4 || rig.GetLayerWeight(layer)>.001f || armAngle<4f)throw new Exception("Animator motion/layer check"); End("PASS");return;} stage=2;ticks=0;
        }catch(Exception ex){End("FAIL "+ex);}
    }
    static void Capture(string tag){
        const int w=640,h=400; Camera c=Camera.main;
        Vector3 p=c.transform.position;Quaternion q=c.transform.rotation;var tar=c.targetTexture;var active=RenderTexture.active;float fov=c.fieldOfView;
        var t=RenderTexture.GetTemporary(w,h,24);Texture2D img=null;
        try{
            Vector3 focus=actor.transform.position+Vector3.up*.94f+actor.transform.forward*.15f;
            c.transform.position=focus+(actor.transform.right*.92f+actor.transform.forward*.38f).normalized*3.0f+Vector3.up*.43f;
            c.transform.LookAt(focus);c.fieldOfView=45;c.targetTexture=t;c.Render();RenderTexture.active=t;
            img=new Texture2D(w,h,TextureFormat.RGB24,false);img.ReadPixels(new Rect(0,0,w,h),0,0);img.Apply();
            File.WriteAllBytes(Dir+"/frames/"+tag+".jpg",img.EncodeToJPG(86));
        }finally{c.targetTexture=tar;RenderTexture.active=active;c.fieldOfView=fov;c.transform.SetPositionAndRotation(p,q);RenderTexture.ReleaseTemporary(t);if(img)Object.Destroy(img);}
    }
    static void End(string value){
        log.Add(value);File.WriteAllLines(Dir+"/status.txt",log);SessionState.SetBool(Id,false);
        if(keys!=null&&keys.added)InputSystem.RemoveDevice(keys);Time.captureDeltaTime=0;
        if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
    }
}


