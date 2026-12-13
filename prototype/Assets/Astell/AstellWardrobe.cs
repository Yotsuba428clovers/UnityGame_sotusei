using System.Collections.Generic;
using UnityEngine;

// The prefab's three original materials already use Maya's ice maps.
// All four skin maps are byte-identical; skin, facial meshes and blade stay native.
[DisallowMultipleComponent, DefaultExecutionOrder(300)]
public sealed class AstellWardrobe : MonoBehaviour
{
    [System.Serializable]
    sealed class Maps
    {
        public Material material;
        public Texture2D fire, lightning, wind;

        public Texture2D For(Element element)
        {
            switch (element)
            {
                case Element.Fire: return fire;           // 炎 / flame
                case Element.Lightning: return lightning; // 雷 / thander
                case Element.Wind: return wind;           // 風 / window
                default: return null;                     // 氷 / ice: use the original material
            }
        }
    }

    struct Slot
    {
        public SkinnedMeshRenderer renderer;
        public int index;
        public Maps maps;
        public MaterialPropertyBlock original;
    }

    [SerializeField] Maps[] materials;
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    readonly List<Slot> slots = new List<Slot>(32);
    MaterialPropertyBlock block;
    PlayerCombat combat;
    Element preview = Element.Ice;
    Element? applied;

    void OnEnable()
    {
        combat = GetComponentInParent<PlayerCombat>();
        Apply(combat ? combat.CurrentElement : preview);
    }

    void OnTransformParentChanged() => combat = GetComponentInParent<PlayerCombat>();

    void LateUpdate()
    {
        // Covers normal swaps, shift slashes, forced specials and run resets.
        if (combat) Apply(combat.CurrentElement);
    }

    // Title / loadout preview. In battle the live PlayerCombat state takes priority.
    public void SetElement(Element element)
    {
        preview = element;
        if (isActiveAndEnabled) Apply(combat ? combat.CurrentElement : element);
    }

    void CacheSlots()
    {
        block = new MaterialPropertyBlock();
        foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var shared = skin.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
            {
                foreach (var maps in materials)
                {
                    if (maps == null || !maps.material || shared[i] != maps.material) continue;
                    // A few meshes carry both cloth AND attachment. Override by index.
                    skin.GetPropertyBlock(block, i);
                    MaterialPropertyBlock saved = null;
                    if (!block.isEmpty)
                    {
                        saved = block;
                        block = new MaterialPropertyBlock();
                    }
                    slots.Add(new Slot { renderer = skin, index = i, maps = maps, original = saved });
                    break;
                }
            }
        }
    }

    void Apply(Element element)
    {
        if (applied == element || materials == null) return;
        if (block == null) CacheSlots();
        foreach (var slot in slots)
        {
            var skin = slot.renderer;
            if (!skin) continue;
            var map = slot.maps.For(element);
            if (!map)
            {
                skin.SetPropertyBlock(slot.original, slot.index);
                continue;
            }
            skin.GetPropertyBlock(block, slot.index);
            if (block.isEmpty) skin.GetPropertyBlock(block);
            block.SetTexture(BaseMap, map);
            skin.SetPropertyBlock(block, slot.index);
        }
        applied = element;
    }

    void OnDisable()
    {
        if (applied.HasValue) Apply(Element.Ice);
        applied = null;
    }

#if UNITY_EDITOR
    void Reset() => BindProjectTextures();

    [ContextMenu("Bind original Astell textures")]
    public void BindProjectTextures()
    {
        const string root = "Assets/Astell/";
        Maps Bind(string name, string part)
        {
            Texture2D Map(string source)
            {
                string path = $"{root}Textures/{source}_{part}_BC.png";
                var map = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!map) throw new System.InvalidOperationException($"Missing Astell texture: {path}");
                return map;
            }
            var material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(root + name + ".mat");
            if (!material || !material.HasProperty(BaseMap))
                throw new System.InvalidOperationException($"Missing Astell base material: {name}");
            return new Maps {
                material = material, fire = Map("flame"), lightning = Map("thander"), wind = Map("window")
            };
        }
        materials = new[] { Bind("hair", "hair"), Bind("cloth", "cloth"), Bind("attachment", "attachement") };
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
