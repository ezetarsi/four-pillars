using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FourPillars.EditorTools
{
    /// <summary>
    /// Import settings of the effect pieces in Assets/VFX/Textures. Most are greys that the ramp shader colours,
    /// so they are data (linear); only the ramps and the pieces painted in colour are sRGB.
    /// </summary>
    public sealed class VfxImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/VFX/Textures/", Markers = "Assets/VFX/Markers/";

        private static readonly string[] Painted =
        {
            "fx_hacha", "fx_flecha", "fx_red", "fx_papel_quemado", "fx_hojas", "fx_raices", "fx_enredadera", "fx_sello_lacre",
            "fx_est_raices", "fx_suelo_naturaleza", "fx_suelo_puas", "fx_trampa", "fx_def_coloso_de_musgo", "fx_def_coto_de_caza",
            "fx_def_encarnacion_del_roble", "fx_def_estandarte_inquebrantable", "fx_def_lluvia_de_ceniza",
        };

        private static readonly string[] TilesSideways =
        {
            "fx_haz_energia", "fx_estela_cinta", "fx_cadena", "fx_enredadera", "fx_hilo_esencia", "fx_pentagrama", "fx_hilo_union", "fx_niebla_carmesi",
        };

        private static readonly string[] TilesBothWays =
        {
            "fx_ruido_suave", "fx_ruido_celdas", "fx_ruido_vetas", "fx_ruido_erosion", "fx_normal_calor", "fx_lava",
            "fx_escarcha_superficie", "fx_superficie_agua", "fx_escudo_superficie",
        };

        private static readonly string[] Opaque = { "fx_flujo_remolino", "fx_degradado_vertical", "fx_area_progreso" };

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(Markers, StringComparison.Ordinal) && assetImporter.importSettingsMissing) ImportMarker((TextureImporter)assetImporter);
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal) || !assetImporter.importSettingsMissing) return;

            string piece = PieceName(assetPath);
            bool ramp = piece.StartsWith("fx_rampa_", StringComparison.Ordinal);
            bool normal = piece.StartsWith("fx_normal_", StringComparison.Ordinal);
            bool painted = Painted.Contains(piece), tiles = TilesBothWays.Contains(piece);
            bool alpha = !ramp && !normal && !tiles && !Opaque.Contains(piece);

            var importer = (TextureImporter)assetImporter;
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = ramp || painted;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = painted && alpha;
            importer.wrapModeU = tiles || TilesSideways.Contains(piece) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.wrapModeV = tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = !ramp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = ramp ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        }

        /// <summary>The masks of GroundDecal.shader, seen almost from the side.</summary>
        private static void ImportMarker(TextureImporter importer)
        {
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        /// <summary>File name without the grid: fx_est_veneno_fb4x4.png is fx_est_veneno.</summary>
        private static string PieceName(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            int grid = name.LastIndexOf('_');
            string tail = name.Substring(grid + 1);
            return tail.StartsWith("fb", StringComparison.Ordinal) || tail.StartsWith("at", StringComparison.Ordinal) && tail.Contains('x')
                ? name.Substring(0, grid) : name;
        }
    }
}
