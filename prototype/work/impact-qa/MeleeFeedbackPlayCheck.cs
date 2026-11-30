using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class MeleeFeedbackPlayCheck {
    const string KeyName="MeleeFeedback.Evidence";
    const string Dir="work/impact-qa";
    static MeleeFeedbackPlayCheck() { EditorApplication.update += Tick; }
    public static void Begin() {
        if(EditorApplication.isPlaying) throw new Exception("Expected Edit mode");
        SessionState.SetBool(KeyName,true);
        SessionState.SetFloat(KeyName+"Deadline",(float)EditorApplication.timeSinceStartup+170f);
        File.WriteAllText(Dir+"/status.txt","Starting");
        EditorApplication.EnterPlaymode();
    }
    static int stage, last, start, pass;
    static float hp, gauge, maxTravel;
    static int glints, ribbonFrames;
    static float largestBend, finalBend;
    static readonly string[] names={"light","fire","ward"};
    static Keyboard keyboard;
    static Enemy[] targets;
    static Enemy target;
    static PlayerCombat player;
    static Vector3 place;
    static readonly List<string> report=new List<string>();
    static void Tick() {
        if(!SessionState.GetBool(KeyName,false))return;
        try{
            if(EditorApplication.timeSinceStartup > SessionState.GetFloat(KeyName+"Deadline",0f)) throw new Exception("Timeout stage="+stage+" pass="+pass+" play="+EditorApplication.isPlaying);
            if(!EditorApplication.isPlaying || Time.frameCount<6 || Time.frameCount==last)return;
            last=Time.frameCount;
            if(stage==0) {
                stage=1;
                EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
                BattleLoadout.Select(BattleStage.Meadow,Element.Fire,Element.Ice);
                SceneManager.LoadScene("battleScene");
                return;
            }
            if(stage==1) {
                player=Object.FindFirstObjectByType<PlayerCombat>();
                if(!player || Enemy.All.Count<3 || Enemy.All.Any(e=>e.Hp<=0))return;
                keyboard=InputSystem.AddDevice<Keyboard>("CombatCheckKeyboard");
                targets=Enemy.All.Take(3).ToArray();
                foreach(var enemy in Enemy.All.ToArray()) enemy.gameObject.SetActive(false);
                var cam=Camera.main.GetComponent<CameraFollow>();cam.SetFirstPerson(false);
                cam.SetInitialThirdPersonView(12f,4.9f);
                Time.captureDeltaTime=1f/40f;
                start=Time.frameCount;
                stage=2;
            }
            if(stage==2 && Time.frameCount-start>=8){
                target=targets[pass]; target.gameObject.SetActive(true);
                target.moveSpeed=0f;target.attackRange=0f;target.attackDamage=0;
                target.SetWard(pass==2?1:0);target.transform.rotation=Quaternion.LookRotation(-player.transform.forward);
                place=player.transform.position+player.transform.forward*1.55f+player.transform.right*1.05f;
                target.transform.position=place; Physics.SyncTransforms();
                hp=target.Hp;gauge=player.Gauge;maxTravel=0;glints=ribbonFrames=0;largestBend=finalBend=0;
                start=Time.frameCount;stage=3;return;
            }
            if(stage!=3)return;
            int frame=Time.frameCount-start;
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var pose=typeof(Enemy).GetField("hitPose",flags).GetValue(target);
            finalBend=0;
            if((bool)pose.GetType().GetField("applied",flags).GetValue(pose)) {
                foreach(var channel in (Array)pose.GetType().GetField("channels",flags).GetValue(pose)){
                    var type=channel.GetType();
                    if(type.GetField("joint").GetValue(channel).ToString()!="Torso")continue;
                    var bone=(Transform)type.GetField("bone").GetValue(channel);
                    finalBend=Quaternion.Angle(bone.localRotation,(Quaternion)type.GetField("baseRotation").GetValue(channel));
                    largestBend=Mathf.Max(largestBend,finalBend);
                }
            }
            var ribbon=player.transform.Find("Sword cutting arc");
            if(ribbon && ribbon.GetComponent<MeshRenderer>().enabled)ribbonFrames++;
            var glint=GameObject.Find("Contact glint");
            if(glint)glints=Math.Max(glints,glint.GetComponent<ParticleSystem>().particleCount);
            if(frame==3)InputSystem.QueueStateEvent(keyboard,new KeyboardState(pass==1?Key.G:Key.F));
            if(frame==5)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            if(frame>=2 && frame<=36 && frame%2==0) Capture(names[pass]+"-"+frame.ToString("00"));
            maxTravel=Mathf.Max(maxTravel,Vector3.ProjectOnPlane(target.transform.position-place,Vector3.up).magnitude);
            if(frame<45)return;
            float expected=pass==0?player.lightDamage:pass==1?player.heavyDamage*.45f:0f;
            string row=names[pass]+" hp="+hp+"->"+target.Hp+" delta="+(hp-target.Hp)+" expected="+expected+" travel="+maxTravel.ToString("F3")+" gaugeDelta="+(player.Gauge-gauge)+" ward="+target.WardRemaining;
            report.Add(row+" arcFrames="+ribbonFrames+" peakGlints="+glints+" torsoPeak="+largestBend+" torsoEnd="+finalBend);
            if(largestBend<1f || finalBend>.5f)throw new Exception("Torso did not react or recover "+pass);
            if(ribbonFrames==0 || (pass==2 ? glints!=0 : glints==0)) throw new Exception("Missing or misrouted effect "+pass);
            if(Mathf.Abs(hp-target.Hp-expected)>.01f || player.Gauge<=gauge || (pass==2 && target.WardRemaining!=1))throw new Exception(row+" focus="+Application.isFocused);
            if(pass==1 && maxTravel<.5f)throw new Exception("Existing fire knockback missing");
            if(pass==0 && maxTravel>.5f)throw new Exception("Unexpected weak knockback");
            target.gameObject.SetActive(false);
            start=Time.frameCount;stage=2;
            if(++pass==3)End("PASS");
        }catch(Exception ex){End("FAIL "+ex);}
    }
    static void Capture(string name){
        const int w=768,h=432;
        var cam=Camera.main;var old=cam.targetTexture;var oldActive=RenderTexture.active;
        var temp=RenderTexture.GetTemporary(w,h,24);Texture2D tex=null;
        try{
            cam.targetTexture=temp;cam.Render();RenderTexture.active=temp;
            tex=new Texture2D(w,h,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();
            File.WriteAllBytes(Dir+"/frames/"+name+".jpg",tex.EncodeToJPG(88));
        }finally{cam.targetTexture=old;RenderTexture.active=oldActive;RenderTexture.ReleaseTemporary(temp);if(tex)Object.Destroy(tex);}
    }
    static void End(string result){
        report.Add(result);
        File.WriteAllLines(Dir+"/status.txt",report);
        SessionState.SetBool(KeyName,false);
        if(keyboard!=null && keyboard.added)InputSystem.RemoveDevice(keyboard);
        Time.captureDeltaTime=0f;
        if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
    }
}
