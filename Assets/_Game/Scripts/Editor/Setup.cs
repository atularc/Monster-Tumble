using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MonsterTower.EditorTools
{
    // Everything needed to go from a fresh checkout to a Web build, runnable in batch mode:
    //   Unity -batchmode -projectPath . -executeMethod MonsterTower.EditorTools.Setup.All -quit
    public static class Setup
    {
        const string ArtDir = "Assets/_Game/Resources/Art", Scene = "Assets/_Game/Main.unity", FontTtf = "Assets/_Game/Fonts/Fredoka-Bold.ttf", FontAsset = "Assets/_Game/Resources/Fonts/Fredoka SDF.asset";
        public static string BuildDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "Web"));

        [MenuItem("Monster Tower/1. Prepare project")]
        public static void Prepare() { ImportTmp(); Shapes(); Textures(); Font(); TrimTmp(); MakeScene(); AddMissing(); Player(); AssetDatabase.SaveAssets(); }

        [MenuItem("Monster Tower/2. Build Web")]
        public static void BuildWeb()
        {
            Player();
            var opts = new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = BuildDir, target = BuildTarget.WebGL, options = BuildOptions.None };
            var r = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[MT] build {r.summary.result} size={r.summary.totalSize / 1024f / 1024f:F2} MB errors={r.summary.totalErrors}");
            if (Application.isBatchMode && r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public static void All() { Prepare(); LevelCheck.Run(); BuildWeb(); }

        static void ImportTmp()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return;
            var pkg = Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*").First();
            AssetDatabase.ImportPackage(Path.Combine(pkg, "Package Resources", "TMP Essential Resources.unitypackage"), false);
            AssetDatabase.Refresh();
            Debug.Log("[MT] TMP essentials imported");
        }

        // Import settings are set once, for new pictures only: a picture already set up as a sprite keeps whatever you changed.
        static void Textures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.textureType == TextureImporterType.Sprite || path.Contains("/ui/")) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                bool bg = name.StartsWith("bg_");
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = !bg;
                ti.alphaSource = bg ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.crunchedCompression = true;
                ti.compressionQuality = bg ? 40 : 60;
                ti.spritePixelsPerUnit = name == "plank" ? 160 : 100;
                var st = new TextureImporterSettings(); ti.ReadTextureSettings(st);
                st.spriteMeshType = SpriteMeshType.FullRect;
                st.spritePivot = new Vector2(0.5f, 0.5f);
                ti.SetTextureSettings(st);
                ti.spriteBorder = name == "plank" ? new Vector4(96, 0, 96, 0) : Vector4.zero;
                ti.SaveAndReimport();
            }
            Debug.Log("[MT] textures set");
        }

        static void Font()
        {
            if (File.Exists(FontAsset)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(FontAsset));
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(FontTtf);
            var fa = TMP_FontAsset.CreateFontAsset(ttf, 72, 8, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true);
            fa.name = "Fredoka SDF";
            AssetDatabase.CreateAsset(fa, FontAsset);
            fa.atlasTextures[0].name = "Fredoka Atlas"; AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = "Fredoka Material"; AssetDatabase.AddObjectToAsset(fa.material, fa);
            string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~×…";
            fa.TryAddCharacters(chars, out _);
            var so = new SerializedObject(fa); var p = so.FindProperty("m_ClearDynamicDataOnBuild"); if (p != null) { p.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log("[MT] font asset made");
        }

        // TMP's sample font, fallback and emoji sheet would ship inside Resources: drop them and make Fredoka the default.
        static void TrimTmp()
        {
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAsset);
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings && fa)
            {
                var so = new SerializedObject(settings);
                so.FindProperty("m_defaultFontAsset").objectReferenceValue = fa;
                var sp = so.FindProperty("m_defaultSpriteAsset"); if (sp != null) sp.objectReferenceValue = null;
                var fb = so.FindProperty("m_fallbackFontAssets"); if (fb != null) fb.arraySize = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var p in new[] { "Assets/TextMesh Pro/Resources/Fonts & Materials", "Assets/TextMesh Pro/Resources/Sprite Assets", "Assets/TextMesh Pro/Fonts" })
                if (AssetDatabase.IsValidFolder(p)) AssetDatabase.DeleteAsset(p);
            AssetDatabase.SaveAssets();
        }

        // Only makes the scene if there is none. An existing scene is never replaced, so your edits in it are kept.
        static void MakeScene()
        {
            if (File.Exists(Scene)) { if (!EditorBuildSettings.scenes.Any(x => x.path == Scene)) EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) }; return; }
            var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Art.C("#ffd6ec");
            cam.transform.position = new Vector3(0, 0, -10);
            camGo.AddComponent<AudioListener>();
            new GameObject("Game").AddComponent<Game>();
            EditorSceneManager.SaveScene(sc, Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            Debug.Log("[MT] scene saved");
        }

        // Adds whatever the scene is missing (world objects, UI canvas, event system) and keeps everything that is already there.
        [MenuItem("Monster Tower/3. Add missing scene objects")]
        public static void AddMissing()
        {
            Shapes();
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.path != Scene) sc = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<Game>();
            if (!game) game = new GameObject("Game").AddComponent<Game>();
            game.AddMissingSceneObjects();
            var ui = game.GetComponent<Ui>();
            if (!ui.InScene) ui.BuildLayout(); else ui.AddMissingParts();
            if (!Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>()) { var es = new GameObject("EventSystem"); es.AddComponent<UnityEngine.EventSystems.EventSystem>(); es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>(); }
            EditorUtility.SetDirty(game); EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            Debug.Log("[MT] scene checked: missing objects added, nothing existing changed");
        }

        // Saves the shapes the game draws in code (UI rounds, shadow, aim reticle, restart icon) as pictures, once, so the scene
        // can use them and they can be edited. An existing file is never overwritten.
        public static void Shapes()
        {
            const string dir = ArtDir + "/ui";
            Directory.CreateDirectory(dir);
            void Save(string name, Sprite s, float ppu, Vector4 border)
            {
                string path = dir + "/" + name + ".png";
                if (File.Exists(path)) return;
                File.WriteAllBytes(path, s.texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear; ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.spritePixelsPerUnit = ppu; ti.spriteBorder = border;
                var st = new TextureImporterSettings(); ti.ReadTextureSettings(st); st.spriteMeshType = SpriteMeshType.FullRect; ti.SetTextureSettings(st);
                ti.SaveAndReimport();
            }
            Save("round", Art.MakeRound(), 100, new Vector4(31, 31, 31, 31));
            Save("circle", Art.MakeCircle(64, false), 64, Vector4.zero);
            Save("ring", Art.MakeCircle(128, true), 128, Vector4.zero);
            Save("square", Art.MakeSquare(), 4, Vector4.zero);
            Save("shadow", Art.MakeShadow(), 128, Vector4.zero);
            Save("reticle", Art.MakeReticle(), 128, Vector4.zero);
            Save("restart", Art.MakeRestart(), 64, Vector4.zero);
        }

        static void Player()
        {
            PlayerSettings.companyName = "Monster Tower";
            PlayerSettings.productName = "Monster Tumble";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;      // works on any static host, even without Brotli headers
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;   // a stray error is logged and the game keeps running (None halts the whole game)
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.showDiagnostics = false;
            PlayerSettings.WebGL.template = "PROJECT:Monster";
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(UnityEditor.Build.NamedBuildTarget.WebGL, Il2CppCompilerConfiguration.Master);
            PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", "size");
            QualitySettings.antiAliasing = 0;
        }
    }
}
