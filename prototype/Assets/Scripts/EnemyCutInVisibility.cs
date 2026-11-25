using System.Collections.Generic;
using UnityEngine;

// Also used on detached attack effects, whose lifetime can outlast their enemy.
[DisallowMultipleComponent]
public sealed class EnemyCutInVisibility : MonoBehaviour
{
    static readonly HashSet<EnemyCutInVisibility> active = new HashSet<EnemyCutInVisibility>();
    static readonly List<Renderer> renderers = new List<Renderer>();
    static readonly List<Canvas> canvases = new List<Canvas>();
    static bool hidden;

    List<Renderer> suppressedRenderers;
    List<Canvas> suppressedCanvases;

    public static void Track(GameObject visual)
    {
        if (visual != null && !visual.TryGetComponent<EnemyCutInVisibility>(out _))
            visual.AddComponent<EnemyCutInVisibility>();
    }

    public static void SetHidden(bool value)
    {
        if (hidden == value) return;
        hidden = value;
        foreach (var visual in active)
        {
            if (value) visual.Hide();
            else visual.Restore();
        }
    }

    void OnEnable()
    {
        active.Add(this);
        if (hidden) Hide();
    }

    void OnTransformChildrenChanged()
    {
        // The enemy status UI and some effects are attached after the enemy spawns.
        if (hidden && isActiveAndEnabled) Hide();
    }

    void Hide()
    {
        GetComponentsInChildren(true, renderers);
        foreach (var r in renderers)
        {
            if (r.forceRenderingOff) continue;
            (suppressedRenderers ??= new List<Renderer>()).Add(r);
            r.forceRenderingOff = true;
        }
        renderers.Clear();
        GetComponentsInChildren(true, canvases);
        foreach (var canvas in canvases)
        {
            if (!canvas.enabled) continue;
            (suppressedCanvases ??= new List<Canvas>()).Add(canvas);
            canvas.enabled = false;
        }
        canvases.Clear();
    }

    void Restore()
    {
        if (suppressedRenderers != null)
        {
            foreach (var r in suppressedRenderers)
                if (r != null) r.forceRenderingOff = false;
            suppressedRenderers.Clear();
        }
        if (suppressedCanvases != null)
        {
            foreach (var canvas in suppressedCanvases)
                if (canvas != null) canvas.enabled = true;
            suppressedCanvases.Clear();
        }
    }

    void OnDisable()
    {
        active.Remove(this);
        Restore();
    }
}
