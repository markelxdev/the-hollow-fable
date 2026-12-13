using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Genera los assets base según la Guía de Dirección Artística:
    /// texturas pintadas por código (64–128 px, filtrado trilineal),
    /// materiales URP/Simple Lit (Blinn-Phong) y mallas low-poly facetadas.
    /// </summary>
    public sealed partial class RetroAssetKit
    {
        public const string Root = "Assets/HollowFable";
        const string TexDir = Root + "/Art/Textures";
        public const string MatDir = Root + "/Art/Materials";
        const string MeshDir = Root + "/Art/Meshes";

        readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        public Material BlobShadow { get; private set; }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // =============================================================== texturas

        public void BuildTexturesAndMaterials()
        {
            EnsureFolder(TexDir);
            EnsureFolder(MatDir);
            EnsureFolder(MeshDir);

            // Patrones pintados a 32/64 px y ampliados ×2 con interpolación + grano fino:
            // texturas de 64–128 px, filtrado trilineal (sin Point), aspecto N64 liso.
            var stone = SaveTexture("T_StoneBlocks", 64, StoneBlocks, 2, aniso: 4);
            var floor = SaveTexture("T_Flagstones", 64, Flagstones, 2, aniso: 8);
            // Pase 2 (Docs/ArtReferences): damero hueso/gris con musgo, damero negro/cobalto,
            // adoquín redondeado, musgo, tejas verde azulado y rosetón de vidriera.
            var checker = SaveTexture("T_CheckerBone", 64, CheckerBone, 2, aniso: 8);
            var checkerCobalt = SaveTexture("T_CheckerCobalt", 64, CheckerCobalt, 2, aniso: 8);
            var cobbles = SaveTexture("T_Cobbles", 64, Cobbles, 2, aniso: 8);
            var moss = SaveTexture("T_Moss", 64, Moss, 2, aniso: 4);
            var roof = SaveTexture("T_RoofTiles", 64, RoofTiles, 2, aniso: 4);
            var rose = SaveTexture("T_RoseWindow", 128, RoseWindow, 1, clamp: true);
            var iron = SaveTexture("T_Iron", 32, Iron, 2);
            var gold = SaveTexture("T_AgedGold", 32, Gold, 2);
            var cloth = SaveTexture("T_Cloth", 32, Cloth, 2);
            var bone = SaveTexture("T_Bone", 32, Bone, 2);
            var wood = SaveTexture("T_Wood", 32, Wood, 2);
            var skin = SaveTexture("T_HollowSkin", 32, Skin, 2);
            var white = SaveTexture("T_White", 8, (x, y) => Color.white, 1);
            var clouds = SaveTexture("T_Clouds", 64, Clouds, 2);
            _white = white; _clouds = clouds; _cloth = cloth; _wood = wood;
            var glow = SaveTexture("T_GlowSoft", 64, GlowRadial, 1, clamp: true);

            //   nombre, textura, color, brillo especular (0 mate … 1 metal pulido), emisión
            Mat("Stone", stone, Color.white, 0.14f);
            Mat("StoneDark", stone, new Color(0.62f, 0.62f, 0.72f), 0.12f);
            Mat("Floor", checker, Color.white, 0.16f);
            Mat("FloorCobalt", checkerCobalt, Color.white, 0.3f);
            Mat("Flagstone", floor, new Color(0.8f, 0.78f, 0.84f), 0.08f);
            Mat("Moss", moss, new Color(1.5f, 1.6f, 1.3f), 0.04f);
            Mat("RoofTeal", roof, Color.white, 0.25f);
            Mat("RoofSlate", roof, new Color(0.55f, 0.6f, 1f), 0.25f);
            Mat("RoseWindow", rose, Color.black, 0f, Color.white, emissionMap: rose);
            Mat("WindowWarm", white, Color.black, 0f, new Color(0.86f, 0.6f, 0.33f));
            Mat("Iron", iron, new Color(0.85f, 0.85f, 0.92f), 0.45f);
            Mat("IronDark", iron, new Color(0.45f, 0.45f, 0.52f), 0.35f);
            Mat("Gold", gold, Color.white, 0.55f);
            Mat("ClothRed", cloth, new Color(0.55f, 0.12f, 0.14f), 0f);
            Mat("ClothViolet", cloth, new Color(0.3f, 0.14f, 0.45f), 0f);
            Mat("ClothRag", cloth, new Color(0.32f, 0.3f, 0.28f), 0f);
            Mat("Bone", bone, Color.white, 0.12f);
            Mat("Wood", wood, Color.white, 0.04f);
            Mat("WoodDark", wood, new Color(0.5f, 0.42f, 0.4f), 0.04f);
            Mat("Hollow", skin, Color.white, 0.2f);
            Mat("Abyss", white, new Color(0.03f, 0.027f, 0.043f), 0.3f);
            Mat("Flame", white, new Color(0.2f, 0.12f, 0.05f), 0f, new Color(1f, 0.62f, 0.22f));
            Mat("Spectral", white, new Color(0.3f, 0.4f, 0.45f), 0.3f, new Color(0.55f, 0.8f, 0.95f));
            Mat("Rift", white, new Color(0.1f, 0.05f, 0.2f), 0f, new Color(0.5f, 0.22f, 0.95f), cullOff: true);
            Mat("Eyes", white, Color.black, 0f, new Color(1f, 0.15f, 0.12f));
            // Visor del Desnombrado: #B7DDF5 sin pasar de 1 (no quema con HDR apagado).
            Mat("Visor", white, Color.black, 0f, new Color(0.718f, 0.867f, 0.961f));
            Mat("PoolViolet", floor, new Color(0.15f, 0.12f, 0.35f), 0.6f, new Color(0.1f, 0.06f, 0.26f));
            Mat("PotionAmber", white, new Color(0.35f, 0.18f, 0.05f), 0.6f, new Color(0.95f, 0.6f, 0.15f));
            Mat("PotionGreen", white, new Color(0.1f, 0.25f, 0.08f), 0.6f, new Color(0.45f, 0.85f, 0.3f));
            Mat("PotionCrimson", white, new Color(0.3f, 0.04f, 0.06f), 0.6f, new Color(0.8f, 0.12f, 0.18f));
            Mat("Curtain", cloth, new Color(0.12f, 0.07f, 0.16f), 0f);
            Mat("Wax", white, new Color(0.55f, 0.06f, 0.08f), 0.5f, new Color(0.15f, 0.01f, 0.02f));
            Mat("Bronze", gold, new Color(0.7f, 0.5f, 0.32f), 0.6f);
            Mat("Grass", moss, new Color(0.8f, 0.82f, 0.78f), 0.04f);
            Mat("Path", cobbles, Color.white, 0.22f);
            Mat("Marble", floor, new Color(0.9f, 0.86f, 0.95f), 0.25f);

            var blobShader = Shader.Find("HollowFable/BlobShadow");
            BlobShadow = LoadOrCreate<Material>(MatDir + "/M_BlobShadow.mat", () => new Material(blobShader));
            BlobShadow.shader = blobShader;
            EditorUtility.SetDirty(BlobShadow);

            var skyShader = Shader.Find("HollowFable/Sky");
            Sky = LoadOrCreate<Material>(MatDir + "/M_Sky.mat", () => new Material(skyShader));
            Sky.shader = skyShader;
            Sky.SetTexture("_CloudTex", clouds);
            EditorUtility.SetDirty(Sky);

            _glowTex = glow;
            GlowMat("GlowFire", new Color(1f, 0.55f, 0.18f), 1.1f);
            GlowMat("GlowSpectral", new Color(0.5f, 0.75f, 1f), 0.9f);
            GlowMat("GlowRift", new Color(0.6f, 0.25f, 1f), 1.2f);
            GlowMat("GlowGreen", new Color(0.45f, 0.95f, 0.35f), 0.8f);

            // Partículas (Pase 3): materiales en Resources/Vfx para que VfxService los cargue en juego.
            EnsureFolder(Root + "/Resources/Vfx");
            var star = SaveTexture("T_Star4", 64, Star4, 1, clamp: true);
            ParticleMat("M_ParticleSoft", glow, 1f);
            ParticleMat("M_ParticleStar", star, 1.2f);

            // Haces de luz de las vidrieras (Pase 5): aditivos, más intensos arriba y con vetas suaves.
            ShaftMat("LightShaftBlue", SaveTexture("T_ShaftBlue", 64, (x, y) => Shaft(x, y, new Color(0.45f, 0.55f, 1f)), 1, clamp: true), 1.0f);
            ShaftMat("LightShaftWarm", SaveTexture("T_ShaftWarm", 64, (x, y) => Shaft(x, y, new Color(1f, 0.62f, 0.32f)), 1, clamp: true), 0.5f);
            BuildChapelPalette();
        }

        static Color Shaft(int x, int y, Color tint)
        {
            float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
            float across = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.27f, 2f));
            float streak = 0.8f + 0.2f * Mathf.Sin(u * 37f) * Mathf.Sin(u * 13f + 1f);
            float along = Mathf.Pow(v, 1.4f) * Mathf.Clamp01((1f - v) * 12f + 0.3f);
            float k = across * streak * along;
            return new Color(tint.r * k, tint.g * k, tint.b * k, 1f);
        }

        void ShaftMat(string name, Texture2D tex, float intensity)
        {
            var shader = Shader.Find("HollowFable/Particle");
            var m = LoadOrCreate<Material>(MatDir + "/M_" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Intensity", intensity);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            _materials[name] = m;
        }

        /// <summary>Plano con el pivote en su borde superior (haz que cuelga de una ventana), con color de vértice.</summary>
        public Mesh ShaftQuad()
        {
            const string key = "shaft_quad";
            if (_meshes.TryGetValue(key, out var cached)) return cached;
            var m = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -1f, 0), new Vector3(0.5f, -1f, 0), new Vector3(0.5f, 0f, 0), new Vector3(-0.5f, 0f, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            m.RecalculateBounds();
            return SaveMesh(key, m);
        }

        static void ParticleMat(string name, Texture2D tex, float intensity)
        {
            var shader = Shader.Find("HollowFable/Particle");
            var m = LoadOrCreate<Material>(Root + "/Resources/Vfx/" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Intensity", intensity);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
        }

        /// <summary>Estrella de cuatro puntas con núcleo suave (destellos de las referencias).</summary>
        static Color Star4(int x, int y)
        {
            float dx = Mathf.Abs((x + 0.5f) / 32f - 1f), dy = Mathf.Abs((y + 0.5f) / 32f - 1f);
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float core = Mathf.Exp(-r * 9f);
            float arms = Mathf.Exp(-dx * 26f) * Mathf.Exp(-dy * 3.2f) + Mathf.Exp(-dy * 26f) * Mathf.Exp(-dx * 3.2f);
            float v = Mathf.Clamp01(core + arms * 0.85f) * Mathf.Clamp01(1f - r);
            return new Color(v, v, v, 1f);
        }

        public Material M(string name) => _materials[name];
        Texture2D _white, _clouds, _cloth, _wood;

        /// <summary>Lienzo de un cuadro del Atrio (HollowFable/Painting) con los colores de su fábula.</summary>
        public Material Painting(string name, Color top, Color bottom, Color accent)
        {
            var shader = Shader.Find("HollowFable/Painting");
            var m = LoadOrCreate<Material>(MatDir + "/M_Cuadro_" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.SetColor("_Top", top);
            m.SetColor("_Bottom", bottom);
            m.SetColor("_Accent", accent);
            m.SetTexture("_CloudTex", _clouds);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Ojo del cielo pintado (HollowFable/SkyEyeArt): cuenca e iris de Art/Textures/SkyEyes, con filtrado
        /// trilineal y sin compresión. Null si faltan las texturas.
        /// </summary>
        public Material SkyEyeArt()
        {
            var socket = ImportEyeTexture(Root + "/Art/Textures/SkyEyes/T_SkyEyeSocket.png");
            var iris = ImportEyeTexture(Root + "/Art/Textures/SkyEyes/T_SkyEyeIris.png");
            if (socket == null || iris == null) return null;
            var shader = Shader.Find("HollowFable/SkyEyeArt");
            var m = LoadOrCreate<Material>(MatDir + "/M_OjoCielo_Pintado.mat", () => new Material(shader));
            m.shader = shader;
            m.SetTexture("_MainTex", socket);
            m.SetTexture("_IrisTex", iris);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D ImportEyeTexture(string path)
        {
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.maxTextureSize = 512;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Material de ojo del cielo (HollowFable/SkyEye).</summary>
        public Material SkyEye(string name, Color iris, Color irisDark, Color glow)
        {
            var shader = Shader.Find("HollowFable/SkyEye");
            var m = LoadOrCreate<Material>(MatDir + "/M_OjoCielo_" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.SetColor("_Iris", iris);
            m.SetColor("_IrisDark", irisDark);
            m.SetColor("_Glow", glow);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }
        public Material Sky { get; private set; }
        Texture2D _glowTex;

        /// <summary>Quad 1×1 centrado para destellos billboard.</summary>
        public Mesh GlowQuad()
        {
            const string key = "glow_quad";
            if (_meshes.TryGetValue(key, out var cached)) return cached;
            var m = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return SaveMesh(key, m);
        }

        /// <summary>
        /// Material de mundo/personaje con una textura externa (modelos convertidos): filtrado trilineal.
        /// Devuelve null si la textura no existe.
        /// </summary>
        public Material TexturedMaterial(string name, string texturePath, float brightness = 1f, float specular = 0.3f,
                                         string emissionPath = null, Color? emission = null, bool cullOff = false)
        {
            if (!File.Exists(texturePath)) return null;
            var tex = ImportCharacterTexture(texturePath);
            Texture2D em = emissionPath != null && File.Exists(emissionPath) ? ImportCharacterTexture(emissionPath) : null;
            Mat(name, tex, new Color(brightness, brightness, brightness, 1f), specular,
                em != null ? emission ?? Color.white : (Color?)null, cullOff, em);
            return _materials[name];
        }

        static Texture2D ImportCharacterTexture(string texturePath)
        {
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.filterMode = FilterMode.Trilinear;
                imp.mipmapEnabled = true;
                imp.anisoLevel = 2;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        }

        /// <summary>
        /// URP/Simple Lit (Blinn-Phong): difuso + especular suave, sin PBR ni normal maps.
        /// </summary>
        void Mat(string name, Texture2D tex, Color color, float specular, Color? emission = null, bool cullOff = false, Texture2D emissionMap = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) throw new Exception("No se encuentra URP/Simple Lit");
            var m = LoadOrCreate<Material>(MatDir + "/M_" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.shaderKeywords = new string[0];
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Cull", cullOff ? 0f : 2f);
            m.SetFloat("_ReceiveShadows", 0f);
            m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            if (specular > 0f)
            {
                m.EnableKeyword("_SPECULAR_COLOR");
                m.SetFloat("_SpecularHighlights", 1f);
                float k = Mathf.Lerp(0.08f, 0.55f, specular);
                m.SetColor("_SpecColor", new Color(k, k, k * 1.08f, 1f));
                m.SetFloat("_Smoothness", Mathf.Lerp(0.15f, 0.6f, specular));
            }
            else
            {
                m.SetFloat("_SpecularHighlights", 0f);
                m.SetColor("_SpecColor", Color.black);
                m.SetFloat("_Smoothness", 0f);
            }
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.SetTexture("_EmissionMap", emissionMap);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            _materials[name] = m;
        }

        void GlowMat(string name, Color color, float intensity)
        {
            var shader = Shader.Find("HollowFable/Glow");
            var m = LoadOrCreate<Material>(MatDir + "/M_" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.SetTexture("_MainTex", _glowTex);
            m.SetColor("_Color", color);
            m.SetFloat("_Intensity", intensity);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            _materials[name] = m;
        }

        static T LoadOrCreate<T>(string path, Func<T> create) where T : UnityEngine.Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var obj = create();
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }

        /// <summary>
        /// Pinta un patrón de <paramref name="size"/> px y lo guarda ampliado ×<paramref name="upscale"/>
        /// (interpolación bilineal tileable + grano fino), con filtrado trilineal y mipmaps.
        /// </summary>
        static Texture2D SaveTexture(string name, int size, Func<int, int, Color> pixel, int upscale, int aniso = 2, bool clamp = false)
        {
            var src = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                src[y * size + x] = pixel(x, y);

            int n = size * upscale;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = (x + 0.5f) / upscale - 0.5f, fy = (y + 0.5f) / upscale - 0.5f;
                int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                float tx = fx - x0, ty = fy - y0;
                Color S(int px, int py)
                {
                    if (clamp) { px = Mathf.Clamp(px, 0, size - 1); py = Mathf.Clamp(py, 0, size - 1); }
                    else { px = ((px % size) + size) % size; py = ((py % size) + size) % size; }
                    return src[py * size + px];
                }
                var c = Color.Lerp(Color.Lerp(S(x0, y0), S(x0 + 1, y0), tx), Color.Lerp(S(x0, y0 + 1), S(x0 + 1, y0 + 1), tx), ty);
                if (upscale > 1)
                {
                    float g = 1f + (Hash(x, y, name.Length * 31) - 0.5f) * 0.06f;
                    c = new Color(c.r * g, c.g * g, c.b * g, c.a);
                }
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            string path = TexDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.filterMode = FilterMode.Trilinear;
            imp.mipmapEnabled = true;
            imp.anisoLevel = aniso;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color Clouds(int x, int y)
        {
            float v = Fbm(x, y, 64, 91);
            return new Color(v, v, v, 1f);
        }

        static Color GlowRadial(int x, int y)
        {
            float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1f - r);
            a = a * a * (3f - 2f * a);
            a *= a;
            return new Color(a, a, a, 1f);
        }

        // Ruido determinista y tileable.
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int Wrap(int v) => ((v % period) + period) % period;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(int x, int y, int size, int seed)
        {
            float v = 0f, amp = 0.5f;
            for (int o = 0, cells = 4; o < 3; o++, cells *= 2, amp *= 0.5f)
                v += Noise(x * cells / (float)size, y * cells / (float)size, cells, seed + o) * amp;
            return v / 0.875f;
        }

        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        // Paleta de la piedra de las referencias: cobalto e índigo con vetas verdes y magenta.
        static readonly Color[] StoneHues =
        {
            new Color(0.25f, 0.26f, 0.66f), new Color(0.22f, 0.2f, 0.52f), new Color(0.2f, 0.32f, 0.56f),
            new Color(0.3f, 0.21f, 0.54f), new Color(0.27f, 0.29f, 0.62f),
        };

        static Color StoneBlocks(int x, int y)
        {
            const int bh = 16, bw = 32;
            int row = y / bh;
            int xo = (x + (row % 2) * (bw / 2)) % 64;
            int col = xo / bw;
            bool mortar = y % bh == 0 || xo % bw == 0;
            if (mortar) return new Color(0.07f, 0.06f, 0.11f);
            var c = StoneHues[(int)(Hash(col, row, 7) * StoneHues.Length) % StoneHues.Length];
            // Moteado pintado: manchas verdes y magenta mezcladas en la misma piedra.
            float m1 = Fbm(x, y, 64, 11), m2 = Fbm(x + 17, y + 5, 64, 13);
            c = Color.Lerp(c, new Color(0.18f, 0.36f, 0.32f), Mathf.Clamp01((m1 - 0.6f) * 2.2f));
            c = Color.Lerp(c, new Color(0.38f, 0.18f, 0.42f), Mathf.Clamp01((m2 - 0.62f) * 2.2f));
            float tone = 0.8f + 0.35f * Hash(col, row, 9);
            float grain = 0.82f + 0.36f * Fbm(x, y, 64, 15) + (Hash(x, y, 3) - 0.5f) * 0.16f;
            // Borde superior iluminado, inferior en sombra (look pintado a mano).
            int ly = y % bh;
            float edge = ly == bh - 1 ? 1.3f : ly == bh - 2 ? 1.12f : ly == 1 ? 0.7f : 1f;
            return Shade(c, tone * grain * edge);
        }

        /// <summary>Damero de losas hueso/gris (8989cf49) con juntas oscuras y musgo en las juntas.</summary>
        static Color CheckerBone(int x, int y) => Checker(x, y, new Color(0.5f, 0.46f, 0.4f), new Color(0.3f, 0.3f, 0.36f), 0.55f);

        /// <summary>Damero negro/cobalto de los caminos de los vídeos de referencia.</summary>
        static Color CheckerCobalt(int x, int y) => Checker(x, y, new Color(0.17f, 0.21f, 0.66f), new Color(0.06f, 0.05f, 0.11f), 0f);

        static Color Checker(int x, int y, Color a, Color b, float mossAmount)
        {
            const int t = 16;
            int cx = x / t, cy = y / t;
            int lx = x % t, ly = y % t;
            var c = ((cx + cy) & 1) == 0 ? a : b;
            float grain = 0.84f + 0.3f * Fbm(x, y, 64, 23) + (Hash(x, y, 5) - 0.5f) * 0.14f;
            float tone = 0.9f + 0.2f * Hash(cx, cy, 21);
            c = Shade(c, grain * tone);
            bool gap = lx == 0 || ly == 0;
            if (gap) c = Shade(c, 0.4f);
            else if (lx == 1 || ly == t - 1) c = Shade(c, 1.12f);
            if (mossAmount > 0f)
            {
                float edgeDist = Mathf.Min(Mathf.Min(lx, t - lx), Mathf.Min(ly, t - ly));
                // Musgo a manchas: solo donde el ruido grande lo permite, pegado a las juntas.
                float patch = Fbm(x + 40, y + 9, 64, 27);
                float moss = (patch - 0.55f) * 3f * (1f - edgeDist / 4f);
                if (moss > 0.25f)
                    c = Color.Lerp(c, Color.Lerp(new Color(0.12f, 0.22f, 0.08f), new Color(0.2f, 0.38f, 0.13f), Hash(x, y, 29)), Mathf.Clamp01(moss) * mossAmount * 1.4f);
            }
            return c;
        }

        /// <summary>Adoquín redondeado (Voronoi tileable) con brillo en el lado alto.</summary>
        static Color Cobbles(int x, int y)
        {
            const int cells = 6;
            float cs = 64f / cells;
            float px = x / cs, py = y / cs;
            int ix = Mathf.FloorToInt(px), iy = Mathf.FloorToInt(py);
            float d1 = 9f, d2 = 9f; int bx = 0, by = 0; Vector2 bc = default;
            for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int gx = ix + ox, gy = iy + oy;
                int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
                var cpt = new Vector2(gx + 0.2f + 0.6f * Hash(wx, wy, 33), gy + 0.2f + 0.6f * Hash(wx, wy, 35));
                float d = (new Vector2(px, py) - cpt).magnitude;
                if (d < d1) { d2 = d1; d1 = d; bx = wx; by = wy; bc = cpt; }
                else if (d < d2) d2 = d;
            }
            float border = d2 - d1;
            if (border < 0.09f) return new Color(0.06f, 0.06f, 0.08f);
            var c = Color.Lerp(new Color(0.42f, 0.4f, 0.52f), new Color(0.5f, 0.45f, 0.42f), Hash(bx, by, 37));
            c = Color.Lerp(c, new Color(0.3f, 0.34f, 0.6f), Hash(bx, by, 39) * 0.5f);
            Vector2 rel = new Vector2(px, py) - bc;
            float dome = 1f + 0.35f * Mathf.Clamp(rel.y - rel.x, -1f, 1f) * 0.5f - 0.35f * Mathf.Clamp01(0.25f - border);
            float grain = 0.85f + 0.3f * Fbm(x, y, 64, 41);
            return Shade(c, dome * grain);
        }

        /// <summary>Musgo y hierba pintados: verdes mezclados con manchas oscuras.</summary>
        static Color Moss(int x, int y)
        {
            float n = Fbm(x, y, 64, 43), m = Fbm(x + 23, y + 31, 64, 45);
            var c = Color.Lerp(new Color(0.09f, 0.16f, 0.07f), new Color(0.16f, 0.29f, 0.1f), n);
            c = Color.Lerp(c, new Color(0.25f, 0.54f, 0.17f), Mathf.Clamp01((m - 0.55f) * 2.5f));
            if (Hash(x, y, 47) > 0.92f) c = Shade(c, 1.35f);
            return Shade(c, 0.85f + (Hash(x, y, 49) - 0.5f) * 0.2f);
        }

        /// <summary>Tejas de escama verde azulado (image2): filas de arcos con borde oscuro.</summary>
        static Color RoofTiles(int x, int y)
        {
            const int rh = 8, tw = 8;
            int row = y / rh;
            int xo = (x + (row % 2) * (tw / 2)) % 64;
            float lx = (xo % tw + 0.5f) / tw - 0.5f, ly = (y % rh + 0.5f) / rh;
            float arc = ly - (1f - 4f * lx * lx) * 0.35f;
            var c = Color.Lerp(new Color(0.12f, 0.36f, 0.4f), new Color(0.2f, 0.5f, 0.52f), Hash(xo / tw, row, 51));
            if (arc < 0.04f && arc > -0.08f) return Shade(c, 0.35f);
            float shade = 0.7f + 0.5f * Mathf.Clamp01(ly);
            return Shade(c, shade * (0.88f + 0.24f * Fbm(x, y, 64, 53)));
        }

        /// <summary>Rosetón: pétalos rojos y azules saturados, plomo negro, centro dorado (8989cf49, images7).</summary>
        static Color RoseWindow(int x, int y)
        {
            float dx = (x + 0.5f) / 64f - 1f, dy = (y + 0.5f) / 64f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 0.98f) return Color.black;
            if (r > 0.9f) return new Color(0.05f, 0.04f, 0.06f);
            float a = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f;
            const int petals = 12;
            float seg = a * petals;
            float f = seg - Mathf.Floor(seg);
            var red = new Color(0.82f, 0.16f, 0.12f);
            var blue = new Color(0.14f, 0.2f, 0.85f);
            var gold = new Color(0.9f, 0.63f, 0.28f);
            Color c;
            if (r < 0.18f) c = gold;
            else if (r < 0.55f) c = ((int)seg & 1) == 0 ? red : blue;
            else c = ((int)seg & 1) == 0 ? blue : red;
            // Plomo: anillos y radios.
            bool lead = Mathf.Abs(r - 0.18f) < 0.025f || Mathf.Abs(r - 0.55f) < 0.025f || (r > 0.18f && (f < 0.05f || f > 0.95f));
            if (lead) return new Color(0.03f, 0.03f, 0.04f);
            float glass = 0.75f + 0.35f * Hash(x / 4, y / 4, 57);
            return Shade(c, glass);
        }

        static Color Flagstones(int x, int y)
        {
            const int t = 32;
            bool gap = x % t < 2 || y % t < 2;
            int tx = x / t, ty = y / t;
            float tone = 0.7f + 0.4f * Hash(tx, ty, 21);
            float grain = 0.8f + 0.4f * Fbm(x, y, 64, 23) + (Hash(x, y, 5) - 0.5f) * 0.2f;
            var baseC = new Color(0.34f, 0.31f, 0.36f);
            if (gap)
            {
                bool moss = Hash(x, y, 9) > 0.6f;
                return moss ? new Color(0.12f, 0.16f, 0.1f) : Shade(baseC, 0.3f);
            }
            return Shade(baseC, tone * grain);
        }

        static Color Iron(int x, int y)
        {
            float n = 0.75f + 0.35f * Fbm(x, y, 32, 31) + (Hash(x, y, 2) - 0.5f) * 0.15f;
            var c = new Color(0.36f, 0.36f, 0.42f);
            if (y % 16 == 0) return Shade(c, 0.45f);
            if (y % 16 == 1) return Shade(c, 1.35f);
            bool rivet = (x % 16 == 3 || x % 16 == 12) && (y % 16 == 4 || y % 16 == 12);
            if (rivet) return Shade(c, 1.6f);
            return Shade(c, n);
        }

        static Color Gold(int x, int y)
        {
            float n = 0.7f + 0.45f * Fbm(x, y, 32, 41) + (Hash(x, y, 4) - 0.5f) * 0.2f;
            var c = new Color(0.73f, 0.58f, 0.33f);
            if (Hash(x, y, 43) > 0.93f) return Shade(c, 1.4f);
            return Shade(c, n);
        }

        static Color Cloth(int x, int y)
        {
            bool weave = ((x + y) % 4 == 0) || ((x - y + 64) % 4 == 0);
            float n = 0.8f + 0.3f * Fbm(x, y, 32, 51);
            float k = (weave ? 0.78f : 1f) * n;
            return new Color(k, k, k, 1f);
        }

        static Color Bone(int x, int y)
        {
            float n = 0.75f + 0.35f * Fbm(x, y, 32, 61) + (Hash(x, y, 6) - 0.5f) * 0.12f;
            return Shade(new Color(0.86f, 0.8f, 0.68f), n);
        }

        static Color Wood(int x, int y)
        {
            float g = Mathf.Sin(x * 0.9f + Fbm(x, y, 32, 71) * 6f) * 0.5f + 0.5f;
            float n = 0.75f + 0.25f * g + (Hash(x, y, 7) - 0.5f) * 0.12f;
            if (y % 16 == 0) n *= 0.6f;
            return Shade(new Color(0.42f, 0.28f, 0.18f), n);
        }

        static Color Skin(int x, int y)
        {
            float n = 0.7f + 0.4f * Fbm(x, y, 32, 81);
            var c = Color.Lerp(new Color(0.42f, 0.44f, 0.5f), new Color(0.7f, 0.7f, 0.72f), n);
            if (Hash(x, y, 83) > 0.94f) c = Shade(c, 0.6f);
            return c;
        }

        // ================================================================== mallas

        /// <summary>Caja facetada con pivote en el centro y UVs a escala del mundo.</summary>
        public Mesh Box(Vector3 size, float tilesPerMeter = 0.5f)
        {
            string key = string.Format("box_{0:0.###}_{1:0.###}_{2:0.###}_{3:0.##}", size.x, size.y, size.z, tilesPerMeter);
            if (_meshes.TryGetValue(key, out var cached)) return cached;
            return SaveMesh(key, BuildBox(size, tilesPerMeter));
        }

        /// <summary>Prisma facetado de n lados, pivote en la base (rTop = 0 → pirámide).</summary>
        public Mesh Prism(int sides, float rBottom, float rTop, float height, float tilesPerMeter = 0.5f, bool centered = false)
        {
            string key = string.Format("prism_{0}_{1:0.###}_{2:0.###}_{3:0.###}_{4:0.##}_{5}", sides, rBottom, rTop, height, tilesPerMeter, centered ? "c" : "b");
            if (_meshes.TryGetValue(key, out var cached)) return cached;
            return SaveMesh(key, BuildPrism(sides, rBottom, rTop, height, tilesPerMeter, centered));
        }

        Mesh SaveMesh(string key, Mesh mesh)
        {
            string path = MeshDir + "/" + key.Replace('.', 'p') + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else
            {
                mesh.name = key;
                AssetDatabase.CreateAsset(mesh, path);
            }
            _meshes[key] = mesh;
            return mesh;
        }

        static Mesh BuildBox(Vector3 s, float t)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            Vector3 h = s * 0.5f;

            void Face(Vector3 normal, Vector3 u, Vector3 w, float du, float dw)
            {
                int i = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 hu = u * (du * 0.5f), hw = w * (dw * 0.5f);
                v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(du * t, 0)); uv.Add(new Vector2(du * t, dw * t)); uv.Add(new Vector2(0, dw * t));
                tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
            Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
            Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);

            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildPrism(int sides, float rb, float rt, float height, float t, bool centered)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            float y0 = centered ? -height * 0.5f : 0f, y1 = y0 + height;
            float perim = 2f * Mathf.PI * Mathf.Max(rb, rt);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i + 0.5f) / sides * Mathf.PI * 2f, a1 = (i + 1.5f) / sides * Mathf.PI * 2f;
                var d0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0));
                var d1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));
                Vector3 p0 = d0 * rb + Vector3.up * y0, p1 = d1 * rb + Vector3.up * y0;
                Vector3 p2 = d1 * rt + Vector3.up * y1, p3 = d0 * rt + Vector3.up * y1;
                Vector3 normal = Vector3.Cross(p2 - p0, p1 - p0).normalized;
                if (Vector3.Dot(normal, d0 + d1) < 0) normal = -normal;
                int b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                for (int k = 0; k < 4; k++) n.Add(normal);
                float u0 = i * perim / sides * t, u1 = (i + 1) * perim / sides * t;
                uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u1, height * t)); uv.Add(new Vector2(u0, height * t));
                tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }

            void Cap(float y, float r, bool up)
            {
                if (r <= 0.0001f) return;
                int c = v.Count;
                v.Add(new Vector3(0, y, 0)); n.Add(up ? Vector3.up : Vector3.down); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + 0.5f) / sides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r));
                    n.Add(up ? Vector3.up : Vector3.down);
                    uv.Add(new Vector2(0.5f + Mathf.Sin(a) * r * t, 0.5f + Mathf.Cos(a) * r * t));
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = c + 1 + i, b = c + 1 + (i + 1) % sides;
                    if (up) tri.AddRange(new[] { c, a, b });
                    else tri.AddRange(new[] { c, b, a });
                }
            }

            Cap(y1, rt, true);
            Cap(y0, rb, false);

            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
