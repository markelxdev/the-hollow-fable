using System.IO;
using UnityEditor;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Kit de interfaz (Resources/UI): piezas, iconos de objetos y glifos. Para que se lea como un juego de 1999 y no
    /// como una web, el arte se importa a resolución reducida (iconos a 64 px, glifos a 32, piezas a la mitad o menos; el importador solo admite potencias de dos)
    /// con filtrado bilineal y sin mipmaps: suave como una textura de N64, sin pixelado ni tramado.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string UIKitDir = Root + "/Resources/UI";

        static void ConfigureUIKit()
        {
            Configure("Objetos", _ => 64);
            Configure("Glifos", n => n == "roseton" || n == "arco" ? 256 : n == "emblema" ? 64 : 32);
            Configure("Arte", n => n == "Portada" ? 512 : 256); // retrato y portada, a resolución de época
            Configure("Piezas", n => n == "panel" ? 128 : n.StartsWith("ranura") ? 64 : n == "rombo" ? 32 : n == "eco_fondo" ? 128 : 256);
        }

        static void Configure(string folder, System.Func<string, int> maxSize)
        {
            string dir = UIKitDir + "/" + folder;
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.GetFiles(dir, "*.png"))
            {
                string path = file.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                int size = maxSize(Path.GetFileNameWithoutExtension(path));
                string marker = "hf-uikit-v1-" + size;
                if (imp.userData == marker) continue;
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.maxTextureSize = size;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.userData = marker;
                imp.SaveAndReimport();
            }
        }
    }
}
