using System.Collections.Generic;
using System.IO;
using UnityChan;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// タイトル画面（3D天空遺構＋魔剣を構えた主人公＋RPG風UI）とステージ景観サムネイルを生成するビルダー
public static class TitleSceneBuilder
{
    static readonly Color Obsidian = new Color(.035f, .055f, .095f, 1f);
    static readonly Color SlatePill = new Color(.065f, .100f, .155f, .84f);
    static readonly Color SlateHighlight = new Color(.13f, .20f, .29f, .95f);
    static readonly Color Gold = new Color(.90f, .76f, .44f, 1f);
    static readonly Color GoldBright = new Color(.98f, .88f, .56f, 1f);
    static readonly Color GoldDim = new Color(.68f, .57f, .34f, .55f);
    static readonly Color Celadon = new Color(.48f, .92f, .80f, 1f);
    static readonly Color Ivory = new Color(.97f, .96f, .91f, 1f);
    static readonly Color Silver = new Color(.80f, .86f, .90f, 1f);
    static readonly Color Muted = new Color(.58f, .67f, .73f, 1f);

    static Font latinFont;
    static Font displayFont;

    [MenuItem("Tools/Rebuild Title Scene")]
    public static void RebuildFromMenu() => Debug.Log(Build());

    public static string Build()
    {
        latinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        displayFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/fonts/ReggaeOne-Regular.ttf");
        if (displayFont == null) displayFont = latinFont;

        // 1. 草原遺構と雷嵐の城塞の実景観サムネイルをシーンから撮影・保存
        EnsureStageThumbnails();

        // 2. 無題シーンが既に開いている場合でも例外なく再生成できるようTitleSceneを用意
        Scene title = default;
        bool hasUntitled = false;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.path == "Assets/Scenes/TitleScene.unity") title = s;
            else if (string.IsNullOrEmpty(s.path)) hasUntitled = true;
        }

        if (title.IsValid() && title.isLoaded)
        {
            SceneManager.SetActiveScene(title);
            foreach (var root in title.GetRootGameObjects())
                Object.DestroyImmediate(root);
        }
        else if (File.Exists("Assets/Scenes/TitleScene.unity"))
        {
            title = EditorSceneManager.OpenScene("Assets/Scenes/TitleScene.unity", OpenSceneMode.Additive);
            SceneManager.SetActiveScene(title);
            foreach (var root in title.GetRootGameObjects())
                Object.DestroyImmediate(root);
        }
        else
        {
            title = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, hasUntitled ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(title);
        }

        // 3. 3D天空遺構・ライティング・主人公・魔剣・光粒を構築
        BuildShowcaseWorld();

        // 4. タイトル画面uGUIを構築
        var flow = BuildTitleCanvas();

        EditorSceneManager.SaveScene(title, "Assets/Scenes/TitleScene.unity");

        // 5. 戦闘シーン2種のナビゲーション参照を重複なく更新
        EnsureBattleSceneNavigation("Assets/Scenes/battleScene.unity", true);
        EnsureBattleSceneNavigation("Assets/Scenes/StormCourt.unity", false);

        SceneManager.SetActiveScene(title);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/TitleScene.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/battleScene.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/StormCourt.unity", true)
        };
        Selection.activeGameObject = flow.gameObject;
        return "Rebuilt TitleScene with 3D sky-ruins diorama, weapon-ready heroine, stage thumbnails, and RPG UI.";
    }

    static void EnsureStageThumbnails()
    {
        const string resourceDir = "Assets/Resources/UI";
        if (!Directory.Exists(resourceDir))
            Directory.CreateDirectory(resourceDir);

        CaptureSceneThumbnail(
            "Assets/Scenes/battleScene.unity",
            resourceDir + "/StageThumb_Meadow.png",
            new Vector3(-3.2f, 2.35f, -9.4f),
            new Vector3(.6f, 2.25f, 9.5f),
            43f);

        CaptureSceneThumbnail(
            "Assets/Scenes/StormCourt.unity",
            resourceDir + "/StageThumb_Storm.png",
            new Vector3(-7.4f, 4.5f, -14.2f),
            new Vector3(.4f, 2.4f, 8.8f),
            45f);

        AssetDatabase.Refresh();
        foreach (var path in new[] { resourceDir + "/StageThumb_Meadow.png", resourceDir + "/StageThumb_Storm.png" })
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
        }
    }

    static void CaptureSceneThumbnail(string scenePath, string outputPath, Vector3 camPos, Vector3 lookTarget, float fov)
    {
        if (!File.Exists(scenePath)) return;
        Scene activeBefore = SceneManager.GetActiveScene();
        bool alreadyOpen = false;
        Scene targetScene = default;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.path == scenePath) { alreadyOpen = true; targetScene = s; break; }
        }
        if (!alreadyOpen)
            targetScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

        // 他シーンのオブジェクトがサムネイルに写り込まないよう一時非表示化
        var temporarilyHidden = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s == targetScene || !s.isLoaded) continue;
            foreach (var r in s.GetRootGameObjects())
            {
                if (r.activeSelf) { r.SetActive(false); temporarilyHidden.Add(r); }
            }
        }

        SceneManager.SetActiveScene(targetScene);

        const int width = 640;
        const int height = 360;
        var camGo = new GameObject("Thumbnail Capture Camera", typeof(Camera));
        SceneManager.MoveGameObjectToScene(camGo, targetScene);
        var cam = camGo.GetComponent<Camera>();
        cam.fieldOfView = fov;
        cam.nearClipPlane = .2f;
        cam.farClipPlane = 900f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.transform.position = camPos;
        cam.transform.LookAt(lookTarget);
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();

        var prevRt = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(outputPath, tex.EncodeToPNG());

        RenderTexture.active = prevRt;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);

        foreach (var hidden in temporarilyHidden)
            if (hidden != null) hidden.SetActive(true);

        if (activeBefore.IsValid())
            SceneManager.SetActiveScene(activeBefore);
        if (!alreadyOpen)
            EditorSceneManager.CloseScene(targetScene, true);
    }

    static void BuildShowcaseWorld()
    {
        // 空と環境設定（エディター上でもすぐ美しい空が見えるよう初期設定）
        var daySky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Environment/DaylightSky.mat");
        if (daySky != null) RenderSettings.skybox = daySky;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(.68f, .84f, .92f);
        RenderSettings.fogDensity = .0045f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.68f, .80f, .93f);
        RenderSettings.ambientEquatorColor = new Color(.64f, .70f, .70f);
        RenderSettings.ambientGroundColor = new Color(.36f, .40f, .31f);

        var worldRoot = new GameObject("Title Sanctuary World");
        var showcase = worldRoot.AddComponent<TitleShowcaseStage>();

        // メインカメラ（右側に主人公、左奥に空と遺構を収めるキービジュアル構図）
        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = new Color(.62f, .80f, .92f);
        cam.nearClipPlane = .15f;
        cam.farClipPlane = 800f;
        var camData = camGo.GetComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

        showcase.stageCamera = cam;
        showcase.titleCamPos = new Vector3(.08f, 1.18f, -5.65f);
        showcase.titleCamEuler = new Vector3(1.6f, -3.2f, 0f);
        showcase.titleFov = 31.5f;
        showcase.lobbyCamPos = new Vector3(.52f, 1.16f, -5.95f);
        showcase.lobbyCamEuler = new Vector3(1.8f, .2f, 0f);
        showcase.lobbyFov = 33f;
        cam.transform.SetPositionAndRotation(showcase.titleCamPos, Quaternion.Euler(showcase.titleCamEuler));
        cam.fieldOfView = showcase.titleFov;

        // 3点ライティング（太陽光キーライト＋空色のフィルライト＋輪郭を立てるリムライト）
        var sunGo = new GameObject("Sun Light", typeof(Light));
        sunGo.transform.SetParent(worldRoot.transform, false);
        sunGo.transform.rotation = Quaternion.Euler(34f, -146f, 0f);
        var sun = sunGo.GetComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, .95f, .84f);
        sun.intensity = 1.12f;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;
        showcase.sunLight = sun;

        var fillGo = new GameObject("Character Fill Light", typeof(Light));
        fillGo.transform.SetParent(worldRoot.transform, false);
        fillGo.transform.position = new Vector3(1.6f, 1.55f, -4.4f);
        var fill = fillGo.GetComponent<Light>();
        fill.type = LightType.Point;
        fill.range = 8f;
        fill.color = new Color(.76f, .88f, 1f);
        fill.intensity = .65f;
        showcase.fillLight = fill;

        var rimGo = new GameObject("Character Rim Light", typeof(Light));
        rimGo.transform.SetParent(worldRoot.transform, false);
        rimGo.transform.position = new Vector3(1.35f, 1.85f, -1.55f);
        var rim = rimGo.GetComponent<Light>();
        rim.type = LightType.Point;
        rim.range = 6.5f;
        rim.color = new Color(1f, .90f, .68f);
        rim.intensity = 1.35f;
        showcase.rimLight = rim;

        var swordLightGo = new GameObject("Sword Elemental Light", typeof(Light));
        swordLightGo.transform.SetParent(worldRoot.transform, false);
        swordLightGo.transform.position = new Vector3(.45f, 1.25f, -2.85f);
        var swordLight = swordLightGo.GetComponent<Light>();
        swordLight.type = LightType.Point;
        swordLight.range = 4.6f;
        swordLight.color = new Color(1f, .55f, .22f);
        swordLight.intensity = .65f;
        showcase.swordBurstLight = swordLight;

        // 石畳テラスと遠景の草原遺構を配置
        BuildSanctuaryScenery(worldRoot.transform, showcase);

        // 主人公（揺れものSpringBone付きUnityChan）と魔剣を配置
        BuildHeroAndMagicSword(worldRoot.transform, showcase);

        // 空中に舞う少量の光粒パーティクル
        showcase.ambientMotes = BuildAmbientMotes(worldRoot.transform);
    }

    static void BuildSanctuaryScenery(Transform parent, TitleShowcaseStage showcase)
    {
        var scenery = new GameObject("Sky Ruins Scenery").transform;
        scenery.SetParent(parent, false);

        Material solarMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TempleField/MeadowMaterials/SolarAtlas.mat");
        Material groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TempleField/MeadowMaterials/MeadowGround.mat");
        Material leavesMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TempleField/MeadowMaterials/Leaves.mat");
        Material columnMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TempleField/MeadowMaterials/TempleColumnColor.mat");
        Material steleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TempleField/MeadowMaterials/SunSteleColor.mat");

        // 手前の天空テラス床（コンパス星紋の石畳）
        SpawnProp(scenery, "Assets/TempleField/Models/StarPaving4.fbx", new Vector3(.55f, 0f, -2.55f), Vector3.zero, Vector3.one * 1.25f, solarMat);
        for (int gx = -2; gx <= 2; gx++)
        {
            for (int gz = -2; gz <= 1; gz++)
            {
                if (gx == 0 && gz == -1) continue;
                SpawnProp(scenery, "Assets/TempleField/Models/Paving4.fbx",
                    new Vector3(.55f + gx * 4.0f, -.01f, -2.55f + gz * 4.0f), Vector3.zero, Vector3.one, solarMat);
            }
        }

        // テラス縁の低い石欄干（左奥の空と遺構が広く抜けるよう配置）
        SpawnProp(scenery, "Assets/TempleField/Models/Parapet4.fbx", new Vector3(-4.6f, -.18f, 2.4f), new Vector3(0f, 10f, 0f), new Vector3(.95f, .65f, .95f), solarMat);
        SpawnProp(scenery, "Assets/TempleField/Models/Parapet4.fbx", new Vector3(4.3f, -.18f, 2.4f), new Vector3(0f, -10f, 0f), new Vector3(.95f, .65f, .95f), solarMat);
        SpawnProp(scenery, "Assets/TempleField/Models/FallenDrums.fbx", new Vector3(3.15f, 0f, 1.15f), new Vector3(0f, -35f, 0f), Vector3.one * .72f, solarMat);

        // 左奥〜中奥に広がる天空の草原遺構（青空の下に太陽環の祭壇・列柱廊・浮島・木々が抜ける構図）
        SpawnProp(scenery, "Assets/TempleField/Models/RollingMeadow.fbx", new Vector3(-5.5f, -4.2f, 34f), new Vector3(0f, 165f, 0f), new Vector3(.42f, .30f, .42f), groundMat);
        SpawnProp(scenery, "Assets/TempleField/Models/LimestoneBluff.fbx", new Vector3(-16.5f, -2.8f, 34f), new Vector3(0f, 28f, 0f), Vector3.one * 1.35f, solarMat);
        SpawnProp(scenery, "Assets/TempleField/Models/LimestoneBluff.fbx", new Vector3(13.5f, -3.2f, 36f), new Vector3(0f, -42f, 0f), Vector3.one * 1.25f, solarMat);

        // 象徴的な太陽の環モニュメントと石造アーチ群（Tripo製アニメ調アセットで左奥の空を彩る）
        SpawnProp(scenery, "Assets/TempleField/Models/Terrace4.fbx", new Vector3(-5.2f, .45f, 28.0f), new Vector3(0f, 14f, 0f), new Vector3(2.2f, 1.2f, 2.2f), solarMat);
        SpawnProp(scenery, "Assets/TempleField/Models/Stairs8.fbx", new Vector3(-4.6f, -.15f, 24.2f), new Vector3(0f, 14f, 0f), Vector3.one * .90f, solarMat);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/SolarReliquary.prefab", new Vector3(-5.2f, 1.05f, 28.5f), new Vector3(0f, 194f, 0f), Vector3.one * 1.05f, null);
        SpawnProp(scenery, "Assets/TempleField/Models/Arcade6.fbx", new Vector3(-10.2f, .95f, 29.8f), new Vector3(0f, 26f, 0f), Vector3.one * .95f, solarMat);
        SpawnProp(scenery, "Assets/TempleField/Models/ProcessionArch.fbx", new Vector3(-.4f, .85f, 30.5f), new Vector3(0f, -12f, 0f), Vector3.one * .92f, solarMat);
        SpawnProp(scenery, "Assets/Art/TempleColumn.fbx", new Vector3(-8.0f, .95f, 26.2f), Vector3.zero, Vector3.one * .95f, columnMat);
        SpawnProp(scenery, "Assets/Art/SunStele.fbx", new Vector3(-2.2f, .85f, 25.8f), new Vector3(0f, -20f, 0f), Vector3.one * .95f, steleMat);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/RuinedMossPillar.prefab", new Vector3(5.8f, .55f, 26.5f), new Vector3(0f, 32f, 0f), Vector3.one * .95f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/AncientStoneLantern.prefab", new Vector3(-6.8f, .55f, 23.5f), new Vector3(0f, 18f, 0f), Vector3.one * .82f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/GuardianShrineStatue.prefab", new Vector3(2.8f, .45f, 24.2f), new Vector3(0f, 165f, 0f), Vector3.one * .95f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/MossyBoulderCluster.prefab", new Vector3(-12.2f, .2f, 25.5f), new Vector3(0f, 25f, 0f), Vector3.one * 1.35f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/MossyBoulderCluster.prefab", new Vector3(7.4f, .1f, 25.2f), new Vector3(0f, -45f, 0f), Vector3.one * 1.25f, null);

        // 手前テラスの小物演出（主人公のシルエットと左UIを邪魔せずRPG世界の奥行きを添える）
        SpawnProp(scenery, "Assets/TripoField/Prefabs/StoneBrazier.prefab", new Vector3(-2.45f, 0f, 1.55f), new Vector3(0f, 18f, 0f), Vector3.one * .72f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/StoneBrazier.prefab", new Vector3(2.85f, 0f, 1.35f), new Vector3(0f, -24f, 0f), Vector3.one * .70f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/AncientAmphoraCluster.prefab", new Vector3(2.38f, 0f, .25f), new Vector3(0f, -35f, 0f), Vector3.one * .76f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/RuinedStoneBench.prefab", new Vector3(-4.2f, 0f, 1.4f), new Vector3(0f, 190f, 0f), Vector3.one * .82f, null);

        // 風に佇むアニメ調の木々
        SpawnProp(scenery, "Assets/TripoField/Prefabs/AnimeOakTree.prefab", new Vector3(-14.2f, .4f, 31.5f), new Vector3(0f, 40f, 0f), Vector3.one * .96f, null);
        SpawnProp(scenery, "Assets/TripoField/Prefabs/AnimeOakTree.prefab", new Vector3(9.4f, .3f, 31.5f), new Vector3(0f, -55f, 0f), Vector3.one * .92f, null);

        // 風になびく草花・花茂みと遠景の旗（手前の石畳縁で優しく揺れ、視界を塞がないスケール）
        Vector3[] grassSpots =
        {
            new Vector3(-1.95f, -.06f, 1.35f),
            new Vector3(-.85f, -.08f, 1.65f),
            new Vector3(1.85f, -.06f, 1.25f),
            new Vector3(2.55f, -.06f, .55f),
            new Vector3(-2.75f, -.06f, .55f)
        };
        for (int i = 0; i < grassSpots.Length; i++)
        {
            string model = (i % 2 == 0)
                ? "Assets/TempleField/Models/MeadowGrassLow.fbx"
                : "Assets/TempleField/Models/StarDaisyDrift.fbx";
            var g = SpawnProp(scenery, model, grassSpots[i], new Vector3(0f, i * 47f, 0f), Vector3.one * .68f, leavesMat);
            if (g != null) showcase.swayingFoliage.Add(g);
        }

        var bushL = SpawnProp(scenery, "Assets/TripoField/Prefabs/AnimeFlowerBush.prefab", new Vector3(-3.35f, -.06f, 1.85f), new Vector3(0f, 30f, 0f), Vector3.one * .58f, null);
        if (bushL != null) showcase.swayingFoliage.Add(bushL);
        var bushR = SpawnProp(scenery, "Assets/TripoField/Prefabs/AnimeFlowerBush.prefab", new Vector3(3.35f, -.06f, 1.75f), new Vector3(0f, -50f, 0f), Vector3.one * .56f, null);
        if (bushR != null) showcase.swayingFoliage.Add(bushR);

        var banner = SpawnProp(scenery, "Assets/TripoField/Prefabs/SanctuaryBanner.prefab",
            new Vector3(-8.6f, .45f, 22.8f), new Vector3(0f, 204f, 0f), Vector3.one * .80f, null);
        if (banner != null) showcase.swayingFoliage.Add(banner);
    }

    static Transform SpawnProp(Transform parent, string assetPath, Vector3 pos, Vector3 euler, Vector3 scale, Material primaryMat, Material secondaryMat = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null) return null;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.SetParent(parent, false);
        inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
        inst.transform.localScale = scale;

        foreach (var col in inst.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(col);

        if (primaryMat != null)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (secondaryMat != null && mats[i] != null && mats[i].name.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        mats[i] = secondaryMat;
                    else if (mats[i] == null || mats[i].shader.name.Contains("InternalError") || mats[i].name.StartsWith("Lit"))
                        mats[i] = (i > 0 && secondaryMat != null) ? secondaryMat : primaryMat;
                }
                r.sharedMaterials = mats;
            }
        }
        return inst.transform;
    }

    static void BuildHeroAndMagicSword(Transform parent, TitleShowcaseStage showcase)
    {
        var heroAnchor = new GameObject("Showcase Hero").transform;
        heroAnchor.SetParent(parent, false);
        showcase.heroRoot = heroAnchor;
        showcase.titleHeroPos = new Vector3(.60f, 0f, -2.65f);
        showcase.titleHeroYaw = 204f;
        showcase.lobbyHeroPos = new Vector3(.48f, 0f, -2.65f);
        showcase.lobbyHeroYaw = 194f;
        heroAnchor.SetPositionAndRotation(showcase.titleHeroPos, Quaternion.Euler(0f, showcase.titleHeroYaw, 0f));

        // 髪・ツインテール・スカートの揺れもの(SpringBone)を備えたUnityChanを配置し、ゲームと同じAnimatorControllerを設定
        var charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UnityChan/Prefabs/unitychan_dynamic.prefab");
        if (charPrefab == null)
            charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/unitychan Variant.prefab");

        if (charPrefab != null)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(charPrefab);
            model.transform.SetParent(heroAnchor, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/animetors/Sample Animator Controller.controller");
            var anim = model.GetComponent<Animator>();
            if (anim != null && controller != null)
                anim.runtimeAnimatorController = controller;

            // 画面左下にデバッグGUIを描画するサンプルスクリプトを無効化
            foreach (var mb in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string n = mb.GetType().Name;
                if (n == "RandomWind" || n == "IdleChanger" || n == "FaceUpdate" || n == "IKCtrlRightHand")
                    mb.enabled = false;
            }
        }

        // 2つの属性紋章宝玉を備えた魔剣モデルを構築
        var swordPivot = new GameObject("Elemental Magic Sword").transform;
        swordPivot.SetParent(parent, false);
        swordPivot.position = heroAnchor.position + new Vector3(-.28f, 1.02f, -.12f);
        showcase.swordRoot = swordPivot;

        Mesh taperMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/materials/BattleScenery/Faceted Taper.asset");
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

        var goldMetal = new Material(urpLit) { name = "Sword Antique Gold", color = new Color(.84f, .68f, .36f) };
        goldMetal.SetFloat("_Metallic", .72f);
        goldMetal.SetFloat("_Smoothness", .68f);

        var darkGrip = new Material(urpLit) { name = "Sword Grip", color = new Color(.14f, .16f, .22f) };
        darkGrip.SetFloat("_Smoothness", .35f);

        var bladeMat = new Material(urpLit) { name = "Sword Crystal Blade", color = new Color(.90f, .95f, 1f) };
        bladeMat.SetFloat("_Metallic", .35f);
        bladeMat.SetFloat("_Smoothness", .85f);
        bladeMat.EnableKeyword("_EMISSION");
        bladeMat.SetColor("_EmissionColor", new Color(.55f, .85f, .95f) * 1.1f);

        var gemMat1 = new Material(urpLit) { name = "Primary Crest Gem", color = ElementUtil.GetColor(Element.Fire) };
        gemMat1.EnableKeyword("_EMISSION");
        gemMat1.SetColor("_EmissionColor", ElementUtil.GetColor(Element.Fire) * 2.5f);

        var gemMat2 = new Material(urpLit) { name = "Secondary Crest Gem", color = ElementUtil.GetColor(Element.Wind) };
        gemMat2.EnableKeyword("_EMISSION");
        gemMat2.SetColor("_EmissionColor", ElementUtil.GetColor(Element.Wind) * 2.5f);

        // 柄（グリップ＋ポメル）
        SwordPart("Grip", swordPivot, PrimitiveType.Cylinder, null, new Vector3(0f, 0f, -.08f), new Vector3(90f, 0f, 0f), new Vector3(.028f, .095f, .028f), darkGrip);
        SwordPart("Pommel", swordPivot, PrimitiveType.Sphere, taperMesh, new Vector3(0f, 0f, -.19f), new Vector3(-90f, 0f, 0f), new Vector3(.036f, .06f, .036f), goldMetal);

        // 古金属の鍔（クロスガード）
        SwordPart("Crossguard Center", swordPivot, PrimitiveType.Cube, null, new Vector3(0f, 0f, .03f), new Vector3(0f, 0f, 45f), new Vector3(.065f, .065f, .042f), goldMetal);
        SwordPart("Crossguard Wing L", swordPivot, PrimitiveType.Cube, taperMesh, new Vector3(-.03f, 0f, .035f), new Vector3(0f, 0f, 90f), new Vector3(.026f, .16f, .022f), goldMetal);
        SwordPart("Crossguard Wing R", swordPivot, PrimitiveType.Cube, taperMesh, new Vector3(.03f, 0f, .035f), new Vector3(0f, 0f, -90f), new Vector3(.026f, .16f, .022f), goldMetal);

        // 刀身（先細りの多面クリスタルブレード）
        var blade = SwordPart("Crystal Blade", swordPivot, PrimitiveType.Cube, taperMesh,
            new Vector3(0f, 0f, .06f), new Vector3(90f, 0f, 0f),
            taperMesh != null ? new Vector3(.048f, .96f, .016f) : new Vector3(.055f, .016f, .96f), bladeMat);
        if (taperMesh == null) blade.transform.localPosition = new Vector3(0f, 0f, .54f);
        showcase.bladeRenderer = blade;

        // 刀身背面のゴールドスパイン
        SwordPart("Blade Spine", swordPivot, PrimitiveType.Cube, null, new Vector3(0f, 0f, .24f), Vector3.zero, new Vector3(.020f, .022f, .38f), goldMetal);

        // 鍔の左右に輝く「第1属性」「第2属性」二つの紋章コア宝玉
        showcase.primaryGemRenderer = SwordPart("Primary Element Core", swordPivot, PrimitiveType.Sphere, taperMesh,
            new Vector3(-.052f, .018f, .05f), new Vector3(90f, 0f, 0f), new Vector3(.026f, .055f, .026f), gemMat1);
        showcase.secondaryGemRenderer = SwordPart("Secondary Element Core", swordPivot, PrimitiveType.Sphere, taperMesh,
            new Vector3(.052f, -.018f, .05f), new Vector3(90f, 0f, 0f), new Vector3(.026f, .055f, .026f), gemMat2);

        // 属性変更時に弾ける光の粒子エミッター
        showcase.swordBurstParticles = BuildSwordBurstParticles(swordPivot);
    }

    static Renderer SwordPart(string name, Transform parent, PrimitiveType fallback, Mesh customMesh, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject go;
        if (customMesh != null)
        {
            go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = customMesh;
        }
        else
        {
            go = GameObject.CreatePrimitive(fallback);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    static ParticleSystem BuildAmbientMotes(Transform parent)
    {
        var go = new GameObject("Floating Light Motes");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(.2f, .8f, -1.8f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 28;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.08f, .22f);
        main.startSize = new ParticleSystem.MinMaxCurve(.022f, .052f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, .93f, .68f, .75f),
            new Color(.58f, .96f, .86f, .68f));

        var emission = ps.emission;
        emission.rateOverTime = 4.5f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(4.8f, 2.2f, 3.6f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-.14f, -.03f);
        vel.y = new ParticleSystem.MinMaxCurve(.05f, .16f);
        vel.z = new ParticleSystem.MinMaxCurve(-.05f, .05f);

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.85f, .25f), new GradientAlphaKey(.85f, .75f), new GradientAlphaKey(0f, 1f) });
        colOverLife.color = grad;

        ConfigureParticleMaterial(go.GetComponent<ParticleSystemRenderer>());
        return ps;
    }

    static ParticleSystem BuildSwordBurstParticles(Transform swordPivot)
    {
        var go = new GameObject("Sword Element Burst");
        go.transform.SetParent(swordPivot, false);
        go.transform.localPosition = new Vector3(0f, 0f, .42f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.32f, .62f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.45f, 1.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(.028f, .065f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = .06f;
        shape.length = .65f;

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.7f, .45f), new GradientAlphaKey(0f, 1f) });
        colOverLife.color = grad;

        ConfigureParticleMaterial(go.GetComponent<ParticleSystemRenderer>());
        return ps;
    }

    static void ConfigureParticleMaterial(ParticleSystemRenderer psr)
    {
        if (psr == null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader) { name = "Mote Particle" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, .96f, .86f, .9f));
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
        psr.sharedMaterial = mat;
        psr.shadowCastingMode = ShadowCastingMode.Off;
    }

    static SceneFlowUI BuildTitleCanvas()
    {
        var flow = CreateFlowCanvas(true);
        flow.displayFont = displayFont;
        Transform p = flow.content.transform;

        // 左側のロゴ・ボタン背後にのみ柔らかい暗グラデーションを敷き、中央〜右の空・遺構・主人公を一枚の絵として見せる
        var leftShade = Rect("Left Key Visual Shade", p, new Vector2(-470f, 0f), new Vector2(740f, 940f)).gameObject.AddComponent<ElementCrestGraphic>();
        leftShade.shape = ElementCrestGraphic.ShapeKind.HorizontalGradientLeft;
        leftShade.color = new Color(.018f, .032f, .068f, .70f);
        leftShade.raycastTarget = false;

        var bottomShade = Panel("Bottom Subtle Vignette", p, new Vector2(0f, -404f), new Vector2(1640f, 104f), new Color(.015f, .028f, .060f, .64f));
        bottomShade.raycastTarget = false;

        // ロゴ背後の淡い古代太陽紋章（主張しすぎず世界観を支える）
        var bgSeal = Rect("Logo Watermark Seal", p, new Vector2(-650f, 154f), new Vector2(280f, 280f)).gameObject.AddComponent<ElementCrestGraphic>();
        bgSeal.shape = ElementCrestGraphic.ShapeKind.MedallionSeal;
        bgSeal.stroke = 1.8f;
        bgSeal.color = new Color(.90f, .78f, .46f, .14f);
        bgSeal.raycastTarget = false;

        // サブタイトル・ゲームタイトルロゴ
        Pip(p, "Chapter Pip", -706f, 274f, 12f, GoldBright);
        Label("Chapter", p, "FOUR ELEMENTS. ONE BLADE.", new Vector2(-384f, 274f), new Vector2(610f, 34f), 19, GoldBright, displayFont, TextAnchor.MiddleLeft, true);

        var titleText = Label("Title", p, "ELEMENT\nSHIFT", new Vector2(-406f, 128f), new Vector2(630f, 226f), 88, Ivory, displayFont, TextAnchor.MiddleLeft, true);
        titleText.lineSpacing = .94f;

        // ロゴ下の金飾り線＋4属性の極小紋章
        Panel("Logo Gold Rule L", p, new Vector2(-602f, 2f), new Vector2(228f, 2f), Gold);
        Element[] elems = { Element.Fire, Element.Ice, Element.Lightning, Element.Wind };
        for (int i = 0; i < 4; i++)
        {
            var icon = Rect("Mini Element " + elems[i], p, new Vector2(-462f + i * 30f, 2f), new Vector2(20f, 20f)).gameObject.AddComponent<ElementCrestGraphic>();
            icon.SetElement(elems[i], ElementUtil.GetColor(elems[i]));
            icon.raycastTarget = false;
        }
        Panel("Logo Gold Rule R", p, new Vector2(-248f, 2f), new Vector2(180f, 2f), GoldDim);

        Label("Description", p, "Equip two elements before battle.\nThe order of your strikes determines the reaction.",
            new Vector2(-416f, -58f), new Vector2(610f, 68f), 19, Silver, latinFont, TextAnchor.MiddleLeft, true);

        // 主操作ボタン：「出撃準備へ」（最も押したくなる黄金紋章CTA）
        flow.primaryButton = BuildPrimaryStartButton(p, new Vector2(-468f, -186f), new Vector2(496f, 86f), flow);

        // 副操作ボタン群：左下端にコンパクトにまとめる（操作方法 / 設定 / 言語切替）
        BuildUtilityButton("How To Play", p, "HOW TO PLAY", new Vector2(-622f, -378f), new Vector2(188f, 46f), flow.ToggleHelp);
        BuildUtilityButton("Title Settings", p, "SETTINGS", new Vector2(-420f, -378f), new Vector2(188f, 46f), null);
        BuildUtilityButton("Title Language", p, "EN / 日本語", new Vector2(-218f, -378f), new Vector2(188f, 46f), flow.ToggleLanguage);

        // 右下端の控えめなステータス・デバイス案内
        flow.status = Label("Status", p, "READY WHEN YOU ARE", new Vector2(452f, -366f), new Vector2(560f, 26f), 15, Ivory, latinFont, TextAnchor.MiddleRight, true);
        Label("Navigation Hint", p, "MOUSE / KEYBOARD / CONTROLLER", new Vector2(452f, -392f), new Vector2(560f, 24f), 14, Silver, latinFont, TextAnchor.MiddleRight, true);

        // 操作方法オーバーレイ（世界観に合わせた石板＋金縁デザイン）
        BuildHelpOverlay(flow);
        BuildCurtain(flow);
        return flow;
    }

    static Button BuildPrimaryStartButton(Transform parent, Vector2 pos, Vector2 size, SceneFlowUI flow)
    {
        var root = Rect("Start Battle", parent, pos, size);

        var face = Rect("Face", root, Vector2.zero, size).gameObject.AddComponent<ElementCrestGraphic>();
        face.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        face.cut = 16f;
        face.color = Gold;
        face.raycastTarget = true;

        var outer = Rect("Outer Frame", root, Vector2.zero, size).gameObject.AddComponent<ElementCrestGraphic>();
        outer.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        outer.cut = 16f;
        outer.stroke = 2.6f;
        outer.color = new Color(1f, .96f, .78f, .95f);
        outer.raycastTarget = false;

        var inner = Rect("Inner Filigree", root, Vector2.zero, size - new Vector2(14f, 14f)).gameObject.AddComponent<ElementCrestGraphic>();
        inner.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        inner.cut = 12f;
        inner.stroke = 1.3f;
        inner.color = new Color(.22f, .15f, .04f, .45f);
        inner.raycastTarget = false;

        // ボタン左側の太陽・元素紋章（押下時に短く発光・回転する）
        var sealRoot = Rect("Orbiting Element Emblem", root, new Vector2(-184f, 0f), new Vector2(52f, 52f));
        var seal = sealRoot.gameObject.AddComponent<ElementCrestGraphic>();
        seal.shape = ElementCrestGraphic.ShapeKind.MedallionSeal;
        seal.stroke = 2.1f;
        seal.color = Obsidian;
        seal.raycastTarget = false;
        flow.emblem = sealRoot;

        // 押下時の紋章発光フラッシュレイヤー
        var flashRoot = Rect("Crest Flash", root, Vector2.zero, size + new Vector2(20f, 20f));
        var flashGroup = flashRoot.gameObject.AddComponent<CanvasGroup>();
        flashGroup.alpha = 0f;
        flashGroup.blocksRaycasts = false;
        var flashFill = Rect("Flash Glow", flashRoot, Vector2.zero, size + new Vector2(12f, 12f)).gameObject.AddComponent<ElementCrestGraphic>();
        flashFill.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        flashFill.cut = 18f;
        flashFill.color = new Color(.88f, 1f, .95f, .92f);
        flashFill.raycastTarget = false;
        var flashRing = Rect("Flash Seal", flashRoot, new Vector2(-184f, 0f), new Vector2(96f, 96f)).gameObject.AddComponent<BattleRingGraphic>();
        flashRing.thickness = .12f;
        flashRing.color = Celadon;
        flashRing.raycastTarget = false;
        flow.crestFlash = flashGroup;

        var startLbl = Label("Label", root, "PREPARE LOADOUT", new Vector2(12f, 0f), new Vector2(344f, 56f), 29, Obsidian, displayFont, TextAnchor.MiddleCenter, false);
        startLbl.horizontalOverflow = HorizontalWrapMode.Overflow;
        Label("Arrow", root, "▶", new Vector2(202f, 0f), new Vector2(36f, 44f), 24, Obsidian, displayFont, TextAnchor.MiddleCenter, false);

        var focus = BuildFocusReticle(root, size.x + 10f, size.y + 10f);
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        var motion = root.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = face;
        motion.normal = Gold;
        motion.highlighted = GoldBright;
        motion.focusFrame = focus;
        UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick, flow.StartBattle);
        return button;
    }

    static Button BuildUtilityButton(string name, Transform parent, string caption, Vector2 pos, Vector2 size, UnityAction action)
    {
        var root = Rect(name, parent, pos, size);
        var face = Rect("Face", root, Vector2.zero, size).gameObject.AddComponent<ElementCrestGraphic>();
        face.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        face.cut = 9f;
        face.color = SlatePill;
        face.raycastTarget = true;

        var border = Rect("Border", root, Vector2.zero, size).gameObject.AddComponent<ElementCrestGraphic>();
        border.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        border.cut = 9f;
        border.stroke = 1.4f;
        border.color = GoldDim;
        border.raycastTarget = false;

        Label("Label", root, caption, Vector2.zero, size - new Vector2(20f, 4f), 18, Ivory, latinFont, TextAnchor.MiddleCenter, true);

        var focus = BuildFocusReticle(root, size.x + 8f, size.y + 8f);
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        var motion = root.gameObject.AddComponent<MenuButtonMotion>();
        motion.targetGraphic = face;
        motion.normal = SlatePill;
        motion.highlighted = SlateHighlight;
        motion.focusFrame = focus;
        if (action != null)
            UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }

    static void BuildHelpOverlay(SceneFlowUI flow)
    {
        flow.help = Group("How To Play Overlay", flow.transform);
        var shade = Panel("Backdrop", flow.help.transform, Vector2.zero, new Vector2(1640f, 940f), new Color(.01f, .02f, .04f, .84f));
        shade.raycastTarget = true;

        var card = Rect("Help Card", flow.help.transform, Vector2.zero, new Vector2(920f, 600f));
        var cardFill = Rect("Card Fill", card, Vector2.zero, new Vector2(920f, 600f)).gameObject.AddComponent<ElementCrestGraphic>();
        cardFill.shape = ElementCrestGraphic.ShapeKind.ChamferBox;
        cardFill.cut = 18f;
        cardFill.color = new Color(.045f, .072f, .118f, .97f);
        cardFill.raycastTarget = false;

        var cardRim = Rect("Card Rim", card, Vector2.zero, new Vector2(920f, 600f)).gameObject.AddComponent<ElementCrestGraphic>();
        cardRim.shape = ElementCrestGraphic.ShapeKind.ChamferOutline;
        cardRim.cut = 18f;
        cardRim.stroke = 2.4f;
        cardRim.color = Gold;
        cardRim.raycastTarget = false;

        Label("Heading", flow.help.transform, "MASTER THE ELEMENTS", new Vector2(0f, 222f), new Vector2(780f, 64f), 34, GoldBright, displayFont, TextAnchor.MiddleCenter, true);
        Panel("Help Rule", flow.help.transform, new Vector2(0f, 182f), new Vector2(780f, 1.5f), GoldDim);
        Label("Controls", flow.help.transform, UiLanguage.EnglishControls, new Vector2(0f, -10f), new Vector2(780f, 310f), 20, Ivory, latinFont, TextAnchor.MiddleLeft, true);

        BuildUtilityButton("Close Help", flow.help.transform, "BACK TO TITLE", new Vector2(0f, -226f), new Vector2(360f, 56f), flow.ToggleHelp);
        flow.help.gameObject.SetActive(false);
    }

    static void EnsureBattleSceneNavigation(string scenePath, bool ensureQuickSetup)
    {
        if (!File.Exists(scenePath)) return;
        var battle = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(battle);

        bool hasSetup = false;
        SceneFlowUI existingNav = null;
        EventSystem existingEs = null;
        foreach (var root in battle.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<QuickSetup>(true) != null) hasSetup = true;
            if (existingNav == null) existingNav = root.GetComponentInChildren<SceneFlowUI>(true);
            if (existingEs == null) existingEs = root.GetComponentInChildren<EventSystem>(true);
        }

        if (ensureQuickSetup && !hasSetup)
        {
            var setup = new GameObject("Battle Setup").AddComponent<QuickSetup>();
            setup.hudFont = displayFont;
        }

        if (existingNav == null)
        {
            var navigation = CreateFlowCanvas(false, existingEs == null);
            navigation.displayFont = displayFont;
            navigation.primaryButton = BuildUtilityButton("Return To Title", navigation.content.transform, "← TITLE",
                new Vector2(661f, 348f), new Vector2(180f, 48f), navigation.ReturnToTitle);
            BuildCurtain(navigation);
        }
        else
        {
            existingNav.displayFont = displayFont;
            EditorUtility.SetDirty(existingNav);
        }

        EditorSceneManager.SaveScene(battle);
        EditorSceneManager.CloseScene(battle, true);
    }

    static SceneFlowUI CreateFlowCanvas(bool title, bool createEventSystem = true)
    {
        var go = new GameObject(title ? "Title UI" : "Battle Navigation",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        go.GetComponent<Canvas>().sortingOrder = title ? 0 : 50;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var flow = go.AddComponent<SceneFlowUI>();
        flow.titleScreen = title;
        flow.content = Group("Content", go.transform);
        if (createEventSystem)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        return flow;
    }

    static void BuildCurtain(SceneFlowUI flow)
    {
        var i = Panel("Transition Fade", flow.transform, Vector2.zero, new Vector2(1600f, 900f), Obsidian);
        i.rectTransform.anchorMin = Vector2.zero;
        i.rectTransform.anchorMax = Vector2.one;
        i.rectTransform.sizeDelta = Vector2.zero;
        i.raycastTarget = true;
        flow.curtain = i.gameObject.AddComponent<CanvasGroup>();
        flow.curtain.alpha = 0f;
        flow.curtain.blocksRaycasts = false;
    }

    static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = go.GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.sizeDelta = size;
        r.anchoredPosition = position;
        return r;
    }

    static Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        var r = Rect(name, parent, position, size);
        var i = r.gameObject.AddComponent<Image>();
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    static void Pip(Transform parent, string name, float x, float y, float size, Color tint)
    {
        var g = Rect(name, parent, new Vector2(x, y), new Vector2(size, size)).gameObject.AddComponent<ElementCrestGraphic>();
        g.shape = ElementCrestGraphic.ShapeKind.DiamondPip;
        g.color = tint;
        g.raycastTarget = false;
    }

    static Text Label(string name, Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, Color color,
        Font useFont, TextAnchor align, bool shadow)
    {
        var r = Rect(name, parent, pos, size);
        var t = r.gameObject.AddComponent<Text>();
        t.font = useFont != null ? useFont : latinFont;
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (shadow)
        {
            var sh = r.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, .82f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }
        return t;
    }

    static CanvasGroup Group(string name, Transform parent)
    {
        return Rect(name, parent, Vector2.zero, new Vector2(1600f, 900f)).gameObject.AddComponent<CanvasGroup>();
    }

    static GameObject BuildFocusReticle(Transform parent, float w, float h)
    {
        var root = Rect("Focus Reticle", parent, Vector2.zero, new Vector2(w, h));
        Color col = new Color(1f, .99f, .92f, .95f);
        const float len = 15f;
        const float th = 2.4f;
        float hx = w * .5f;
        float hy = h * .5f;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Panel("Corner H", root, new Vector2(sx * (hx - len * .5f), sy * hy), new Vector2(len, th), col);
                Panel("Corner V", root, new Vector2(sx * hx, sy * (hy - len * .5f)), new Vector2(th, len), col);
            }
        }
        root.gameObject.SetActive(false);
        return root.gameObject;
    }
}
