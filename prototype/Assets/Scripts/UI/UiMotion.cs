using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 動的UIの共通モーション基盤：段差入場・退場、スリット展開、光沢スイープ、イージング
public static class UiMotion
{
    public static float EaseOutCubic(float p) { p = Mathf.Clamp01(p); return 1f - Mathf.Pow(1f - p, 3f); }
    public static float EaseInCubic(float p) { p = Mathf.Clamp01(p); return p * p * p; }
    public static float EaseOutQuint(float p) { p = Mathf.Clamp01(p); return 1f - Mathf.Pow(1f - p, 5f); }
    public static float EaseOutBack(float p)
    {
        p = Mathf.Clamp01(p);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(p - 1f, 3f) + c1 * Mathf.Pow(p - 1f, 2f);
    }

    public static List<RectTransform> Children(Transform root, bool activeOnly = true)
    {
        var list = new List<RectTransform>();
        if (root == null) return list;
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i) as RectTransform;
            if (child == null) continue;
            if (activeOnly && !child.gameObject.activeSelf) continue;
            list.Add(child);
        }
        return list;
    }

    // 中央アンカー配置の要素：画面の左右どちら側にあるかで入場方向を決める
    public static Vector2 SideOffset(RectTransform r, float distance)
    {
        Vector2 p = UiEnterAnim.Get(r).RestPosition;
        if (p.x < -180f) return new Vector2(-distance, 0f);
        if (p.x > 180f) return new Vector2(distance, 0f);
        return p.y < -200f ? new Vector2(0f, -distance * .7f) : new Vector2(0f, distance * .5f);
    }

    // 画面端アンカー配置の要素（HUD）：アンカーの位置から最寄りの画面端を求める
    public static Vector2 AnchorOffset(RectTransform r, float distance)
    {
        Vector2 a = (r.anchorMin + r.anchorMax) * .5f;
        if (a.x < .3f) return new Vector2(-distance, 0f);
        if (a.x > .7f) return new Vector2(distance, 0f);
        return a.y > .6f ? new Vector2(0f, distance * .6f) : new Vector2(0f, -distance * .6f);
    }

    // 上から下へ（同じ高さなら左から右へ）の視線順に段差をつけて入場させる
    public static float StaggerIn(IList<RectTransform> items, float baseDelay, float step, Func<RectTransform, Vector2> offset,
        float duration = .34f, bool sortByReadingOrder = true)
    {
        var ordered = new List<RectTransform>(items);
        if (sortByReadingOrder)
            ordered.Sort((a, b) =>
            {
                Vector2 pa = UiEnterAnim.Get(a).RestPosition, pb = UiEnterAnim.Get(b).RestPosition;
                int cmp = (-pa.y).CompareTo(-pb.y);
                return Mathf.Abs(pa.y - pb.y) < 24f ? pa.x.CompareTo(pb.x) : cmp;
            });
        float delay = baseDelay;
        foreach (var item in ordered)
        {
            if (item == null) continue;
            UiEnterAnim.Get(item).PlayIn(delay, offset(item), duration);
            delay += step;
        }
        return delay + duration;
    }

    public static float StaggerOut(IList<RectTransform> items, float step, Func<RectTransform, Vector2> offset, float duration = .16f)
    {
        float delay = 0f;
        foreach (var item in items)
        {
            if (item == null) continue;
            UiEnterAnim.Get(item).PlayOut(delay, offset(item), duration);
            delay += step;
        }
        return delay + duration;
    }

    public static void RestoreAll(IList<RectTransform> items)
    {
        foreach (var item in items)
            if (item != null) UiEnterAnim.Get(item).Restore();
    }
}

