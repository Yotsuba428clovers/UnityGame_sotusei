using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// ボタン表面を斜めの光が横切る光沢スイープ（選択・決定時、主操作ボタンでは定期的に発生）
public sealed class UiShine : MonoBehaviour
{
    RectTransform bar;
    float width, elapsed = 99f, nextAuto;
    public float autoInterval;
    public float sweepTime = .5f;
    Color tint;

    public static UiShine Attach(RectTransform target, Color tint, float autoInterval = 0f)
    {
        var shine = target.GetComponent<UiShine>();
        if (shine != null) return shine;
        shine = target.gameObject.AddComponent<UiShine>();
        shine.tint = tint;
        shine.autoInterval = autoInterval;
        shine.Build(target);
        shine.nextAuto = Time.unscaledTime + 1.2f + UnityEngine.Random.value;
        return shine;
    }

    void Build(RectTransform target)
    {
        Vector2 size = target.rect.size;
        if (size.x < 2f) size = target.sizeDelta;
        width = size.x;
        var mask = new GameObject("Shine Mask", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        mask.SetParent(target, false);
        mask.sizeDelta = size - new Vector2(4f, 4f);
        mask.SetSiblingIndex(Mathf.Min(1, target.childCount - 1));
        var img = new GameObject("Shine Bar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(mask, false);
        img.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(size.y * .55f, 18f, 60f), size.y * 2.4f);
        img.rectTransform.localEulerAngles = new Vector3(0f, 0f, -24f);
        img.color = new Color(tint.r, tint.g, tint.b, 0f);
        img.raycastTarget = false;
        bar = img.rectTransform;
        bar.gameObject.SetActive(false);
    }

    public void Play()
    {
        elapsed = 0f;
        if (bar != null) bar.gameObject.SetActive(true);
    }

    void Update()
    {
        if (bar == null) return;
        if (autoInterval > 0f && Time.unscaledTime >= nextAuto)
        {
            nextAuto = Time.unscaledTime + autoInterval;
            Play();
        }
        if (elapsed > sweepTime) return;
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / sweepTime);
        float e = UiMotion.EaseOutCubic(p);
        bar.anchoredPosition = new Vector2(Mathf.Lerp(-width * .5f - 60f, width * .5f + 60f, e), 0f);
        var img = bar.GetComponent<Image>();
        img.color = new Color(tint.r, tint.g, tint.b, Mathf.Sin(p * Mathf.PI) * tint.a);
        if (p >= 1f) bar.gameObject.SetActive(false);
    }
}
