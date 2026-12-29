using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FourPillars.EditorTools
{
    /// <summary>A picture dropped in Assets/Art/UI becomes a sprite, with the borders of the pieces that stretch. Those in Cursors become cursors.</summary>
    public sealed class UiArtImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Art/UI/", Cursors = Folder + "Cursors/";

        /// <summary>Left, bottom, right and top, in pixels of the file.</summary>
        private static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "panel", Vector4.one * 84f },
            { "shape", Vector4.one * 20f },
            { "ring", Vector4.one * 20f },
            { "button", new Vector4(240f, 0f, 240f, 0f) },
            { "button_quiet", new Vector4(240f, 0f, 240f, 0f) },
            { "button_selected", new Vector4(240f, 0f, 240f, 0f) },
        };

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal) || !assetImporter.importSettingsMissing) return;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            var importer = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Cursors, StringComparison.Ordinal))
            {
                importer.textureType = TextureImporterType.Cursor;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = Borders.TryGetValue(name, out Vector4 border) ? border : Vector4.zero;
            settings.alphaIsTransparency = true;
            settings.wrapMode = TextureWrapMode.Clamp;
            // They are drawn much smaller than they are on a small screen.
            settings.mipmapEnabled = true;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
