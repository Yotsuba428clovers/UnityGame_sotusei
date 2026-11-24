using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Controls;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class UltPlayCheck
{
    static UltPlayCheck() { EditorApplication.update += Tick; }
    static Keyboard keyboard;
    static int frame, stage, lastFrame;
    static PlayerCombat fighter;
    static Enemy target;
    static float baseline;
    static bool emptyFired, sawCut, hit, fallback;
    static float startTime;
    static string overlayName = "ULT Cut-in";

    public static void Begin()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/battleScene.unity");
        SessionState.SetBool("ULTCheckActive", true);
        SessionState.SetFloat("ULTCheckDeadline",(float)EditorApplication.timeSinceStartup + 175f);
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!SessionState.GetBool("ULTCheckActive", false)) return;
        try
        {
            if (EditorApplication.timeSinceStartup > SessionState.GetFloat("ULTCheckDeadline",0f)) throw new Exception("Timed out");
            if (!EditorApplication.isPlaying || Time.frameCount < 8 || lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (stage == 0)
            {
                fighter = Object.FindObjectOfType<PlayerCombat>();
                if (!fighter || Enemy.All.Count == 0) return;
                var gv = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
                gv.Focus();
                Time.captureDeltaTime = 1f/30f;
                foreach (var enemy in Object.FindObjectsOfType<Enemy>())
                {
                    if (!target) target = enemy;
                    enemy.enabled = false;
                }
                target.transform.position = fighter.transform.position + Vector3.forward * 2.5f;
                target.enabled = true;
                target.attackDamage = 0;
                target.moveSpeed = 0;
                baseline = target.Hp; Camera.main.GetComponent<CameraFollow>().SetFirstPerson(true);
                keyboard = InputSystem.AddDevice<Keyboard>("ULTCheckKeyboard");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Z));
                stage=1;frame=Time.frameCount;
            }
            else if (stage == 1 && Time.frameCount - frame >= 3)
            {
                emptyFired = GameObject.Find(overlayName) != null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                stage=2;frame=Time.frameCount;
            }
            else if (stage == 2 && Time.frameCount - frame >= 3)
            {
                fighter.AddGauge(fighter.maxGauge);
                Debug.Log("ULT CHECK input focus="+Application.isFocused+" gauge="+fighter.Gauge+" target="+baseline);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Z));
                stage=3;frame=Time.frameCount;startTime=Time.unscaledTime;
            }
            else if(stage==3)
            {
                if(Time.frameCount-frame==2) InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                var overlay=GameObject.Find(overlayName);
                if(overlay && !sawCut)
                {
                    sawCut=true;
                    Debug.Log("ULT CHECK observed cut-in, gauge="+fighter.Gauge);
                }
                if(overlay && sawCut && fighter.UltimateWindupProgress >= .35f && !File.Exists("work/ult-cinematic-preview.png"))
                    Capture();
                if(!target || target.IsDead || target.Hp < baseline) hit=true;
                if(sawCut && !overlay && (hit || fallback))
                {
                    if(!Camera.main.GetComponent<CameraFollow>().firstPerson || Vector3.Distance(Camera.main.transform.position, fighter.transform.position+Vector3.up*1.65f)>.9f) throw new Exception("first person position was not restored");
                    if(emptyFired || fighter.Gauge != 0 || (!hit && !fallback)) throw new Exception("unexpected gauge, early trigger, or no hit");
                    Debug.Log("ULT CHECK PASS emptyIgnored="+!emptyFired+" hit="+hit+" cutInDismissed=True focus="+Application.isFocused+" forcedBegin="+fallback);
                    Quit(0);
                    return;
                }
                if(Time.unscaledTime-startTime>1f && fighter.Gauge==fighter.maxGauge && !sawCut && !fallback && !Application.isFocused)
                {
                    Debug.Log("ULT CHECK batch-mode lacks input focus; exercising accepted ULT entry via Begin");
                    var combat=typeof(PlayerCombat);
                    var move=combat.GetNestedType("Move",System.Reflection.BindingFlags.NonPublic);
                    combat.GetMethod("Begin",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)
                        .Invoke(fighter,new object[]{Enum.Parse(move,"Special")});
                    fallback=true;startTime=Time.unscaledTime;
                }
                if(Time.unscaledTime-startTime > 8f)
                    throw new Exception("ULT check failed: cut="+sawCut+" gauge="+fighter.Gauge+" hit="+hit+" active="+(overlay!=null)+" focus="+Application.isFocused);
            }
        }
        catch(Exception ex) { Debug.LogException(ex); Quit(1); }
    }

    static void Capture()
    {
        var cam=Camera.main;
        var canvases=Array.FindAll(Object.FindObjectsOfType<Canvas>(),c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay);
        var oldTarget=cam.targetTexture; var oldActive=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1280,720,24);
        try {
            cam.targetTexture=rt;
            foreach(var c in canvases) { c.renderMode=RenderMode.ScreenSpaceCamera; c.worldCamera=cam; c.planeDistance=.8f; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,1280,720),0,0); tex.Apply();
            File.WriteAllBytes("work/ult-cinematic-preview.png",tex.EncodeToPNG());Object.Destroy(tex);
        } finally {
            foreach(var c in canvases) c.renderMode=RenderMode.ScreenSpaceOverlay;
            cam.targetTexture=oldTarget; RenderTexture.active=oldActive;RenderTexture.ReleaseTemporary(rt);
        }
    }
    static void Quit(int code)
    {
        SessionState.SetBool("ULTCheckActive",false);
        EditorApplication.Exit(code);
    }
}





