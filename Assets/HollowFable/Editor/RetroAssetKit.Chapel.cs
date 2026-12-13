using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Extensión N64 / CGI Dark Fantasy (1996–2001) para P00 — La Capilla del Silencio.
    /// Texturas RGBA32 Uncompressed con FilterMode.Bilinear (muros, vitrales, frescos, lienzo, estandarte)
    /// y FilterMode.Trilinear (pavimentos), sobre URP/Simple Lit con especular satinado noventero.
    /// </summary>
    public sealed partial class RetroAssetKit
    {
        void BuildChapelPalette()
        {
            var stoneWet = SaveChapelTexture("T_P00_StoneWet", 128, P00StoneWet, 2, FilterMode.Bilinear, aniso: 4);
            var stoneVault = SaveChapelTexture("T_P00_StoneVault", 128, P00StoneVault, 2, FilterMode.Bilinear, aniso: 2);
            var stoneTrim = SaveChapelTexture("T_P00_StoneTrim", 64, P00StoneTrim, 2, FilterMode.Bilinear, aniso: 4);
            var flagstone = SaveChapelTexture("T_P00_Flagstone", 128, P00Flagstone, 2, FilterMode.Trilinear, aniso: 8);
            var rootBark = SaveChapelTexture("T_P00_RootBark", 64, P00RootBark, 2, FilterMode.Bilinear, aniso: 2);
            var niche = SaveChapelTexture("T_P00_OssuaryNiche", 64, P00OssuaryNiche, 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var stainedViolet = SaveChapelTexture("T_P00_StainedViolet", 128, P00StainedViolet, 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var frescoL = SaveChapelTexture("T_P00_FrescoLeft", 128, (x, y) => P00FrescoPanel(x, y, 0), 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var frescoC = SaveChapelTexture("T_P00_FrescoCenter", 128, (x, y) => P00FrescoPanel(x, y, 1), 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var frescoR = SaveChapelTexture("T_P00_FrescoRight", 128, (x, y) => P00FrescoPanel(x, y, 2), 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var oil = SaveChapelTexture("T_P00_AtriumOil", 128, P00AtriumOil, 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var banner = SaveChapelTexture("T_P00_Banner", 128, P00SacristyBanner, 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var crystal = SaveChapelTexture("T_P00_AmberCrystal", 64, P00AmberCrystal, 2, FilterMode.Bilinear, aniso: 2, clamp: true);
            var water = SaveChapelTexture("T_P00_CloisterWater", 128, P00CloisterWater, 2, FilterMode.Trilinear, aniso: 4);
            var fog = SaveChapelTexture("T_P00_BossFog", 64, P00BossFog, 2, FilterMode.Bilinear, aniso: 2);

            // Materiales primarios y de enmarcado (paleta exacta JSON + Docs/ArtReferences + Referencias_P00)
            Mat("P00_StoneWet", stoneWet, Color.white, 0.24f);
            Mat("P00_StoneCold", stoneWet, new Color(0.84f, 0.89f, 1.08f), 0.26f);
            Mat("P00_StoneViolet", stoneWet, new Color(0.94f, 0.80f, 1.16f), 0.26f);
            Mat("P00_StoneWarm", stoneWet, new Color(1.08f, 0.98f, 0.86f), 0.22f);
            Mat("P00_StoneVault", stoneVault, Color.white, 0.14f);
            Mat("P00_StoneTrim", stoneTrim, Color.white, 0.30f);
            Mat("P00_StoneTrimGold", stoneTrim, new Color(0.98f, 0.80f, 0.44f), 0.56f, new Color(0.10f, 0.07f, 0.02f));
            Mat("P00_Flagstone", flagstone, Color.white, 0.26f);
            Mat("P00_FlagstoneCold", flagstone, new Color(0.82f, 0.89f, 1.10f), 0.30f);
            Mat("P00_FlagstoneViolet", flagstone, new Color(0.92f, 0.78f, 1.16f), 0.30f);
            Mat("P00_FlagstoneWarm", flagstone, new Color(1.08f, 0.98f, 0.86f), 0.24f);
            Mat("P00_WaterBasinFloor", flagstone, new Color(0.24f, 0.30f, 0.48f), 0.35f);
            Mat("P00_RootBark", rootBark, Color.white, 0.10f);
            Mat("P00_OssuaryNiche", niche, Color.white, 0.06f);

            // Materiales rituales, vitrales, frescos, estandarte y cuadro al óleo
            Mat("P00_StainedViolet", stainedViolet, new Color(0.42f, 0.22f, 0.58f), 0.38f,
                new Color(1.0f, 0.76f, 1.0f), cullOff: true, emissionMap: stainedViolet);
            Mat("P00_FrescoLeft", frescoL, Color.white, 0.12f, new Color(0.24f, 0.18f, 0.09f), emissionMap: frescoL);
            Mat("P00_FrescoCenter", frescoC, Color.white, 0.14f, new Color(0.24f, 0.18f, 0.09f), emissionMap: frescoC);
            Mat("P00_FrescoRight", frescoR, Color.white, 0.12f, new Color(0.24f, 0.18f, 0.09f), emissionMap: frescoR);
            Mat("P00_AtriumOil", oil, Color.white, 0.22f, new Color(0.76f, 0.60f, 0.36f), emissionMap: oil);
            Mat("P00_Banner", banner, Color.white, 0.08f, new Color(0.08f, 0.05f, 0.10f), cullOff: true, emissionMap: banner);
            Mat("P00_AmberCrystal", crystal, new Color(0.90f, 0.58f, 0.20f), 0.55f,
                new Color(1.0f, 0.76f, 0.30f), emissionMap: crystal);
            Mat("P00_WaxIvory", _white, new Color(0.90f, 0.84f, 0.70f), 0.30f, new Color(0.14f, 0.10f, 0.04f));
            Mat("P00_BlueFlame", _white, new Color(0.20f, 0.45f, 0.85f), 0f, new Color(0.45f, 0.78f, 1.0f));
            Mat("P00_WineCloth", _cloth, new Color(0.42f, 0.13f, 0.20f), 0.08f);
            Mat("P00_SacristanMask", _white, new Color(0.78f, 0.75f, 0.70f), 0.26f, new Color(0.08f, 0.07f, 0.09f));
            Mat("P00_SacristanSkin", _white, new Color(0.62f, 0.60f, 0.64f), 0.18f);

            // Agua espejo oscuro del Claustro C02 y cortina de niebla de jefe C_BOSS_FOG
            TransparentSimpleLit("P00_CloisterWater", water, new Color(0.14f, 0.22f, 0.44f, 0.88f), 0.92f,
                                 new Color(0.09f, 0.15f, 0.34f));
            TransparentSimpleLit("P00_BossFog", fog, new Color(0.50f, 0.24f, 0.86f, 0.70f), 0.12f,
                                 new Color(0.38f, 0.16f, 0.68f), cullOff: true);

            // Haces aditivos: HollowFable/Particle lee canal R × vertex color, así que codificamos intensidad limpia en R
            ShaftMat("LightShaftViolet", SaveChapelTexture("T_ShaftViolet", 64,
                     (x, y) => Shaft(x, y, Color.white), 1, FilterMode.Bilinear, clamp: true), 0.92f);
            ShaftMat("LightPatchViolet", SaveChapelTexture("T_PatchViolet", 64,
                     P00VioletFloorPatch, 1, FilterMode.Bilinear, clamp: true), 0.78f);
            GlowMat("GlowAmberSoft", new Color(1.0f, 0.68f, 0.26f), 0.98f);
            GlowMat("GlowBlueWick", new Color(0.42f, 0.76f, 1.0f), 0.85f);
            GlowMat("P00_LootGlint", new Color(0.76f, 0.90f, 1.0f), 1.08f);

            // Materiales de objetos recogibles de P00 (frasco ámbar rojizo, venda de lino y nácar de polilla)
            Mat("P00_LifeFlaskGlass", crystal, new Color(0.76f, 0.22f, 0.15f), 0.76f, new Color(0.38f, 0.09f, 0.05f), emissionMap: crystal);
            Mat("P00_LinenClean", _cloth, new Color(0.80f, 0.76f, 0.68f), 0.08f);
            Mat("P00_MothNacre", _white, new Color(0.74f, 0.80f, 0.90f), 0.68f, new Color(0.14f, 0.20f, 0.30f));
        }

        /// <summary>Quad de haz de luz con color por vértice (HollowFable/Particle multiplica tex.r × vertexColor).</summary>
        public Mesh TintedShaftQuad(string key, Color topColor, Color bottomColor)
        {
            string fullKey = "shaft_" + key;
            if (_meshes.TryGetValue("P00/" + fullKey, out var cached) && cached != null) return cached;
            var m = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -1f, 0f), new Vector3(0.5f, -1f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 0f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) },
                colors = new[] { bottomColor, bottomColor, topColor, topColor },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            m.RecalculateBounds();
            return SaveCustomMesh("P00", fullKey, m);
        }

        void TransparentSimpleLit(string name, Texture2D tex, Color color, float specular, Color emission, bool cullOff = false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            var m = LoadOrCreate<Material>(MatDir + "/M_" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.shaderKeywords = new string[0];
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", cullOff ? 0f : 2f);
            m.SetFloat("_ReceiveShadows", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            if (specular > 0f)
            {
                m.EnableKeyword("_SPECULAR_COLOR");
                m.SetFloat("_SpecularHighlights", 1f);
                float k = Mathf.Lerp(0.14f, 0.78f, specular);
                m.SetColor("_SpecColor", new Color(k * 0.85f, k * 0.94f, k * 1.18f, 1f));
                m.SetFloat("_Smoothness", Mathf.Lerp(0.28f, 0.86f, specular));
            }
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            _materials[name] = m;
        }

        public Mesh SaveCustomMesh(string subFolder, string key, Mesh mesh)
        {
            string dir = MeshDir + "/" + subFolder;
            EnsureFolder(dir);
            string safe = key.Replace('.', 'p').Replace('-', 'm').Replace(':', '_');
            string path = dir + "/" + safe + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else
            {
                mesh.name = safe;
                AssetDatabase.CreateAsset(mesh, path);
            }
            _meshes[subFolder + "/" + safe] = mesh;
            return mesh;
        }

        static Texture2D SaveChapelTexture(string name, int size, Func<int, int, Color> pixel, int upscale,
                                           FilterMode filter, int aniso = 2, bool clamp = false)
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
                var c = Color.Lerp(Color.Lerp(S(x0, y0), S(x0 + 1, y0), tx),
                                   Color.Lerp(S(x0, y0 + 1), S(x0 + 1, y0 + 1), tx), ty);
                if (upscale > 1)
                {
                    float g = 1f + (Hash(x, y, name.Length * 37) - 0.5f) * 0.045f;
                    c = new Color(Mathf.Clamp01(c.r * g), Mathf.Clamp01(c.g * g), Mathf.Clamp01(c.b * g), c.a);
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
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.filterMode = filter;
            imp.mipmapEnabled = true;
            imp.anisoLevel = aniso;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // --------------------------------------------------------- patrones pintados N64 P00 (Ronda 1 mejorada)

        /// <summary>Sillería medieval envejecida #484D4A con sillares irregulares, juntas suavizadas, musgo y pátina N64.</summary>
        static Color P00StoneWet(int x, int y)
        {
            const int bh = 16;
            int row = y / bh;
            // Desfase irregular por hilada para romper el aspecto de rejilla mecánica
            int rowShift = ((int)(Hash(row, 3, 97) * 40f) + (row % 2) * 20) % 128;
            int bw = (row % 3 == 0) ? 32 : (row % 3 == 1 ? 42 : 26);
            int xo = (x + rowShift) % 128;
            int col = xo / bw;
            int lx = xo % bw, ly = y % bh;

            float mortarNoise = Fbm(x, y, 128, 99);
            bool isMortar = ly == 0 || lx == 0 || (ly == 1 && mortarNoise > 0.64f);
            if (isMortar)
            {
                var mortar = new Color(0.11f, 0.10f, 0.14f);
                var mossMortar = new Color(0.14f, 0.22f, 0.14f);
                return Color.Lerp(mortar, mossMortar, Mathf.Clamp01((mortarNoise - 0.54f) * 2.2f));
            }

            var ashGrey = new Color(0.31f, 0.33f, 0.32f);
            var warmLimestone = new Color(0.35f, 0.33f, 0.29f);
            var slateBlue = new Color(0.25f, 0.29f, 0.40f);
            var dampMoss = new Color(0.19f, 0.29f, 0.20f);

            float h = Hash(col, row, 101);
            Color c = h < 0.42f ? Color.Lerp(ashGrey, warmLimestone, h * 1.8f)
                    : h < 0.80f ? Color.Lerp(ashGrey, slateBlue, (h - 0.42f) * 1.8f)
                    : Color.Lerp(warmLimestone, slateBlue, 0.4f);

            float m1 = Fbm(x, y, 128, 103), m2 = Fbm(x + 31, y + 17, 128, 107);
            c = Color.Lerp(c, dampMoss, Mathf.Clamp01((m1 - 0.56f) * 2.3f) * 0.62f);
            c = Color.Lerp(c, new Color(0.29f, 0.25f, 0.36f), Mathf.Clamp01((m2 - 0.60f) * 2.1f) * 0.42f);

            // Veteado mineral fino + bisel pintado suave
            float streak = 0.93f + 0.14f * Mathf.Sin(y * 0.45f + m1 * 6.5f);
            float blockTone = 0.86f + 0.26f * Hash(col, row, 109);
            float grain = 0.86f + 0.28f * Fbm(x * 2, y * 2, 128, 113);
            float bevel = ly == bh - 1 ? 1.20f : ly == bh - 2 ? 1.07f : ly == 1 ? 0.78f : lx == 1 ? 1.08f : lx == bw - 1 ? 0.88f : 1f;
            return Shade(c, blockTone * grain * streak * bevel);
        }

        /// <summary>Piedra abovedada #282B3A con dovelas variadas y pátina de hollín.</summary>
        static Color P00StoneVault(int x, int y)
        {
            const int bh = 16;
            int row = y / bh;
            int bw = (row % 2 == 0) ? 32 : 42;
            int xo = (x + (row % 2) * 19) % 128;
            int ly = y % bh, lx = xo % bw;
            if (ly == 0 || lx == 0) return new Color(0.08f, 0.075f, 0.11f);
            var c = Color.Lerp(new Color(0.19f, 0.21f, 0.29f), new Color(0.24f, 0.23f, 0.33f), Hash(xo / bw, row, 127));
            float grain = 0.84f + 0.32f * Fbm(x, y, 128, 131);
            float bevel = ly == bh - 1 ? 1.15f : ly == 1 ? 0.80f : 1f;
            return Shade(c, grain * bevel);
        }

        /// <summary>Sillar moldurado para zócalos, impostas, arcos, jambas y pilares.</summary>
        static Color P00StoneTrim(int x, int y)
        {
            bool border = y == 0 || y == 63 || x == 0 || x == 32;
            if (border) return new Color(0.11f, 0.10f, 0.15f);
            var c = Color.Lerp(new Color(0.34f, 0.35f, 0.40f), new Color(0.39f, 0.37f, 0.35f), Fbm(x, y, 64, 135) * 0.5f);
            float grain = 0.88f + 0.24f * Fbm(x, y, 64, 137);
            float highlight = (y == 1 || y == 61 || x == 1 || x == 33) ? 1.18f : (y == 2 || y == 62) ? 0.86f : 1f;
            return Shade(c, grain * highlight);
        }

        /// <summary>Losas irregulares de pavimento antiguo #575550 con desgaste de pisadas, musgo y pátina satinada.</summary>
        static Color P00Flagstone(int x, int y)
        {
            const int th = 16;
            int row = y / th;
            int tw = (row % 3 == 0) ? 32 : (row % 3 == 1 ? 26 : 42);
            int shift = ((int)(Hash(row, 11, 143) * 48f) + row * 17) % 128;
            int xo = (x + shift) % 128;
            int col = xo / tw;
            int lx = xo % tw, ly = y % th;

            float f = Fbm(x, y, 128, 149);
            if (lx == 0 || ly == 0)
            {
                bool mossy = f > 0.55f;
                return mossy ? new Color(0.15f, 0.24f, 0.15f) : new Color(0.11f, 0.105f, 0.14f);
            }
            var warmStone = new Color(0.36f, 0.35f, 0.32f);
            var coolSlate = new Color(0.30f, 0.32f, 0.40f);
            var wornBuff = new Color(0.40f, 0.37f, 0.33f);
            float h = Hash(col, row, 151);
            var c = h < 0.45f ? Color.Lerp(warmStone, coolSlate, h * 1.8f) : Color.Lerp(warmStone, wornBuff, (h - 0.45f) * 1.3f);

            float patch = Fbm(x + 17, y + 41, 128, 157);
            if (patch > 0.63f && (lx < 4 || ly < 3))
                c = Color.Lerp(c, new Color(0.18f, 0.29f, 0.18f), 0.48f);

            float tone = 0.86f + 0.26f * Hash(col, row, 163);
            float grain = 0.85f + 0.30f * Fbm(x * 2, y * 2, 128, 167);
            float bevel = (ly == th - 1 || lx == 1) ? 1.14f : (ly == 1 || lx == tw - 1) ? 0.84f : 1f;
            return Shade(c, tone * grain * bevel);
        }

        /// <summary>Corteza nudosa orgánica de raíces gigantes (C01 y C02).</summary>
        static Color P00RootBark(int x, int y)
        {
            float streak = Mathf.Sin(x * 0.48f + Fbm(x, y, 64, 173) * 6.0f) * 0.5f + 0.5f;
            var dark = new Color(0.17f, 0.12f, 0.10f);
            var mid = new Color(0.38f, 0.27f, 0.20f);
            var c = Color.Lerp(dark, mid, streak);
            float moss = Mathf.Clamp01((Fbm(x + 21, y, 64, 179) - 0.58f) * 2.6f);
            c = Color.Lerp(c, new Color(0.17f, 0.28f, 0.17f), moss * 0.55f);
            return Shade(c, 0.86f + 0.28f * Fbm(x, y, 64, 181));
        }

        /// <summary>Nicho funerario arqueado de C03: arco de sillería y fondo profundo #08070B.</summary>
        static Color P00OssuaryNiche(int x, int y)
        {
            float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
            float dx = (u - 0.5f) * 2f;
            float archY = (v - 0.58f) / 0.38f;
            bool archFrame = Mathf.Abs(dx) > 0.86f || v < 0.06f || (v > 0.58f && (dx * dx + archY * archY) > 0.78f);
            if (archFrame)
            {
                bool rim = Mathf.Abs(dx) < 0.92f && (v < 0.58f || (dx * dx + archY * archY) < 0.94f);
                var stone = rim ? new Color(0.22f, 0.23f, 0.28f) : new Color(0.30f, 0.31f, 0.36f);
                return Shade(stone, 0.85f + 0.25f * Fbm(x, y, 64, 191));
            }
            var bg = new Color(0.032f, 0.028f, 0.048f);
            return Shade(bg, 0.85f + 0.30f * Fbm(x, y, 64, 197));
        }

        /// <summary>Vitral gótico violeta-magenta saturado (C06 y C07): lancetas emplomadas con tracería ojival y roseta luminosa.</summary>
        static Color P00StainedViolet(int x, int y)
        {
            float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 128f;
            float dx = (u - 0.5f) * 2f;
            float archR = v > 0.64f ? Mathf.Abs(dx) + Mathf.Pow((v - 0.64f) / 0.36f, 1.40f) * 0.88f : Mathf.Abs(dx);
            if (archR > 0.94f || v < 0.03f) return new Color(0.05f, 0.04f, 0.07f);

            bool mullion = Mathf.Abs(u - 0.33f) < 0.016f || Mathf.Abs(u - 0.67f) < 0.016f ||
                           Mathf.Abs(v - 0.26f) < 0.014f || Mathf.Abs(v - 0.52f) < 0.014f;
            float roseDist = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.76f));
            bool roseLead = Mathf.Abs(roseDist - 0.16f) < 0.016f || Mathf.Abs(roseDist - 0.075f) < 0.013f;
            float diag1 = Mathf.Abs(((x + y) % 20) - 10) / 10f;
            float diag2 = Mathf.Abs(((x - y + 256) % 20) - 10) / 10f;
            bool diamondLead = diag1 < 0.11f || diag2 < 0.11f;
            if (mullion || roseLead || diamondLead) return new Color(0.06f, 0.04f, 0.09f);

            int cellX = (x + y) / 20, cellY = (x - y + 256) / 20;
            float h = Hash(cellX, cellY, 211);
            var deepViolet = new Color(0.38f, 0.12f, 0.72f);
            var amethyst = new Color(0.68f, 0.24f, 0.98f);
            var hotMagenta = new Color(0.92f, 0.30f, 0.92f);
            var glowingLilac = new Color(0.88f, 0.56f, 1.0f);
            Color glass = h < 0.28f ? deepViolet : h < 0.66f ? amethyst : h < 0.90f ? hotMagenta : glowingLilac;
            if (roseDist < 0.16f) glass = Color.Lerp(glass, glowingLilac, 0.50f);
            float glow = (0.84f + 0.30f * Fbm(x, y, 128, 223)) * (1.12f - 0.22f * Mathf.Abs(dx));
            return Shade(glass, glow);
        }

        /// <summary>Tríptico mural sacro bizantino en oro viejo, ocre y carmesí desgastado para C08 (0=izq, 1=centro sobre puerta, 2=der).</summary>
        static Color P00FrescoPanel(int x, int y, int part)
        {
            float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 128f;
            float gu = part == 0 ? Mathf.Lerp(0.02f, 0.38f, u)
                     : part == 1 ? Mathf.Lerp(0.38f, 0.62f, u)
                     : Mathf.Lerp(0.62f, 0.98f, u);

            var wall = P00StoneWet(x, y);
            float wear = Fbm(x, y, 128, 227 + part * 7);
            float plasterMask = Mathf.Clamp01((Mathf.Min(Mathf.Min(u, 1f - u) * 7f, Mathf.Min(v, 1f - v) * 7f) - 0.12f) * 1.5f);

            var goldBright = new Color(0.88f, 0.70f, 0.36f);
            var goldAged = new Color(0.68f, 0.51f, 0.26f);
            var robeOchre = new Color(0.76f, 0.58f, 0.30f);
            var crimson = new Color(0.48f, 0.20f, 0.26f);
            var ivory = new Color(0.82f, 0.77f, 0.66f);
            var muralBg = new Color(0.30f, 0.25f, 0.36f);

            // Gran arco dorado que abarca el testero norte (como C08_Altar.jpg)
            Vector2 archC = new Vector2(0.5f, 0.28f);
            float archD = Vector2.Distance(new Vector2(gu, v * 0.72f), archC);
            Color mural = Color.Lerp(muralBg, goldAged, Mathf.Clamp01(0.55f - archD) * 0.55f);
            if (Mathf.Abs(archD - 0.44f) < 0.032f || Mathf.Abs(archD - 0.38f) < 0.014f)
                mural = goldBright;

            // Rayos radiales sutiles desde el centro
            float ang = Mathf.Atan2(v - 0.55f, gu - 0.5f);
            float rays = Mathf.Sin(ang * 28f) * 0.5f + 0.5f;
            if (archD < 0.42f && v > 0.25f)
                mural = Color.Lerp(mural, goldBright, rays * 0.22f);

            if (part == 1)
            {
                // Figura central velada con halo dorado, manto de oro viejo y báculo/campana ritual (sin spoilers de canon)
                float dx = Mathf.Abs(u - 0.5f);
                float haloD = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.74f));
                if (haloD < 0.22f && haloD > 0.11f) mural = Shade(goldBright, 1.12f);
                // Túnica bizantina plisada
                if (v < 0.68f && dx < Mathf.Lerp(0.32f, 0.13f, v / 0.68f))
                {
                    float folds = 0.85f + 0.25f * Mathf.Sin(u * 42f + v * 6f);
                    mural = Shade(Color.Lerp(robeOchre, goldBright, 0.45f), folds);
                    if (dx < 0.055f) mural = Shade(crimson, folds * 1.1f); // estola central
                }
                // Capucha y máscara lisa pálida
                if (haloD <= 0.11f)
                    mural = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.73f)) < 0.065f ? ivory : goldAged;
            }
            else
            {
                // Procesión lateral de acólitos encapuchados / alas plegadas doradas mirando hacia el altar central
                float figU = part == 0 ? 0.58f : 0.42f;
                float dx = Mathf.Abs(u - figU);
                float haloD = Vector2.Distance(new Vector2(u, v), new Vector2(figU, 0.66f));
                if (haloD < 0.16f && haloD > 0.08f) mural = goldBright;
                if (v > 0.06f && v < 0.62f && dx < Mathf.Lerp(0.28f, 0.11f, v / 0.62f))
                {
                    float folds = 0.84f + 0.26f * Mathf.Sin(u * 38f);
                    mural = Shade(Color.Lerp(crimson, goldBright, 0.62f), folds);
                }
                if (haloD <= 0.08f) mural = ivory;

                // Ala/estandarte secundario exterior
                float outerU = part == 0 ? 0.24f : 0.76f;
                if (v > 0.08f && v < 0.54f && Mathf.Abs(u - outerU) < 0.12f)
                    mural = Color.Lerp(goldAged, crimson, 0.38f + 0.3f * Mathf.Sin(v * 30f));
            }

            // Desconchones envejecidos que dejan asomar la piedra debajo
            float chip = Mathf.Clamp01((wear - 0.26f) * 2.2f);
            var res = Color.Lerp(wall, mural, plasterMask * chip * 0.90f);
            return Shade(res, 0.90f + 0.22f * Fbm(x * 2, y * 2, 128, 233));
        }

        /// <summary>Óleo arquitectónico de C09 (idéntico a C09_Primer_marco.jpg): nave gótica bañada en sol dorado, columnas, bóveda de crucería, escalinata y ventanal radiante.</summary>
        static Color P00AtriumOil(int x, int y)
        {
            float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 128f;
            float sdx = u - 0.5f;
            float dx = Mathf.Abs(sdx) * 2f; // 0 centro .. 1 borde

            var shadowUmber = new Color(0.11f, 0.07f, 0.06f);
            var warmMasonry = new Color(0.36f, 0.23f, 0.13f);
            var sunlitStone = new Color(0.74f, 0.48f, 0.22f);
            var goldenAmber = new Color(0.98f, 0.72f, 0.30f);
            var blazingSun = new Color(1.0f, 0.93f, 0.62f);

            // Fondo en perspectiva cálida hacia el punto de fuga (0.5, 0.44)
            float radialGlow = Mathf.Exp(-Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.48f)) * 2.6f);
            Color c = Color.Lerp(shadowUmber, sunlitStone, Mathf.Clamp01(radialGlow * 1.25f));

            // Tres crujías de columnas góticas y arcos ojivales en perspectiva hacia el centro
            for (int bay = 0; bay < 3; bay++)
            {
                float colX = 0.86f - bay * 0.23f;       // posición X en [0..1] desde el centro
                float colW = 0.085f - bay * 0.018f;
                float springV = 0.56f - bay * 0.04f;
                float crownV = 0.95f - bay * 0.12f;
                float floorBaseV = 0.05f + bay * 0.09f;

                // Fuste de columna con borde interior bañado en oro
                if (v >= floorBaseV && v <= springV && Mathf.Abs(dx - colX) < colW)
                {
                    bool innerRim = dx < colX && (colX - dx) > colW * 0.45f;
                    c = innerRim ? Color.Lerp(warmMasonry, goldenAmber, 0.65f) : Color.Lerp(shadowUmber, warmMasonry, 0.42f);
                }

                // Arco ojival gótico que cierra la bóveda arriba
                if (v > springV && dx <= colX + colW)
                {
                    float tArch = Mathf.Clamp01(1f - dx / Mathf.Max(0.01f, colX));
                    float archCurveV = Mathf.Lerp(springV, crownV, Mathf.Pow(tArch, 0.72f));
                    if (Mathf.Abs(v - archCurveV) < 0.036f)
                        c = Color.Lerp(shadowUmber, sunlitStone, 0.48f);
                    else if (v > archCurveV + 0.036f)
                        c = Color.Lerp(c, shadowUmber, 0.35f);
                }
            }

            // Gran ventanal gótico trilobulado incandescente en el fondo de la nave
            float winW = 0.19f;
            float winArchTop = 0.66f;
            bool inWin = dx < winW && v > 0.34f && v < winArchTop &&
                         (v < 0.54f || dx < winW * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow((v - 0.54f) / 0.12f, 2f))));
            if (inWin)
            {
                bool tracery = Mathf.Abs(dx - 0.068f) < 0.011f || Mathf.Abs(dx) < 0.009f ||
                               Mathf.Abs(v - 0.46f) < 0.010f || Mathf.Abs(v - 0.55f) < 0.010f;
                c = tracery ? warmMasonry : Color.Lerp(goldenAmber, blazingSun, Mathf.Clamp01(1.1f - dx * 3.2f));
            }

            // Escalinata central y nave bañada por haces oblicuos de sol
            if (v <= 0.35f)
            {
                float perspW = Mathf.Lerp(0.76f, 0.21f, v / 0.35f);
                if (dx < perspW)
                {
                    float centerHot = Mathf.Pow(Mathf.Clamp01(1f - dx / perspW), 1.4f);
                    bool riser = (v > 0.16f) && ((y % 4) == 0);
                    Color stairCol = Color.Lerp(warmMasonry, blazingSun, centerHot * 0.85f);
                    c = riser ? Shade(stairCol, 0.62f) : stairCol;
                }
            }

            // Haces diagonales cálidos cruzando el aire del cuadro
            float sunBeam = Mathf.Exp(-Mathf.Pow((sdx + (v - 0.52f) * 0.42f) / 0.16f, 2f)) * Mathf.Clamp01(1.1f - Mathf.Abs(v - 0.42f) * 2.2f);
            c = Color.Lerp(c, blazingSun, sunBeam * 0.24f);

            // Textura de pincelada empastada al óleo + viñeteado suave en el borde del bastidor
            float vignette = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 10f);
            c = Color.Lerp(shadowUmber, c, Mathf.Lerp(0.45f, 1f, vignette));
            float brush = 0.90f + 0.20f * Fbm(x * 2, y * 2, 128, 239);
            return Shade(c, brush);
        }

        /// <summary>Estandarte ritual de C-S3: paño violeta #493252 con estrella geométrica de 8 puntas en oro #BA9355.</summary>
        static Color P00SacristyBanner(int x, int y)
        {
            float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 128f;
            var cloth = new Color(0.31f, 0.19f, 0.36f);
            var gold = new Color(0.84f, 0.66f, 0.36f);
            float fold = 0.86f + 0.22f * Mathf.Sin(u * Mathf.PI * 5f);
            var c = Shade(cloth, fold * (0.90f + 0.20f * Fbm(x, y, 128, 241)));

            if (Mathf.Abs(u - 0.07f) < 0.013f || Mathf.Abs(u - 0.93f) < 0.013f || Mathf.Abs(v - 0.06f) < 0.013f)
                return Shade(gold, fold);

            float dx = u - 0.5f, dy = (v - 0.56f) * 1.32f;
            float adx = Mathf.Abs(dx), ady = Mathf.Abs(dy);
            float d1 = Mathf.Abs(adx - ady) * 0.707f, r = Mathf.Sqrt(dx * dx + dy * dy);
            bool mainCross = (adx < 0.019f && dy > -0.34f && dy < 0.26f) || (ady < 0.019f && adx < 0.24f);
            bool diagRays = d1 < 0.014f && r < 0.18f;
            bool ring = Mathf.Abs(r - 0.075f) < 0.011f;
            if (mainCross || diagRays || ring)
                c = Shade(gold, 1.12f * fold);
            return c;
        }

        /// <summary>Monolito piramidal de ámbar de los Santuarios (C-S1, C-S2, C-S3): fuego cristalino interno veteado.</summary>
        static Color P00AmberCrystal(int x, int y)
        {
            float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
            float core = Mathf.Pow(1f - v * 0.78f, 1.35f);
            float veins = Fbm(x * 2, y, 64, 251);
            float sparks = Fbm(x + 13, y * 2, 64, 253);
            var whiteGold = new Color(1.0f, 0.94f, 0.62f);
            var brightAmber = new Color(0.98f, 0.62f, 0.20f);
            var deepOchre = new Color(0.62f, 0.30f, 0.10f);
            var c = Color.Lerp(deepOchre, brightAmber, Mathf.Clamp01(0.35f + core * 0.85f + veins * 0.35f));
            c = Color.Lerp(c, whiteGold, Mathf.Clamp01((core * veins - 0.22f) * 2.1f + (sparks > 0.68f ? 0.35f : 0f)));
            if (Mathf.Abs(u - 0.5f) > 0.44f) c = Shade(c, 1.15f);
            return c;
        }

        /// <summary>Agua espejo oscuro del Claustro C02 con reflejo central lunar/cielo y sombras de arcadas laterales.</summary>
        static Color P00CloisterWater(int x, int y)
        {
            float u = (x + 0.5f) / 128f, v = (y + 0.5f) / 128f;
            float dx = Mathf.Abs(u - 0.5f) * 2f;
            float w1 = Fbm(x, y * 2, 128, 257), w2 = Fbm(x + 23, y + 37, 128, 263);
            float ripple = w1 * 0.65f + w2 * 0.35f;

            var abyssEdge = new Color(0.04f, 0.06f, 0.14f);
            var indigoMirror = new Color(0.13f, 0.21f, 0.44f);
            var skyGleam = new Color(0.34f, 0.48f, 0.82f);

            // Franja central que refleja el cielo nocturno abierto entre las arcadas
            float skyBand = Mathf.Clamp01(1f - Mathf.Pow(dx / 0.78f, 1.8f));
            Color c = Color.Lerp(abyssEdge, indigoMirror, skyBand);
            float shimmer = Mathf.Clamp01((ripple - 0.44f) * 2.6f) * skyBand * Mathf.Lerp(0.55f, 1f, v);
            c = Color.Lerp(c, skyGleam, shimmer * 0.65f);
            return new Color(c.r, c.g, c.b, Mathf.Lerp(0.92f, 0.84f, skyBand));
        }

        /// <summary>Niebla ritual violeta para C_BOSS_FOG en Z=142.</summary>
        static Color P00BossFog(int x, int y)
        {
            float n = Fbm(x, y, 64, 269);
            var dark = new Color(0.22f, 0.08f, 0.42f);
            var bright = new Color(0.68f, 0.36f, 0.98f);
            var c = Color.Lerp(dark, bright, n);
            return new Color(c.r, c.g, c.b, 0.58f + 0.30f * n);
        }

        /// <summary>Máscara de emplomado en canal R para proyectar luz violeta por vertexColor en HollowFable/Particle.</summary>
        static Color P00VioletFloorPatch(int x, int y)
        {
            float u = (x + 0.5f) / 64f, v = (y + 0.5f) / 64f;
            float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 6.5f);
            bool grid = (x % 16) < 2 || (y % 16) < 2 || Mathf.Abs(((x + y) % 16) - 8) < 1.35f;
            float k = edge * (grid ? 0.14f : 0.92f) * (0.82f + 0.28f * Hash(x / 8, y / 8, 271));
            return new Color(k, k, k, 1f);
        }
    }
}
