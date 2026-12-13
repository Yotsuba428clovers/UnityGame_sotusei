using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ElementShift.EditorTools
{
    // Local authoring only. No package dependency, network or runtime component.
    public sealed class StageArtWorkbench : EditorWindow
    {
        const string Catalog = "Assets/TripoField/Prefabs";
        const string ArtRoot = "Stage Art";
        const string UndoLabel = "Place visual Tripo prop";
        GameObject[] prefabs = Array.Empty<GameObject>();
        GameObject selected;
        Vector3 placementPosition;
        float yaw;
        float scale = 1;
        float clearRadius = 12;
        Vector2 scroll;
        int index;
        string report;
        bool showZone = true;

        [MenuItem("Tools/Element Shift/Stage Art Workbench")]
        public static void Open() => GetWindow<StageArtWorkbench>("Stage Art");

        void OnEnable()
        {
            prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { Catalog })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(x => x).OrderBy(x => x.name).ToArray();
            index = 0;
            selected = prefabs.FirstOrDefault();
            if (TrySpawn(SceneManager.GetActiveScene(), out var start))
                placementPosition = start.position - Vector3.ProjectOnPlane(start.forward, Vector3.up).normalized * 16;
            SceneView.duringSceneGui += DrawZone;
        }

        void OnDisable() => SceneView.duringSceneGui -= DrawZone;

        void OnGUI()
        {
            var scene = SceneManager.GetActiveScene();
            bool supported = TrySpawn(scene, out var start);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Tripo · Stage Art", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(scene.name, "Offline / scene-only");
            EditorGUILayout.HelpBox("Place visual-only prefab instances. The tool will not add colliders or alter enemy spawns, gameplay geometry or other stages. Scene changes use Undo and are not saved automatically.", MessageType.Info);
            if (!supported)
                EditorGUILayout.HelpBox("Open battleScene or StormCourt with its Player start assigned.", MessageType.Warning);

            if (prefabs.Length > 0)
            {
                index = EditorGUILayout.Popup("Tripo prefab", index, prefabs.Select(p => p.name).ToArray());
                selected = prefabs[index];
                Texture2D preview = AssetPreview.GetAssetPreview(selected) ?? AssetPreview.GetMiniThumbnail(selected);
                if (preview)
                {
                    var rect = GUILayoutUtility.GetRect(96, 96, GUILayout.ExpandWidth(false));
                    EditorGUI.DrawPreviewTexture(rect, preview, null, ScaleMode.ScaleToFit);
                    if (AssetPreview.IsLoadingAssetPreview(selected.GetInstanceID())) Repaint();
                }
            }
            else EditorGUILayout.HelpBox("Catalog not present in this checkout.", MessageType.Warning);

            placementPosition = EditorGUILayout.Vector3Field("World position", placementPosition);
            yaw = EditorGUILayout.Slider("Yaw", yaw, -180, 180);
            scale = EditorGUILayout.Slider("Uniform scale", scale, .1f, 6f);
            clearRadius = EditorGUILayout.Slider("Keep clear around combat entry", clearRadius, 8f, 24f);
            if (EditorGUILayout.Toggle("Draw keep-clear ring", showZone) != showZone)
            {
                showZone = !showZone;
                SceneView.RepaintAll();
            }
            using (new EditorGUI.DisabledScope(!supported))
            {
                if (GUILayout.Button("Frame battle space in Scene view"))
                    SceneView.lastActiveSceneView?.LookAt(start.position + start.forward * 6f, Quaternion.Euler(28, start.eulerAngles.y, 0), 14f);
                if (GUILayout.Button("Use Scene view pivot as placement point") && SceneView.lastActiveSceneView)
                    placementPosition = SceneView.lastActiveSceneView.pivot;
                if (GUILayout.Button("Audit stage art / Tripo"))
                    report = Audit(scene);
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || !selected))
                {
                    if (GUILayout.Button("Place visual prop (Undo supported)"))
                    {
                        try
                        {
                            var go = Place(scene, selected, placementPosition, yaw, scale, clearRadius);
                            Selection.activeGameObject = go;
                            report = "Placed " + go.name + ". Save the scene when ready.";
                        }
                        catch (InvalidOperationException ex) { report = ex.Message; }
                    }
                }
            }
            if (!string.IsNullOrEmpty(report))
                EditorGUILayout.HelpBox(report, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        void DrawZone(SceneView view)
        {
            if (!showZone || !TrySpawn(SceneManager.GetActiveScene(), out var origin))
                return;
            using (new Handles.DrawingScope(new Color(.21f, .82f, .78f, .9f)))
            {
                Handles.DrawWireDisc(origin.position, Vector3.up, clearRadius);
                Handles.DrawWireDisc(origin.position + Vector3.ProjectOnPlane(origin.forward, Vector3.up).normalized * 6f, Vector3.up, clearRadius);
                Handles.Label(origin.position + Vector3.up, "Decorative placement exclusion");
            }
        }

        public static bool TrySpawn(Scene scene, out Transform spawn)
        {
            spawn = null;
            if (!scene.IsValid() || !scene.isLoaded || (scene.name != "battleScene" && scene.name != "StormCourt")) return false;
            var roots = scene.GetRootGameObjects();
            var setup = roots.SelectMany(r => r.GetComponentsInChildren<QuickSetup>(true)).FirstOrDefault(q => q.playerStart);
            if (setup) spawn = setup.playerStart;
            else spawn = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(x => x.name == "Player start");
            return spawn;
        }

        public static GameObject Place(Scene scene, GameObject prefab, Vector3 worldPosition, float yawDegrees,
            float uniformScale, float protectedRadius)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before placing a prop.");
            if (!TrySpawn(scene, out var spawn))
                throw new InvalidOperationException("Open a supported battle scene first.");
            if (!prefab || !AssetDatabase.GetAssetPath(prefab).StartsWith(Catalog + "/", StringComparison.Ordinal))
                throw new InvalidOperationException("Select a prefab from the local Tripo catalog.");
            if (!(uniformScale >= .1f && uniformScale <= 6f && protectedRadius >= 8f && protectedRadius <= 24f) ||
                new[] { worldPosition.x, worldPosition.y, worldPosition.z, yawDegrees }.Any(v => float.IsNaN(v) || float.IsInfinity(v)))
                throw new InvalidOperationException("Enter a valid world position, angle, scale and exclusion radius.");
            if (prefab.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                prefab.GetComponentInChildren<Rigidbody>(true) || prefab.GetComponentInChildren<Rigidbody2D>(true) ||
                prefab.GetComponentInChildren<Camera>(true) || prefab.GetComponentInChildren<AudioSource>(true))
                throw new InvalidOperationException("This preset contains active systems; use a visual-only Tripo preset.");

            var p = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (!p) throw new InvalidOperationException("Prefab could not be instantiated.");
            CheckBoundsAndCommit(scene, p, spawn.position, Vector3.ProjectOnPlane(spawn.forward, Vector3.up).normalized, worldPosition, yawDegrees, uniformScale, protectedRadius);
            return p;
        }

        static void CheckBoundsAndCommit(Scene scene, GameObject prop, Vector3 spawnPoint, Vector3 forward, Vector3 position,
            float yaw, float scale, float radius)
        {
            prop.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            prop.transform.localScale *= scale;
            var rendered = prop.GetComponentsInChildren<Renderer>(false);
            if (rendered.Length == 0 || rendered.Select(r => r.bounds).Any(b => InsideFootprint(b, spawnPoint, radius) || InsideFootprint(b, spawnPoint + forward * 6f, radius)))
            {
                DestroyImmediate(prop);
                throw new InvalidOperationException("Placement cancelled: a visible mesh crosses the exclusion ring. Move it outward or reduce its size.");
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoLabel);
            var parent = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ArtRoot);
            if (!parent)
            {
                parent = new GameObject(ArtRoot);
                SceneManager.MoveGameObjectToScene(parent, scene);
                Undo.RegisterCreatedObjectUndo(parent, UndoLabel);
            }
            Undo.RegisterCreatedObjectUndo(prop, UndoLabel);
            Undo.SetTransformParent(prop.transform, parent.transform, UndoLabel);
            PrefabUtility.RecordPrefabInstancePropertyModifications(prop.transform);
            foreach (var c in prop.GetComponentsInChildren<Collider>(true))
            {
                Undo.RecordObject(c, UndoLabel);
                c.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
            foreach (var c in prop.GetComponentsInChildren<Collider2D>(true))
            {
                Undo.RecordObject(c, UndoLabel);
                c.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static bool InsideFootprint(Bounds b, Vector3 p, float r)
        {
            float x = Mathf.Max(0, Mathf.Abs(b.center.x - p.x) - b.extents.x);
            float z = Mathf.Max(0, Mathf.Abs(b.center.z - p.z) - b.extents.z);
            return x * x + z * z < r * r;
        }

        public static string Audit(Scene scene)
        {
            if (!TrySpawn(scene, out var start)) return "Not a supported battle scene.";
            var roots = scene.GetRootGameObjects();
            var renderers = roots.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            var tripo = renderers.Select(r => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(r.gameObject))
                .Where(p => !string.IsNullOrEmpty(p) && p.StartsWith(Catalog + "/", StringComparison.Ordinal))
                .Select(Path.GetFileNameWithoutExtension).GroupBy(s => s).OrderBy(g => g.Key).ToArray();
            var tripoMeshes = renderers.Select(r => {
                var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh :
                    r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                return mesh ? AssetDatabase.GetAssetPath(mesh) : "";
            }).Where(p => !string.IsNullOrEmpty(p) && p.StartsWith("Assets/TripoField/", StringComparison.Ordinal))
                .Select(Path.GetFileNameWithoutExtension).Distinct().OrderBy(n => n).ToArray();
            var broken = renderers.Where(r => r.sharedMaterials.Any(m => !m || !m.shader ||
                !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader")).ToArray();
            var art = roots.FirstOrDefault(g => g.name == ArtRoot);
            int enabledColliders = art ? art.GetComponentsInChildren<Collider>(true).Count(c => c.enabled)
                + art.GetComponentsInChildren<Collider2D>(true).Count(c => c.enabled) : 0;
            string catalog = tripo.Length == 0 ? "No Tripo prefab links found" : string.Join(", ", tripo.Select(g => g.Key));
            string issues = broken.Length == 0 ? "" : "\nInspect: " + string.Join(", ", broken.Take(10).Select(r => r.name));
            return $"{scene.name} · spawn {start.position}\n{renderers.Length} visible renderers · {broken.Length} with missing or unsupported material slots\n" +
                $"Stage Art enabled colliders: {enabledColliders}\nTripo variations (linked instances): {tripo.Length}\n" + catalog +
                $"\nTripo source meshes (including baked scene props): {tripoMeshes.Length}\n" + string.Join(", ", tripoMeshes) + issues;
        }
    }
}