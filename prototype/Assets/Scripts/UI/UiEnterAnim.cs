using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 1要素分の入場・退場アニメーション（タイムスケール0のポーズ中でも動作）
public sealed class UiEnterAnim : MonoBehaviour
{
    public enum Mode { Slide, ScaleX, Pop }

    RectTransform rt;
    CanvasGroup group;
    bool ownsGroup, captured, playing, outbound, scaleAllowed;
    Vector2 rest, offset;
    float delay, duration, elapsed;
    Mode mode;

    public Vector2 RestPosition { get { Capture(); return rest; } }
    public bool Playing => playing;

    public static UiEnterAnim Get(RectTransform target)
    {
        var anim = target.GetComponent<UiEnterAnim>();
        if (anim == null)
        {
            bool hadGroup = target.GetComponent<CanvasGroup>() != null;
            anim = target.gameObject.AddComponent<UiEnterAnim>();
            anim.ownsGroup = !hadGroup;
        }
        anim.Capture();
        return anim;
    }

    void Capture()
    {
        if (captured) return;
        rt = (RectTransform)transform;
        rest = rt.anchoredPosition;
        captured = true;
        // 拡縮を自前で制御している要素（ボタン演出・HUDの鼓動）には拡縮系モードを適用しない
        scaleAllowed = GetComponent<MenuButtonMotion>() == null;
        if (ownsGroup)
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        }
    }

    public void PlayIn(float startDelay, Vector2 fromOffset, float time, Mode animMode = Mode.Slide)
    {
        Capture();
        mode = animMode;
        if (!scaleAllowed && mode != Mode.Slide) mode = Mode.Slide;
        delay = startDelay; offset = fromOffset; duration = Mathf.Max(.01f, time);
        elapsed = 0f; outbound = false; playing = true;
        Apply(0f);
    }

    public void PlayOut(float startDelay, Vector2 toOffset, float time)
    {
        Capture();
        mode = Mode.Slide;
        delay = startDelay; offset = toOffset; duration = Mathf.Max(.01f, time);
        elapsed = 0f; outbound = true; playing = true;
    }

    public void Restore()
    {
        Capture();
        playing = false;
        rt.anchoredPosition = rest;
        if (group != null) group.alpha = 1f;
        if (scaleAllowed && mode != Mode.Slide) rt.localScale = Vector3.one;
    }

    void Update()
    {
        if (!playing) return;
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01((elapsed - delay) / duration);
        if (elapsed < delay) p = 0f;
        Apply(p);
        if (p >= 1f) playing = false;
    }

    void Apply(float p)
    {
        if (outbound)
        {
            float e = UiMotion.EaseInCubic(p);
            rt.anchoredPosition = rest + offset * e;
            if (group != null) group.alpha = 1f - p;
            return;
        }
        float eased = UiMotion.EaseOutQuint(p);
        switch (mode)
        {
            case Mode.ScaleX:
                rt.anchoredPosition = rest;
                rt.localScale = new Vector3(Mathf.Max(.0001f, eased), 1f, 1f);
                break;
            case Mode.Pop:
                rt.anchoredPosition = rest;
                rt.localScale = Vector3.one * Mathf.Max(.0001f, UiMotion.EaseOutBack(p));
                break;
            default:
                rt.anchoredPosition = rest + offset * (1f - eased);
                break;
        }
        if (group != null) group.alpha = Mathf.Clamp01(p * 1.6f);
    }

    void OnDisable()
    {
        // 入場途中で非表示になっても、次に表示されたとき透明なまま残らないよう最終状態へ揃える
        if (playing && !outbound) Restore();
    }
}

