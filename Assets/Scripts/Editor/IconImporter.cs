using System;
using System.IO;
using System.Linq;
using FourPillars.UI;
using UnityEditor;
using UnityEngine;

namespace FourPillars.EditorTools
{
    /// <summary>A PNG dropped in Assets/Art/Icons becomes a sprite and joins the icon set by itself.</summary>
    public sealed class IconImporter : AssetPostprocessor
    {
        public const string SetPath = "Assets/Data/IconSet.asset";
        private const string Folder = "Assets/Art/Icons/";
        // On screen they are 60 pixels at 1080p.
        private const int MaxSize = 256;

        private void OnPreprocessTexture()
        {
            if (!IsIcon(assetPath) || !assetImporter.importSettingsMissing) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = MaxSize;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(IsIcon)) EditorApplication.delayCall += Refresh;
        }

        [MenuItem("Four Pillars/Update Icons")]
        public static void Refresh()
        {
            Sprite[] sprites = AssetDatabase.FindAssets("t:Sprite", new[] { Folder.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();

            IconSet set = AssetDatabase.LoadAssetAtPath<IconSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<IconSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            var serialized = new SerializedObject(set);
            SerializedProperty icons = serialized.FindProperty("icons");
            icons.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) icons.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            if (serialized.ApplyModifiedPropertiesWithoutUndo()) AssetDatabase.SaveAssetIfDirty(set);
        }

        private static bool IsIcon(string path) =>
            path.StartsWith(Folder, StringComparison.Ordinal) && Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase);
    }
}
