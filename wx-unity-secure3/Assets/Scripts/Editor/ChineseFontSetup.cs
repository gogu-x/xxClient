using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace XiuXian.EditorTools
{
    /// <summary>场景生成器、预制体和运行时界面共用同一份动态 V1NEW Extended 字体。</summary>
    public static class ChineseFontSetup
    {
        public const string FontAssetPath = "Assets/Resources/Fonts/V1NEW SDF.asset";
        private const string SourceFontPath = "Assets/Fonts/V1NEW.ttf";
        private const string FallbackFontAssetPath =
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [InitializeOnLoadMethod]
        private static void SetExistingDefaultAfterImport()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;

                var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
                if (existing != null) SetAsTmpDefault(existing);
            };
        }

        [MenuItem("Tools/XiuXian/生成中文字体并设为默认")]
        public static void SetupFont()
        {
            var font = GetOrCreateFontAsset();
            if (font == null) return;

            SetAsTmpDefault(font);
            ApplyToOpenScenes(font);
        }

        public static TMP_FontAsset GetOrCreateFontAsset()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (source == null)
            {
                Debug.LogError($"[ChineseFontSetup] 无法加载 V1NEW Extended 源文件 {SourceFontPath}");
                return null;
            }

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font != null)
            {
                if (font.sourceFontFile == source && font.atlasPopulationMode == AtlasPopulationMode.Dynamic &&
                    font.isMultiAtlasTexturesEnabled && font.material != null &&
                    font.atlasTextures != null && font.atlasTextures.Length > 0 && font.atlasTextures[0] != null)
                    return font;

                Debug.LogError($"[ChineseFontSetup] 请检查 {FontAssetPath} 的源字体、动态图集及材质引用。");
                return null;
            }

            if (System.IO.File.Exists(FontAssetPath) || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError($"[ChineseFontSetup] 无法加载 {FontAssetPath}，请在编辑模式下检查资源导入。");
                return null;
            }

            font = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA,
                2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (font == null)
            {
                Debug.LogError($"[ChineseFontSetup] 无法从 {SourceFontPath} 创建动态字体。");
                return null;
            }

            font.name = "V1NEW SDF";
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontAssetPath);
            if (fallback != null) font.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };

            // 动态图集随实际使用的字符增长；将首张图集和材质保存为字体的子资源。
            AssetDatabase.CreateAsset(font, FontAssetPath);
            foreach (var atlas in font.atlasTextures)
                if (atlas != null)
                    AssetDatabase.AddObjectToAsset(atlas, font);
            AssetDatabase.AddObjectToAsset(font.material, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssetIfDirty(font);
            return font;
        }

        private static void SetAsTmpDefault(TMP_FontAsset fontAsset)
        {
            var settings = TMP_Settings.instance;
            if (settings == null)
            {
                Debug.LogWarning("[ChineseFontSetup] 未找到 TMP Settings，无法设置全局默认字体，" +
                                  "请先执行 Window > TextMeshPro > Import TMP Essential Resources。");
                return;
            }

            var so = new SerializedObject(settings);
            var prop = so.FindProperty("m_defaultFontAsset");
            if (prop != null)
            {
                if (prop.objectReferenceValue == fontAsset) return;
                prop.objectReferenceValue = fontAsset;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
        }

        private static void ApplyToOpenScenes(TMP_FontAsset fontAsset)
        {
            int count = 0;
            foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            {
                if (text.font == fontAsset && text.fontSharedMaterial == fontAsset.material) continue;
                Undo.RecordObject(text, "应用 V1NEW Extended");
                text.font = fontAsset;
                text.fontSharedMaterial = fontAsset.material;
                EditorUtility.SetDirty(text);
                count++;
            }
            Debug.Log($"[ChineseFontSetup] 已将 {count} 个 TMP 文本组件切换为 V1NEW Extended。");
        }
    }
}
