// プロジェクトの初期設定とビルド（batchmode から -executeMethod で呼ぶ）
//   TypingRocket.EditorTools.ProjectSetup.Setup     … フォントアセット・シーン・Player Settings を作る
//   TypingRocket.EditorTools.ProjectSetup.BuildWebGL … Build/WebGL に unityroom 向けの WebGL ビルドを出す
using System;
using System.IO;
using System.Linq;
using TypingRocket.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace TypingRocket.EditorTools
{
    public static class ProjectSetup
    {
        const string Root = "Assets/TypingRocket";
        const string ScenePath = Root + "/Scenes/Main.unity";
        public const string BuildDir = "Build/WebGL";

        [MenuItem("Tools/Typing Rocket/Setup Project")]
        public static void Setup()
        {
            ImportSettings();
            MakeFonts();
            MakeScene();
            PlayerSettingsSetup();
            AssetDatabase.SaveAssets();
            Debug.Log("[TypingRocket] setup done");
        }

        static void ImportSettings()
        {
            var logo = Root + "/Resources/Images/softmedia-logo.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(logo);
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
        }

        // 画面に出る文字（Tools/make_fonts.py が C# の文字列から作る）。静的なアトラスに先に全部入れておく
        // （実行中にグリフを作らないので WebGL でも引っかからず、エディタで遊んでもアセットが書き換わらない）
        static string Chars() => File.ReadAllText(Root + "/Fonts/chars.txt");

        // 太字で出す文字: 見出し（タイトル・結果）、クリア条件の数字、キーボード図で光らせたキー
        const string BoldText = "タイピング・ロケットクリア発射失敗墜落宇宙で爆発¥";

        static string Ascii() => new string(Enumerable.Range(0x20, 0x7f - 0x20).Select(c => (char)c).ToArray());

        static FontAsset MakeFont(string ttf, string assetPath, string chars, int samplingSize, int padding, int atlas)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
            if (font == null) throw new Exception("font not found: " + ttf);
            if (AssetDatabase.LoadAssetAtPath<FontAsset>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
            var fa = FontAsset.CreateFontAsset(font, samplingSize, padding, GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, true);
            fa.name = Path.GetFileNameWithoutExtension(assetPath);
            if (!fa.TryAddCharacters(chars, out string missing) && !string.IsNullOrEmpty(missing.Trim()))
                Debug.LogError($"[TypingRocket] {fa.name}: フォントにない文字 {missing}");
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(fa, assetPath);
            // 複数アトラスの配列は末尾に空きがあることがあるので、使っているものだけ入れる
            var atlases = fa.atlasTextures.Where(t => t != null).ToArray();
            for (int i = 0; i < atlases.Length; i++)
            {
                atlases[i].name = $"{fa.name} Atlas {i}";
                AssetDatabase.AddObjectToAsset(atlases[i], fa);
            }
            fa.material.name = fa.name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log($"[TypingRocket] {fa.name}: {fa.characterTable.Count} chars, {atlases.Length} atlas");
            return fa;
        }

        static void MakeFonts()
        {
            string chars = Chars();
            var jp = MakeFont(Root + "/Fonts/NotoSansJP-Regular.ttf", Root + "/Resources/Fonts/NotoSansJP-Regular SDF.asset", chars, 56, 6, 1024);
            var jpBold = MakeFont(Root + "/Fonts/NotoSansJP-Bold.ttf", Root + "/Resources/Fonts/NotoSansJP-Bold SDF.asset", Ascii() + BoldText, 56, 6, 1024);
            var mono = MakeFont(Root + "/Fonts/NotoSansMono-Regular.ttf", Root + "/Resources/Fonts/NotoSansMono-Regular SDF.asset", Ascii() + "¥—", 56, 6, 512);

            // 太字は Bold のフォントを使う（<b> と font-weight: bold）
            var so = new SerializedObject(jp);
            var table = so.FindProperty("m_FontWeightTable");
            table.GetArrayElementAtIndex(7).FindPropertyRelative("regularTypeface").objectReferenceValue = jpBold;
            so.ApplyModifiedPropertiesWithoutUndo();
            // 等幅フォントにない文字（「高度」「スペース」など）は Noto Sans JP で出す（ブラウザのフォールバックと同じ）
            mono.fallbackFontAssetTable = new System.Collections.Generic.List<FontAsset> { jp };
            var mso = new SerializedObject(mono);
            var mtable = mso.FindProperty("m_FontWeightTable");
            mtable.GetArrayElementAtIndex(7).FindPropertyRelative("regularTypeface").objectReferenceValue = jpBold;
            mso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(jp);
            EditorUtility.SetDirty(mono);
            AssetDatabase.SaveAssets();
        }

        static void MakeScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            ColorUtility.TryParseHtmlString("#f3f1ea", out var bg);
            cam.backgroundColor = bg;
            cam.cullingMask = 0;
            camGo.tag = "MainCamera";
            new GameObject("TypingRocket").AddComponent<TypingRocketApp>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void PlayerSettingsSetup()
        {
            PlayerSettings.companyName = "SOFTMEDIA";
            PlayerSettings.productName = "タイピング・ロケット";
            PlayerSettings.colorSpace = ColorSpace.Gamma; // ブラウザ（CSS / Canvas）と同じく sRGB のまま合成する
            PlayerSettings.defaultScreenWidth = TypingRocketApp.STAGE_W;
            PlayerSettings.defaultScreenHeight = TypingRocketApp.STAGE_H;
            PlayerSettings.defaultWebScreenWidth = TypingRocketApp.STAGE_W;
            PlayerSettings.defaultWebScreenHeight = TypingRocketApp.STAGE_H;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            // unityroom 向け: Gzip 圧縮 + Decompression Fallback（サーバーの Content-Encoding に頼らず展開できる）
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            // 新しい Input System だけを使う（WebGL では jslib で keydown を直接受け取る）
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps != null)
            {
                var so = new SerializedObject(ps);
                var p = so.FindProperty("activeInputHandler");
                if (p != null) { p.intValue = 1; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        [MenuItem("Tools/Typing Rocket/Build WebGL")]
        public static void BuildWebGL()
        {
            string outDir = BuildDir;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-buildOutput");
            if (i >= 0 && i + 1 < args.Length) outDir = args[i + 1];
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[TypingRocket] build {report.summary.result} size={report.summary.totalSize} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings} -> {outDir}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
