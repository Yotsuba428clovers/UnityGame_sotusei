using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 動画のメニュー起動演出：画面中央に光の走査線が走り、上下へ割れるようにパネルが展開する
public sealed class UiSlitWipe : MonoBehaviour
{
    RectTransform target, lineParent;
    RectTransform[] lines = new RectTransform[2];
    Image[] lineImages = new Image[2];
    Image[] glowImages = new Image[2];
    CanvasGroup group;
    Coroutine running;
    Color lineColor;

    public static UiSlitWipe Attach(RectTransform target, RectTransform lineParent, Color lineColor)
    {
        var wipe = target.GetComponent<UiSlitWipe>();
        if (wipe == null) wipe = target.gameObject.AddComponent<UiSlitWipe>();
        wipe.target = target;
        wipe.lineParent = lineParent;
        wipe.lineColor = lineColor;
        wipe.group = target.GetComponent<CanvasGroup>();
        if (wipe.group == null) wipe.group = target.gameObject.AddComponent<CanvasGroup>();
        wipe.BuildLines();
        return wipe;
    }

    void BuildLines()
    {
        for (int i = 0; i < 2; i++)
        {
            if (lines[i] != null) continue;
            var go = new GameObject(i == 0 ? "Slit Line Top" : "Slit Line Bottom", typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(lineParent, false);
            r.anchorMin = new Vector2(0f, .5f);
            r.anchorMax = new Vector2(1f, .5f);
            r.sizeDelta = new Vector2(0f, 2f);
            var glow = new GameObject("Glow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            glow.rectTransform.SetParent(r, false);
            glow.rectTransform.anchorMin = Vector2.zero;
            glow.rectTransform.anchorMax = Vector2.one;
            glow.rectTransform.sizeDelta = new Vector2(0f, 14f);
            glow.color = new Color(lineColor.r, lineColor.g, lineColor.b, .18f);
            glow.raycastTarget = false;
            var core = new GameObject("Core", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            core.rectTransform.SetParent(r, false);
            core.rectTransform.anchorMin = Vector2.zero;
            core.rectTransform.anchorMax = Vector2.one;
            core.rectTransform.sizeDelta = Vector2.zero;
            core.color = lineColor;
            core.raycastTarget = false;
            lines[i] = r;
            lineImages[i] = core;
            glowImages[i] = glow;
            go.SetActive(false);
        }
    }

    public void Open(float duration = .3f, Action done = null)
    {
        if (running != null) StopCoroutine(running);
        if (!isActiveAndEnabled) { done?.Invoke(); return; }
        running = StartCoroutine(Run(true, duration, done));
    }

    public void Close(float duration = .2f, Action done = null)
    {
        if (running != null) StopCoroutine(running);
        if (!isActiveAndEnabled) { done?.Invoke(); return; }
        running = StartCoroutine(Run(false, duration, done));
    }

    public void Snap(bool open)
    {
        if (running != null) StopCoroutine(running);
        running = null;
        target.localScale = Vector3.one;
        group.alpha = open ? 1f : 0f;
        foreach (var l in lines) if (l != null) l.gameObject.SetActive(false);
    }

    IEnumerator Run(bool opening, float duration, Action done)
    {
        float height = lineParent.rect.height > 1f ? lineParent.rect.height : 900f;
        foreach (var l in lines) { l.gameObject.SetActive(true); l.SetAsLastSibling(); }
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float p = Mathf.Clamp01(t / duration);
            Apply(opening ? p : 1f - p, height, opening);
            yield return null;
        }
        Apply(opening ? 1f : 0f, height, opening);
        foreach (var l in lines) l.gameObject.SetActive(false);
        target.localScale = Vector3.one;
        group.alpha = opening ? 1f : 0f;
        running = null;
        done?.Invoke();
    }

    void Apply(float p, float height, bool opening)
    {
        // 前半：中央に光の線が左右へ伸びる / 後半：上下へ割れて画面が開く
        float lineGrow = UiMotion.EaseOutCubic(Mathf.Clamp01(p / .32f));
        float split = UiMotion.EaseOutQuint(Mathf.Clamp01((p - .22f) / .78f));
        float sy = Mathf.Lerp(.006f, 1f, split);
        target.localScale = new Vector3(1f, sy, 1f);
        group.alpha = Mathf.Clamp01(.25f + split);
        float halfH = height * .5f * sy;
        float fade = 1f - Mathf.Clamp01((split - .55f) / .45f);
        for (int i = 0; i < 2; i++)
        {
            lines[i].anchoredPosition = new Vector2(0f, i == 0 ? halfH : -halfH);
            lines[i].localScale = new Vector3(lineGrow, 1f, 1f);
            var c = lineImages[i].color; c.a = fade * .95f; lineImages[i].color = c;
            var g = glowImages[i].color; g.a = fade * .22f; glowImages[i].color = g;
        }
    }
}

