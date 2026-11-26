// Editor setup: import rules for the art, URP asset, colour space, asset table and the M01 scene.
// Menu: __NS__ > Setup Project (idempotent), __NS__ > Run Parity Test.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace __NS__.EditorTools
{
    // sprites for the art folder: Sprite (2D and UI), PPU 100, alpha transparency, bilinear, readable (font glyph masks / tint)
    public sealed class ArtImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/__NS__/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100; ti.alphaIsTransparency = true; ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = 1024; ti.npotScale = TextureImporterNPOTScale.None;
            ti.isReadable = true;
            bool ui = assetPath.Contains("/UI/") || assetPath.Contains("/Font/");
            ti.mipmapEnabled = !ui; ti.anisoLevel = 4;
            var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
            s.spriteAlignment = (int)(assetPath.Contains("/Characters/") ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
            s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
        }
    }

    // after leaving Play mode the Scene/Game view should show the level again (Edit Mode preview)
    [InitializeOnLoad]
    public static class PreviewHook
    {
        static PreviewHook()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredEditMode) return;
                var b = Object.FindObjectOfType<Bootstrap>(); if (b != null) b.RebuildPreview();
            };
        }

        [MenuItem("__NS__/Rebuild Preview")]
        public static void Rebuild() { var b = Object.FindObjectOfType<Bootstrap>(); if (b != null) b.RebuildPreview(); }
    }

    public static class ProjectSetup
    {
        private const string Art = "Assets/__NS__/Art";

        [MenuItem("__NS__/Setup Project")]
        public static void Setup()
        {
            PlayerSettings.colorSpace = ColorSpace.Gamma;               // same look as the three.js build (no linear blending)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.productName = "__GAME__";

            // reimport art with the rules above
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);

            SetupUrp();
            IncludeShaders();
            var table = BuildAssetTable();
            BuildScene(table);
            AssetDatabase.SaveAssets();
            Debug.Log("__NS__ setup done: " + table.Keys.Count + " sprites in the asset table.");
        }

        private static void SetupUrp()
        {
            Directory.CreateDirectory("Assets/__NS__/Settings");
            const string rpPath = "Assets/__NS__/Settings/__NS__URP.asset", rdPath = "Assets/__NS__/Settings/__NS__URP_Renderer.asset";
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rpPath);
            if (rp == null)
            {
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rdPath);
                rp = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(rp, rpPath);
            }
            GraphicsSettings.defaultRenderPipeline = rp;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length > 1 ? 1 : 0, false);
        }

        private static void IncludeShaders()
        {
            var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs); var arr = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in new[] { "__NS__/UnlitFog", "__NS__/SkyGradient" })
            {
                var sh = Shader.Find(name); if (sh == null) continue;
                bool has = false; for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                if (!has) { arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh; }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameAssets BuildAssetTable()
        {
            const string path = "Assets/__NS__/Data/GameAssets.asset";
            var table = AssetDatabase.LoadAssetAtPath<GameAssets>(path);
            if (table == null) { table = ScriptableObject.CreateInstance<GameAssets>(); AssetDatabase.CreateAsset(table, path); }
            table.Keys.Clear(); table.Sprites.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (sp == null) continue;
                table.Keys.Add(p.Substring(Art.Length + 1).Replace(".png", "")); table.Sprites.Add(sp);
            }
            table.LevelJson = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/__NS__/Data/level.json");
            EditorUtility.SetDirty(table);
            return table;
        }

        private static void BuildScene(GameAssets table)
        {
            const string scenePath = "Assets/__NS__/Scenes/M01.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = GameConfig.CamFov;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var go = new GameObject("__NS__"); var b = go.AddComponent<Bootstrap>(); b.Assets = table;
            EditorSceneManager.SaveScene(scene, scenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == scenePath)) list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
