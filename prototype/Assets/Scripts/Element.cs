using UnityEngine;

// 魔剣の属性
public enum Element { Fire, Ice, Lightning, Wind }

public static class ElementUtil
{
    public static Color GetColor(Element e)
    {
        switch (e)
        {
            case Element.Fire: return new Color(1f, 0.35f, 0.1f);
            case Element.Ice: return new Color(0.4f, 0.8f, 1f);
            case Element.Lightning: return new Color(0.74f, 0.34f, 1f);
            default: return new Color(0.42f, 0.96f, 0.68f);
        }
    }

    public static string GetLabel(Element e)
    {
        switch (e)
        {
            case Element.Fire: return "FIRE";
            case Element.Ice: return "ICE";
            case Element.Lightning: return "THUNDER";
            default: return "WIND";
        }
    }

}

// Animatorにパラメーターがある時だけ呼ぶ(自作モデルを後から差し替えやすくするため)
public static class AnimHelper
{
    public static bool Has(Animator a, string name, AnimatorControllerParameterType type)
    {
        if (a == null || a.runtimeAnimatorController == null) return false;
        foreach (var p in a.parameters) if (p.name == name && p.type == type) return true;
        return false;
    }

    public static void Trigger(Animator a, string name)
    {
        if (Has(a, name, AnimatorControllerParameterType.Trigger)) a.SetTrigger(name);
    }
}
