using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Fables;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Player;
using HollowFable.Progression;
using HollowFable.UI;
using HollowFable.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Construye el prototipo completo desde código:
    ///   Menú: Hollow Fable → Construir prototipo
    ///   Batch: Unity -batchmode -executeMethod HollowFable.EditorTools.HollowFableBuilder.BuildAllBatch
    /// Genera texturas, materiales, mallas, armas (ScriptableObjects), prefabs, las escenas
    /// MainMenu, el capítulo I (SilentChapel, Atrio, Valle), URP y los ajustes del proyecto.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string Root = RetroAssetKit.Root;
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string WeaponDir = Root + "/ScriptableObjects/Weapons";
        const string SettingsDir = Root + "/Settings";

        static RetroAssetKit K;
        static WeaponData _sword, _claw, _bruteClaw;
        static GameObject _pKnight, _pHollow, _pBrute, _pCorista, _pMoth, _pShrine, _pStatue, _pRelic, _pGate, _pRift, _pArch, _pRemnant, _pBrazier, _pStall;
        static SkinnedModel _knightModel, _goblinModel, _cap01Model, _cap02Model, _cap05Model;
        static SkinnedModel.Instance _knightInst;
        static Material _mKnight, _mKnightCape, _mGoblin, _mCap01, _mCap02, _mCap05;

        [MenuItem("Hollow Fable/Construir prototipo", priority = 0)]
        public static void BuildAllMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
            EditorSceneManager.OpenScene(SceneDir + "/SilentChapel.unity");
        }

        public static void BuildAllBatch()
        {
            BuildAll();
            Debug.Log("[HollowFable] Prototipo construido.");
        }

        static void BuildAll()
        {
            foreach (var d in new[] { PrefabDir, SceneDir, WeaponDir, SettingsDir, Root + "/Animations" })
                RetroAssetKit.EnsureFolder(d);

            ConfigureProject();
            ConfigureURP();
            AudioMixerBuilder.Build(Root + "/Resources/Audio/HF_Mixer.mixer");

            ConfigureUIKit();
            K = new RetroAssetKit();
            K.BuildTexturesAndMaterials();
            BuildWeapons();
            BuildBossWeapons();
            BuildProgressionBalance();
            BuildFableData();
            BuildPrefabs();
            _pSacristan = SavePrefab(BuildSacristan(), "Jefe_SacristanCiego");
            _pKing = SavePrefab(BuildKing(), "Jefe_ReyDeLosPeregrinos");
            AssetDatabase.SaveAssets();

            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(BuildMainMenu(), true),
            };
            // Capítulo I: P00, el Atrio y P01 sobre la geometría del layout JSON (bloques B y C).
            foreach (var path in BuildChapterScenes()) scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        /// <summary>Datos de balance de los cuatro atributos (Resources/ProgressionBalance), con las cifras del canon.</summary>
        static void BuildProgressionBalance()
        {
            string dir = Root + "/Resources";
            RetroAssetKit.EnsureFolder(dir);
            string path = dir + "/ProgressionBalance.asset";
            if (AssetDatabase.LoadAssetAtPath<ProgressionBalance>(path) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ProgressionBalance>(), path);
        }

        // ================================================================= proyecto

        static void ConfigureProject()
        {
            PlayerSettings.companyName = "Hollow Fable";
            PlayerSettings.productName = "The Hollow Fable";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            // Active Input Handling = Both (Input System + clásico).
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps.Length > 0)
            {
                var so = new SerializedObject(ps[0]);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null)
                {
                    prop.intValue = 2;
                    so.ApplyModifiedProperties();
                }
            }
        }

        static void ConfigureURP()
        {
            string assetPath = SettingsDir + "/HF_URP.asset";
            string rendererPath = SettingsDir + "/HF_URP_Renderer.asset";

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
                if (create != null)
                    renderer = (UniversalRendererData)create.Invoke(null, new object[] { rendererPath, RendererType.UniversalRenderer, false, "Renderer" });
                else
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, rendererPath);
                }
            }

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            // Render limpio a resolución nativa: bordes poligonales suavizados (MSAA 4x), sin HDR ni
            // post-procesado. Sin shadow maps (sombras "blob"). Forward+ con luces adicionales por píxel:
            // los suelos son quads grandes y las antorchas deben iluminarlos sin límite de 4 luces por objeto.
            asset.msaaSampleCount = 4;
            asset.supportsHDR = false;
            asset.renderScale = 1f;
            asset.shadowDistance = 0f;
            var aso = new SerializedObject(asset);
            SetSerialized(aso, "m_MainLightShadowsSupported", 0);
            SetSerialized(aso, "m_AdditionalLightShadowsSupported", 0);
            SetSerialized(aso, "m_AdditionalLightsRenderingMode", 1); // PerPixel
            SetSerialized(aso, "m_AdditionalLightsPerObjectLimit", 8);
            SetSerialized(aso, "m_SupportsLightLayers", 1); // capas de render: el contorno solo toca al Desnombrado
            SetSerialized(aso, "m_UpscalingFilter", 0);
            aso.ApplyModifiedPropertiesWithoutUndo();
            var rso = new SerializedObject(renderer);
            SetSerialized(rso, "m_RenderingMode", 2); // Forward+
            rso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(asset);

            GraphicsSettings.defaultRenderPipeline = asset;
            int levels = QualitySettings.names.Length;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < levels; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        // =================================================================== armas

        static void BuildWeapons()
        {
            _sword = Weapon("EspadaHueca", "Espada hueca",
                "Hoja de hierro sin filo propio: corta con lo que su portador olvidó.",
                new AttackData { damage = 24, poiseDamage = 14, staminaCost = 16, windup = 0.2f, active = 0.14f, recovery = 0.38f, cancelAt = 0.45f, reach = 1.6f, radius = 0.8f, lunge = 0.55f },
                new AttackData { damage = 46, poiseDamage = 32, staminaCost = 30, windup = 0.55f, active = 0.18f, recovery = 0.55f, cancelAt = 0.5f, reach = 1.8f, radius = 0.95f, lunge = 0.9f });

            _claw = Weapon("GarraHueca", "Garra hueca", "Uñas de cera endurecida.",
                new AttackData { damage = 16, poiseDamage = 14, staminaCost = 0, windup = 0.55f, active = 0.14f, recovery = 0.65f, reach = 1.3f, radius = 0.7f, lunge = 0.5f },
                new AttackData { damage = 28, poiseDamage = 30, staminaCost = 0, windup = 0.95f, active = 0.18f, recovery = 0.9f, reach = 1.5f, radius = 0.9f, lunge = 1.1f });

            _bruteClaw = Weapon("GarraDesfigurada", "Garra desfigurada", "Ya no recuerda haber sido una mano.",
                new AttackData { damage = 30, poiseDamage = 30, staminaCost = 0, windup = 0.75f, active = 0.18f, recovery = 0.8f, reach = 1.9f, radius = 1.0f, lunge = 0.8f },
                new AttackData { damage = 52, poiseDamage = 60, staminaCost = 0, windup = 1.2f, active = 0.22f, recovery = 1.1f, reach = 2.2f, radius = 1.3f, lunge = 1.4f });
        }

        static WeaponData Weapon(string file, string name, string desc, AttackData light, AttackData heavy)
        {
            string path = WeaponDir + "/" + file + ".asset";
            var w = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
            if (w == null)
            {
                w = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(w, path);
            }
            w.displayName = name;
            w.description = desc;
            w.light = light;
            w.heavy = heavy;
            EditorUtility.SetDirty(w);
            return w;
        }

        static void SetSerialized(SerializedObject so, string prop, int value)
        {
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning("[HollowFable] Propiedad URP no encontrada: " + prop); return; }
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value != 0;
            else p.intValue = value;
        }

        // ================================================================ helpers

        static AtmosphereProfile _defaultAtmo;
        static AtmosphereProfile DefaultAtmo => _defaultAtmo != null ? _defaultAtmo : (_defaultAtmo = ScriptableObject.CreateInstance<AtmosphereProfile>());

        /// <summary>Luz puntual cálida (o del color dado) con destello aditivo y parpadeo opcional.</summary>
        static GameObject PointGlow(Transform parent, Vector3 pos, Color color, float range, float intensity,
                                    string glowMat, float glowSize, float flicker)
        {
            var go = Node("Luz", parent, pos);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            bool warm = color.r > color.b * 1.5f;
            if (warm)
            {
                // Fuego de las referencias: naranja saturado (#E68F5D) que baña muro y suelo en 3-5 m.
                var p = _atmo != null ? _atmo : DefaultAtmo;
                color = Color.Lerp(color, p.warmLight, 0.6f);
                intensity *= p.warmIntensity;
                range *= p.warmRange;
            }
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            var glow = Node("Destello", go.transform, Vector3.zero);
            glow.transform.localScale = Vector3.one * glowSize;
            glow.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
            var mr = glow.AddComponent<MeshRenderer>();
            mr.sharedMaterial = K.M(glowMat);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (flicker > 0f)
            {
                var f = go.AddComponent<LightFlicker>();
                f.target = light;
                f.glow = glow.transform;
                f.amount = flicker;
                if (warm && glowMat == "GlowFire")
                {
                    // Llama animada y brasas (VfxService) sobre la llama de geometría ("Fuego" hermano), o bajo la luz.
                    var flamePart = parent != null ? parent.Find("Fuego") : null;
                    var fxNode = flamePart != null
                        ? Node("FuegoVfx", parent, flamePart.localPosition)
                        : Node("FuegoVfx", go.transform, new Vector3(0, -0.25f, 0));
                    var fx = fxNode.AddComponent<AmbientVfx>();
                    fx.kind = AmbientVfx.Kind.Fire;
                    fx.amount = Mathf.Clamp(glowSize / 1.6f, 0.5f, 1.4f);
                    go.AddComponent<AudioSource>().playOnAwake = false;
                    var e = go.AddComponent<AmbientEmitter>();
                    e.kind = LoopSfx.Fire;
                    e.volume = 0.45f;
                }
            }
            return go;
        }

        static GameObject Node(string name, Transform parent, Vector3 pos, Vector3 euler = default)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            return go;
        }

        static GameObject Part(string name, Transform parent, Mesh mesh, string mat, Vector3 pos, Vector3 euler = default)
        {
            var go = Node(name, parent, pos, euler);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = K.M(mat);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        /// <summary>Pieza con colisión (cajas: BoxCollider; resto: MeshCollider).</summary>
        static GameObject Solid(string name, Transform parent, Mesh mesh, string mat, Vector3 pos, Vector3 euler = default, bool box = true)
        {
            var go = Part(name, parent, mesh, mat, pos, euler);
            if (box) go.AddComponent<BoxCollider>();
            else go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static Mesh B(float x, float y, float z, float t = 2f) => K.Box(new Vector3(x, y, z), t);

        static GameObject SavePrefab(GameObject go, string name)
        {
            string path = PrefabDir + "/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, float yaw = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            return go;
        }

        // ================================================================ prefabs

        static void LoadModels()
        {
            // Personajes con esqueleto preparados en Blender por ArtSource/rig_characters.py (si faltan, se usan los procedurales).
            string proj = Path.GetDirectoryName(Application.dataPath);
            string meshDir = Root + "/Art/Meshes/Modelos";
            // El Desnombrado viene riggeado a mano (ArtSource/desnombrado_rig.blend → export_desnombrado.py).
            _knightModel = SkinnedModel.Load(Path.Combine(proj, "ArtSource/desnombrado.hfskin.json"), "Caballero", meshDir);
            _goblinModel = SkinnedModel.Load(Path.Combine(proj, "ArtSource/duende.hfskin.json"), "Duende", meshDir);
            _cap01Model = SkinnedModel.Load(Path.Combine(proj, "ArtSource/cap01_peregrino.hfskin.json"), "CAP01_Peregrino", meshDir);
            _cap02Model = SkinnedModel.Load(Path.Combine(proj, "ArtSource/cap02_polilla.hfskin.json"), "CAP02_Polilla", meshDir);
            _cap05Model = SkinnedModel.Load(Path.Combine(proj, "ArtSource/cap05_tumba.hfskin.json"), "CAP05_TumbaErrante", meshDir);
            EnsureSourceTexture(proj, "T_Caballero.png");
            EnsureSourceTexture(proj, "T_CaballeroCapa.png");
            EnsureSourceTexture(proj, "T_Caballero_Emision.png");
            EnsureSourceTexture(proj, "T_CAP01_Peregrino.png");
            EnsureSourceTexture(proj, "T_CAP02_Polilla.png");
            EnsureSourceTexture(proj, "T_CAP05_Tumba.png");
            // La rendija en V del yelmo va pintada en el atlas: su máscara es el mapa de emisión.
            _mKnight = K.TexturedMaterial("Caballero", Root + "/Art/Textures/T_Caballero.png", 1.45f, 0.45f,
                                          Root + "/Art/Textures/T_Caballero_Emision.png", new Color(0.8f, 0.92f, 1f));
            // El manto es una lámina de una cara: se pinta por las dos.
            _mKnightCape = K.TexturedMaterial("CaballeroCapa", Root + "/Art/Textures/T_CaballeroCapa.png", 1.45f, 0.15f, cullOff: true);
            _mGoblin = K.TexturedMaterial("Duende", Root + "/Art/Textures/T_Duende.png", 1.1f, 0.2f);
            _mCap01 = K.TexturedMaterial("CAP01_Peregrino", Root + "/Art/Textures/T_CAP01_Peregrino.png", 1.25f, 0.14f);
            _mCap02 = K.TexturedMaterial("CAP02_Polilla", Root + "/Art/Textures/T_CAP02_Polilla.png", 1.3f, 0.18f, cullOff: true);
            _mCap05 = K.TexturedMaterial("CAP05_TumbaErrante", Root + "/Art/Textures/T_CAP05_Tumba.png", 1.25f, 0.22f);
            if (_knightModel == null || _mKnight == null) Debug.LogWarning("[HollowFable] Sin modelo del caballero: se usa el procedural.");
            if (_goblinModel == null || _mGoblin == null) Debug.LogWarning("[HollowFable] Sin modelo del duende: la caseta no tendrá mercader.");
            if (_cap01Model == null || _mCap01 == null) Debug.LogWarning("[HollowFable] Sin modelo CAP01_Peregrino: se usa el Hueco procedural.");
            if (_cap02Model == null || _mCap02 == null) Debug.LogWarning("[HollowFable] Sin modelo CAP02_Polilla: la polilla usará geometría procedural.");
            if (_cap05Model == null || _mCap05 == null) Debug.LogWarning("[HollowFable] Sin modelo CAP05_TumbaErrante: se usa el Hueco desfigurado procedural.");
        }

        static void EnsureSourceTexture(string projRoot, string fileName)
        {
            string dstDir = Path.Combine(projRoot, "Assets/HollowFable/Art/Textures");
            string dst = Path.Combine(dstDir, fileName);
            string src = Path.Combine(projRoot, "ArtSource", fileName);
            // También si cambió en ArtSource (p. ej. al reexportar el Desnombrado).
            if (File.Exists(src) && (!File.Exists(dst) || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(src), File.ReadAllBytes(dst))))
            {
                Directory.CreateDirectory(dstDir);
                File.Copy(src, dst, overwrite: true);
                AssetDatabase.ImportAsset(Root + "/Art/Textures/" + fileName, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        static void BuildPrefabs()
        {
            LoadModels();
            _pKnight = SavePrefab(BuildKnight(), "Jugador_Caballero");
            _pHollow = SavePrefab(BuildHollow(false), "Enemigo_Hueco");
            _pBrute = SavePrefab(BuildHollow(true), "Enemigo_HuecoDesfigurado");
            _pCorista = SavePrefab(BuildCorista(), "Enemigo_Corista");
            _pMoth = SavePrefab(BuildFuneralMoth(), "Fauna_PolillaFuneraria");
            _pShrine = SavePrefab(BuildShrine(), "Santuario");
            _pStatue = SavePrefab(BuildStatue(), "EstatuaVigilante");
            _pRelic = SavePrefab(BuildRelic(), "Reliquia");
            _pGate = SavePrefab(BuildGate(), "VerjaAtajo");
            _pRift = SavePrefab(BuildRift(), "GrietaImposible");
            _pArch = SavePrefab(BuildArch(), "PuertaArco");
            _pRemnant = SavePrefab(BuildRemnant(), "EcosPerdidos");
            _pBrazier = SavePrefab(BuildBrazier(), "Brasero");
            _pStall = SavePrefab(BuildMerchantStall(), "CasetaMercader");
        }

        /// <summary>Espada y colisionadores de la capa se midieron con el modelo de 2,12 m: se escalan con el modelo actual.</summary>
        static float KnightProportion => _knightModel != null ? _knightModel.Height / 2.12f : 1f;

        /// <summary>Altura del Desnombrado, cuernos incluidos (era 2,12 m en el canon V3; el dueño la bajó a 1,70 m).</summary>
        const float KnightHeight = 1.70f;

        static GameObject BuildKnight()
        {
            var root = new GameObject("Jugador");
            var cc = root.AddComponent<CharacterController>();
            cc.height = KnightHeight - 0.06f; cc.radius = 0.30f; cc.center = new Vector3(0, (KnightHeight - 0.06f) * 0.5f, 0); cc.stepOffset = 0.38f; cc.slopeLimit = 50f;

            var rig = KnightVisual(root);

            var pc = root.AddComponent<PlayerController>();
            root.AddComponent<Mana>();
            pc.weapon = _sword;
            pc.rig = rig;
            var dmg = root.GetComponent<Damageable>();
            dmg.team = Team.Player; dmg.maxHealth = 100; dmg.maxPoise = 35; dmg.maxHitFraction = 0.5f; dmg.centerHeight = KnightHeight * 0.62f;
            root.GetComponent<Hitbox>().height = KnightHeight * 0.6f;
            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            return root;
        }

        /// <summary>Aspecto completo del Desnombrado (modelo, esqueleto, clips, capa, visor y contorno), sin control de juego.</summary>
        static CharacterRig KnightVisual(GameObject root, bool dynamicEquipment = true)
        {
            GameObject body, torso, head, armL, armR, legL, legR;
            _knightInst = null;
            if (_knightModel != null && _mKnight != null)
                KnightFromModel(root.transform, dynamicEquipment, out body, out torso, out head, out armL, out armR, out legL, out legR);
            else
            {
                body = Node("Body", root.transform, new Vector3(0, 0.95f, 0));
                torso = Node("Torso", body.transform, new Vector3(0, 0.05f, 0));
                Part("Pecho", torso.transform, B(0.6f, 0.58f, 0.36f), "Iron", new Vector3(0, 0.32f, 0));
                Part("Peto", torso.transform, B(0.46f, 0.3f, 0.06f), "IronDark", new Vector3(0, 0.38f, 0.2f));
                Part("Tabardo", torso.transform, B(0.4f, 0.62f, 0.05f), "ClothRed", new Vector3(0, 0.02f, 0.2f));
                Part("Cinto", torso.transform, B(0.62f, 0.08f, 0.38f), "Wood", new Vector3(0, 0.04f, 0));
                Part("Capa", torso.transform, B(0.56f, 1.0f, 0.05f), "ClothViolet", new Vector3(0, 0.1f, -0.22f), new Vector3(8, 0, 0));
                Part("HombreraL", torso.transform, B(0.3f, 0.16f, 0.4f), "Iron", new Vector3(-0.38f, 0.58f, 0), new Vector3(0, 0, 20));
                Part("HombreraR", torso.transform, B(0.3f, 0.16f, 0.4f), "Iron", new Vector3(0.38f, 0.58f, 0), new Vector3(0, 0, -20));

                head = Node("Head", torso.transform, new Vector3(0, 0.62f, 0));
                Part("Yelmo", head.transform, K.Prism(6, 0.19f, 0.16f, 0.36f, 2f), "Iron", Vector3.zero);
                Part("Cimera", head.transform, K.Prism(6, 0.16f, 0f, 0.12f, 2f), "Iron", new Vector3(0, 0.36f, 0));
                Part("Visera", head.transform, B(0.26f, 0.04f, 0.05f), "Abyss", new Vector3(0, 0.2f, 0.165f));
                Part("Cresta", head.transform, B(0.04f, 0.1f, 0.3f), "Gold", new Vector3(0, 0.44f, -0.02f));

                armL = Node("ArmL", torso.transform, new Vector3(-0.4f, 0.5f, 0));
                Part("Brazo", armL.transform, B(0.17f, 0.56f, 0.18f), "Iron", new Vector3(0, -0.26f, 0));
                Part("Guantelete", armL.transform, B(0.2f, 0.16f, 0.2f), "IronDark", new Vector3(0, -0.56f, 0));

                armR = Node("ArmR", torso.transform, new Vector3(0.4f, 0.5f, 0));
                Part("Brazo", armR.transform, B(0.17f, 0.56f, 0.18f), "Iron", new Vector3(0, -0.26f, 0));
                Part("Guantelete", armR.transform, B(0.2f, 0.16f, 0.2f), "IronDark", new Vector3(0, -0.56f, 0));
                if (!dynamicEquipment)
                {
                    var sword = Node("Espada", armR.transform, new Vector3(0, -0.58f, 0.02f));
                    Part("Empuñadura", sword.transform, B(0.05f, 0.05f, 0.22f), "Wood", Vector3.zero);
                    Part("Guarda", sword.transform, B(0.3f, 0.05f, 0.06f), "Gold", new Vector3(0, 0, 0.12f));
                    Part("Hoja", sword.transform, B(0.07f, 0.03f, 1.0f), "Iron", new Vector3(0, 0, 0.64f));
                    Part("Punta", sword.transform, K.Prism(4, 0.05f, 0f, 0.14f, 2f), "Iron", new Vector3(0, 0, 1.14f), new Vector3(90, 0, 0));
                }
                else
                {
                    AttachKnightEquipmentVisuals(root, armR.transform, armL.transform, armL.transform, null, 1f, new Vector3(0f, -0.58f, 0.02f));
                }

                legL = Node("LegL", body.transform, new Vector3(-0.15f, -0.05f, 0));
                Part("Muslo", legL.transform, B(0.21f, 0.5f, 0.23f), "IronDark", new Vector3(0, -0.25f, 0));
                Part("Greba", legL.transform, B(0.2f, 0.36f, 0.22f), "Iron", new Vector3(0, -0.66f, 0));
                Part("Bota", legL.transform, B(0.22f, 0.1f, 0.32f), "IronDark", new Vector3(0, -0.87f, 0.05f));
                legR = Node("LegR", body.transform, new Vector3(0.15f, -0.05f, 0));
                Part("Muslo", legR.transform, B(0.21f, 0.5f, 0.23f), "IronDark", new Vector3(0, -0.25f, 0));
                Part("Greba", legR.transform, B(0.2f, 0.36f, 0.22f), "Iron", new Vector3(0, -0.66f, 0));
                Part("Bota", legR.transform, B(0.22f, 0.1f, 0.32f), "IronDark", new Vector3(0, -0.87f, 0.05f));
            }

            var rig = root.AddComponent<CharacterRig>();
            rig.body = body.transform; rig.torso = torso.transform; rig.head = head.transform;
            rig.armL = armL.transform; rig.armR = armR.transform; rig.legL = legL.transform; rig.legR = legR.transform;
            if (_knightInst != null) RigKnightSkin(root, rig, _knightInst);
            // Clips de captura (Mixamo) sobre el esqueleto: sustituyen la animación procedural del jugador.
            if (_knightInst != null) HumanoidClips.Attach(root, rig, _knightModel, _knightInst, Root + "/Art/Animations/Caballero_Avatar.asset");
            if (_knightInst != null) KnightVisorAndRim(root, _knightInst);
            return rig;
        }

        /// <summary>Caballero en la pose de reposo, para el escaparate del menú (sin CharacterController ni PlayerController).</summary>
        static GameObject ShowcaseKnight(Transform parent, Vector3 pos, float yaw)
        {
            var root = Node("Desnombrado", parent, pos, new Vector3(0, yaw, 0));
            KnightVisual(root, dynamicEquipment: false);
            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            return root;
        }

        /// <summary>Caballero a partir de caballero.glb, con esqueleto y la capa separada (rig_characters.py).</summary>
        static void KnightFromModel(Transform root, bool dynamicEquipment, out GameObject body, out GameObject torso, out GameObject head,
                                    out GameObject armL, out GameObject armR, out GameObject legL, out GameObject legR)
        {
            // El Desnombrado mide 1,70 m (cuernos incluidos). La escala va en un nodo intermedio
            // para que el avatar humanoide se construya sobre el esqueleto sin escalar.
            var scale = Node("Escala", root, Vector3.zero).transform;
            scale.localScale = Vector3.one * (KnightHeight / _knightModel.Height);
            var inst = _knightModel.Spawn(scale, _mKnight);
            if (_mKnightCape != null && inst.Renderers.TryGetValue("Capa", out var capeRenderer))
                capeRenderer.sharedMaterial = _mKnightCape;
            _knightInst = inst;
            body = inst["Hips"].gameObject;
            torso = inst["Spine"].gameObject;
            head = inst["Head"].gameObject;
            armL = inst["UpperArm.L"].gameObject;
            armR = inst["UpperArm.R"].gameObject;
            legL = inst["Thigh.L"].gameObject;
            legR = inst["Thigh.R"].gameObject;

            if (!dynamicEquipment)
            {
                Sword(inst["Hand.R"], new Vector3(0f, -0.07f, 0.01f) * KnightProportion, KnightProportion);
            }
            else
            {
                Renderer bodySkin = null;
                foreach (var kv in inst.Renderers)
                    if (kv.Key != "Capa") { bodySkin = kv.Value; break; }
                Transform handR = inst["Hand.R"];
                Transform handL = inst["Hand.L"] != null ? inst["Hand.L"] : inst["Forearm.L"];
                Transform foreL = inst["Forearm.L"] != null ? inst["Forearm.L"] : handL;
                AttachKnightEquipmentVisuals(root.gameObject, handR, handL, foreL, bodySkin,
                    KnightProportion, new Vector3(0f, -0.07f, 0.01f) * KnightProportion);
            }
        }

        /// <summary>
        /// Luz de contorno fría que solo ilumina al Desnombrado (capa de render "Personaje"), para separarlo
        /// del fondo nocturno. La rendija en V del yelmo ya brilla por el mapa de emisión del atlas.
        /// </summary>
        static void KnightVisorAndRim(GameObject root, SkinnedModel.Instance inst)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                r.renderingLayerMask = 1u | RimLight.CharacterLayer;
            var rim = Node("LuzContorno", root.transform, new Vector3(0, 2f, 1f)).AddComponent<Light>();
            var rl = rim.gameObject.AddComponent<RimLight>();
            rl.target = root.transform;
            rl.height = KnightHeight * 0.95f;
        }

        /// <summary>Articulaciones extra y capa con física para el caballero con esqueleto.</summary>
        static void RigKnightSkin(GameObject root, CharacterRig rig, SkinnedModel.Instance inst)
        {
            rig.chest = inst["Chest"]; rig.neck = inst["Neck"];
            rig.forearmL = inst["Forearm.L"]; rig.forearmR = inst["Forearm.R"];
            rig.shinL = inst["Shin.L"]; rig.shinR = inst["Shin.R"];
            rig.footL = inst["Foot.L"]; rig.footR = inst["Foot.R"];
            rig.strideDegrees = 30f;
            rig.kneeDegrees = 55f;
            rig.elbowDegrees = 12f;
            rig.armBackSwing = 0.5f;   // la capa va detrás: el brazo apenas se va hacia atrás

            var cape = root.AddComponent<SpringChains>();
            var chains = new List<SpringChains.Chain>();
            for (int c = 0; inst["Cape" + c + "_1"] != null; c++)
            {
                var nodes = new List<Transform>();
                Transform last = null;
                for (int k = 1; inst["Cape" + c + "_" + k] != null; k++) nodes.Add(last = inst["Cape" + c + "_" + k]);
                nodes.Add(inst[last.name + "_fin"]);
                chains.Add(new SpringChains.Chain { nodes = nodes.ToArray() });
            }
            cape.chains = chains.ToArray();
            cape.colliders = new[]
            {
                new SpringChains.SphereCollider { bone = inst["Hips"], offset = new Vector3(0f, -0.02f, 0f) * KnightProportion, radius = 0.2f * KnightProportion },
                new SpringChains.SphereCollider { bone = inst["Spine"], offset = new Vector3(0f, 0.12f, 0f) * KnightProportion, radius = 0.17f * KnightProportion },
                new SpringChains.SphereCollider { bone = inst["Thigh.L"], offset = new Vector3(0f, -0.15f, 0f) * KnightProportion, radius = 0.13f * KnightProportion },
                new SpringChains.SphereCollider { bone = inst["Thigh.R"], offset = new Vector3(0f, -0.15f, 0f) * KnightProportion, radius = 0.13f * KnightProportion },
                new SpringChains.SphereCollider { bone = inst["Shin.L"], offset = new Vector3(0f, -0.18f, 0f) * KnightProportion, radius = 0.11f * KnightProportion },
                new SpringChains.SphereCollider { bone = inst["Shin.R"], offset = new Vector3(0f, -0.18f, 0f) * KnightProportion, radius = 0.11f * KnightProportion },
                new SpringChains.SphereCollider { bone = inst["Forearm.L"], offset = new Vector3(0f, -0.12f, 0f) * KnightProportion, radius = 0.09f * KnightProportion },
                new SpringChains.SphereCollider { bone = inst["Forearm.R"], offset = new Vector3(0f, -0.12f, 0f) * KnightProportion, radius = 0.09f * KnightProportion },
            };
            cape.stiffness = 0.05f;
            cape.rootStiffness = 0.3f;
            cape.damping = 0.08f;
            cape.gravity = 9f;
            cape.inertia = 0.85f;
            cape.flutter = 0.5f;
        }

        static void Sword(Transform hand, Vector3 pos, float scale = 1f)
        {
            var sword = Node("Espada", hand, pos);
            sword.transform.localScale = Vector3.one * scale;
            Part("Empuñadura", sword.transform, B(0.05f, 0.05f, 0.22f), "Wood", Vector3.zero);
            Part("Guarda", sword.transform, B(0.3f, 0.05f, 0.06f), "Gold", new Vector3(0, 0, 0.12f));
            Part("Hoja", sword.transform, B(0.07f, 0.03f, 1.0f), "Iron", new Vector3(0, 0, 0.64f));
            Part("Punta", sword.transform, K.Prism(4, 0.05f, 0f, 0.14f, 2f), "Iron", new Vector3(0, 0, 1.14f), new Vector3(90, 0, 0));
        }

        static GameObject BuildHollow(bool brute)
        {
            var skinModel = brute ? _cap05Model : _cap01Model;
            var skinMat = brute ? _mCap05 : _mCap01;
            bool hasSkin = skinModel != null && skinMat != null;

            float s = brute ? 1.4f : 1f;
            var root = new GameObject(brute ? "HuecoDesfigurado" : "Hueco");
            var cc = root.AddComponent<CharacterController>();
            if (hasSkin)
            {
                float h = brute ? 2.5f : 1.88f;
                cc.height = h; cc.radius = brute ? 0.52f : 0.36f; cc.center = new Vector3(0, h * 0.5f, 0); cc.stepOffset = 0.35f;
            }
            else
            {
                cc.height = 1.75f * s; cc.radius = 0.33f * s; cc.center = new Vector3(0, 0.875f * s, 0); cc.stepOffset = 0.3f;
            }

            CharacterRig rig;
            if (hasSkin)
            {
                float targetHeight = brute ? 2.6f : 1.9f;
                var scale = Node("Escala", root.transform, Vector3.zero).transform;
                scale.localScale = Vector3.one * (targetHeight / Mathf.Max(0.1f, skinModel.Height));
                var inst = skinModel.Spawn(scale, skinMat, brute ? "CAP05_TumbaErrante" : "CAP01_Peregrino");

                rig = root.AddComponent<CharacterRig>();
                rig.body = inst["Hips"];
                rig.torso = inst["Spine"];
                rig.chest = inst["Chest"];
                rig.neck = inst["Neck"];
                rig.head = inst["Head"];
                rig.armL = inst["UpperArm.L"];
                rig.armR = inst["UpperArm.R"];
                rig.forearmL = inst["Forearm.L"];
                rig.forearmR = inst["Forearm.R"];
                rig.legL = inst["Thigh.L"];
                rig.legR = inst["Thigh.R"];
                rig.shinL = inst["Shin.L"];
                rig.shinR = inst["Shin.R"];
                rig.footL = inst["Foot.L"];
                rig.footR = inst["Foot.R"];
                // Los modelos ya vienen encorvados en pose de reposo: solo se añade un gesto leve.
                rig.hunch = brute ? 4f : 6f;
                rig.strideDegrees = brute ? 22f : 26f;
                rig.kneeDegrees = brute ? 38f : 48f;
                rig.elbowDegrees = 10f;
            }
            else
            {
                var body = Node("Body", root.transform, new Vector3(0, 0.92f * s, 0));
                body.transform.localScale = Vector3.one * s;
                var torso = Node("Torso", body.transform, new Vector3(0, 0.02f, 0));
                Part("Costillar", torso.transform, K.Prism(5, 0.22f, 0.3f, 0.6f, 2f), "Hollow", Vector3.zero);
                Part("Harapos", torso.transform, B(0.5f, 0.46f, 0.4f), "ClothRag", new Vector3(0, 0.1f, 0));
                for (int i = 0; i < (brute ? 5 : 3); i++)
                    Part("Pua" + i, torso.transform, K.Prism(4, 0.05f, 0f, brute ? 0.35f : 0.2f, 2f), "Bone",
                         new Vector3(0, 0.2f + i * 0.12f, -0.2f), new Vector3(-60, 0, 0));

                var head = Node("Head", torso.transform, new Vector3(0, 0.62f, 0.06f));
                Part("Craneo", head.transform, B(0.28f, 0.3f, 0.3f), "Bone", new Vector3(0, 0.15f, 0.02f));
                Part("Mandibula", head.transform, B(0.22f, 0.08f, 0.22f), "Bone", new Vector3(0, 0.0f, 0.06f), new Vector3(12, 0, 0));
                Part("OjoL", head.transform, B(0.05f, 0.04f, 0.03f), "Eyes", new Vector3(-0.07f, 0.18f, 0.175f));
                Part("OjoR", head.transform, B(0.05f, 0.04f, 0.03f), "Eyes", new Vector3(0.07f, 0.18f, 0.175f));
                if (brute)
                {
                    Part("CuernoL", head.transform, K.Prism(4, 0.06f, 0f, 0.4f, 2f), "Bone", new Vector3(-0.12f, 0.28f, 0), new Vector3(0, 0, 30));
                    Part("CuernoR", head.transform, K.Prism(4, 0.06f, 0f, 0.4f, 2f), "Bone", new Vector3(0.12f, 0.28f, 0), new Vector3(0, 0, -30));
                }

                Transform Arm(string n, float x)
                {
                    var arm = Node(n, torso.transform, new Vector3(x, 0.5f, 0));
                    Part("Brazo", arm.transform, B(0.12f, 0.75f, 0.12f), "Hollow", new Vector3(0, -0.37f, 0));
                    Part("Garra", arm.transform, K.Prism(4, 0.07f, 0f, 0.32f, 2f), "Bone", new Vector3(0, -0.74f, 0.02f), new Vector3(160, 0, 0));
                    return arm.transform;
                }
                var armL = Arm("ArmL", -0.33f);
                var armR = Arm("ArmR", 0.33f);

                Transform Leg(string n, float x)
                {
                    var leg = Node(n, body.transform, new Vector3(x, -0.05f, 0));
                    Part("Pierna", leg.transform, B(0.14f, 0.86f, 0.15f), "Hollow", new Vector3(0, -0.43f, 0));
                    return leg.transform;
                }
                var legL = Leg("LegL", -0.13f);
                var legR = Leg("LegR", 0.13f);

                rig = root.AddComponent<CharacterRig>();
                rig.body = body.transform; rig.torso = torso.transform; rig.head = head.transform;
                rig.armL = armL; rig.armR = armR; rig.legL = legL; rig.legR = legR;
                rig.hunch = brute ? 24f : 18f;
                rig.strideDegrees = 26f;
            }

            var brain = root.AddComponent<EnemyBrain>();
            brain.weapon = brute ? _bruteClaw : _claw;
            brain.rig = rig;
            brain.echoReward = brute ? 240 : 60;
            brain.chaseSpeed = brute ? 2.6f : 3.3f;
            brain.attackRange = brute ? 2.6f : 1.9f;
            brain.heavyChance = brute ? 0.45f : 0.3f;
            if (brute)
            {
                // El bruto pisa el suelo de vez en cuando (onda corta) y encadena más.
                brain.sizeScale = 1.2f;
                brain.healthScale = 1.6f;
                brain.comboChance = 0.45f;
                brain.slamChance = 0.3f;
                brain.slamRadius = 3.2f;
                brain.slamDamage = 30f;
                brain.specialCooldown = 9f;
            }

            var dmg = root.GetComponent<Damageable>();
            dmg.team = Team.Enemy;
            dmg.maxHealth = brute ? 170 : 70;
            dmg.maxPoise = brute ? 70 : 25;
            dmg.centerHeight = hasSkin ? (brute ? 1.45f : 1.1f) : 1.1f * s;
            root.GetComponent<Hitbox>().height = hasSkin ? (brute ? 1.45f : 1.1f) : 1.1f * s;
            var per = root.GetComponent<Perception>();
            per.eyeHeight = hasSkin ? (brute ? 2.1f : 1.55f) : 1.5f * s;
            per.sightRange = brute ? 13f : 11f;
            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            root.GetComponent<BlobShadow>().radius = hasSkin ? (brute ? 0.85f : 0.52f) : 0.5f * s;
            return root;
        }

        /// <summary>CAP02 — Polilla Funeraria (fauna ambiental neutral, envergadura 1,4 m).</summary>
        static GameObject BuildFuneralMoth()
        {
            var root = new GameObject("PolillaFuneraria");
            var moth = root.AddComponent<FuneralMoth>();
            if (_cap02Model != null && _mCap02 != null)
            {
                var inst = _cap02Model.Spawn(root.transform, _mCap02, "CAP02_Polilla");
                moth.thorax = inst["Thorax"];
                moth.wingL = inst["Wing.L"];
                moth.wingtipL = inst["Wingtip.L"];
                moth.wingR = inst["Wing.R"];
                moth.wingtipR = inst["Wingtip.R"];
                moth.abdomen = inst["Abdomen"];
                moth.tail = inst["Tail"];
                moth.antennaL = inst["Antenna.L"];
                moth.antennaR = inst["Antenna.R"];
            }
            else
            {
                Part("Cuerpo", root.transform, B(0.16f, 0.14f, 0.5f), "ClothViolet", Vector3.zero);
                moth.wingL = Part("AlaL", root.transform, B(0.65f, 0.02f, 0.45f), "Bone", new Vector3(-0.35f, 0.02f, 0f)).transform;
                moth.wingR = Part("AlaR", root.transform, B(0.65f, 0.02f, 0.45f), "Bone", new Vector3(0.35f, 0.02f, 0f)).transform;
            }
            // Halo espectral muy sutil (polvo azul de las alas).
            var glow = Node("Polvo", root.transform, new Vector3(0f, -0.05f, 0f));
            glow.transform.localScale = Vector3.one * 0.75f;
            glow.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
            var mr = glow.AddComponent<MeshRenderer>();
            mr.sharedMaterial = K.M("GlowSpectral");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return root;
        }

        /// <summary>
        /// Caseta del boticario: mostrador, estantes con pociones, toldo y el duende (duende.glb) detrás.
        /// Mira a +Z (el cliente se pone delante del mostrador).
        /// </summary>
        static GameObject BuildMerchantStall()
        {
            var root = new GameObject("CasetaMercader");
            var t = root.transform;
            Solid("Tarima", t, B(3.4f, 0.2f, 2.6f, 1f), "WoodDark", new Vector3(0, 0.1f, -0.4f));
            Solid("Mostrador", t, B(2.8f, 0.85f, 0.5f, 1f), "Wood", new Vector3(0, 0.625f, 0.6f));
            Part("Tapete", t, B(2.9f, 0.05f, 0.62f, 1f), "ClothViolet", new Vector3(0, 1.07f, 0.6f));
            Part("Faldon", t, B(1.3f, 0.55f, 0.04f, 1f), "ClothRed", new Vector3(0, 0.72f, 0.87f));
            Solid("Pared", t, B(3.4f, 2.8f, 0.15f, 0.5f), "Wood", new Vector3(0, 1.4f, -1.62f));
            Solid("LateralL", t, B(0.12f, 1.05f, 2.3f, 1f), "Wood", new Vector3(-1.62f, 0.525f, -0.45f));
            Solid("LateralR", t, B(0.12f, 1.05f, 2.3f, 1f), "Wood", new Vector3(1.62f, 0.525f, -0.45f));
            foreach (var px in new[] { -1.62f, 1.62f })
            foreach (var pz in new[] { 0.85f, -1.62f })
                Solid("Poste", t, B(0.16f, 3.0f, 0.16f, 1f), "WoodDark", new Vector3(px, 1.5f, pz));

            // Toldo inclinado hacia delante con banderines.
            Part("Toldo", t, B(3.8f, 0.08f, 3.0f, 0.5f), "ClothRed", new Vector3(0, 3.0f, -0.35f), new Vector3(10, 0, 0));
            for (int i = 0; i < 10; i++)
            {
                float x = -1.71f + i * 0.38f;
                Part("Banderin" + i, t, K.Prism(3, 0.17f, 0f, 0.26f, 2f), i % 2 == 0 ? "ClothViolet" : "Bone",
                     new Vector3(x, 2.72f, 1.16f), new Vector3(180, 0, 0));
            }

            // Estantes con pociones.
            string[] potionMats = { "PotionAmber", "PotionGreen", "PotionCrimson" };
            for (int shelf = 0; shelf < 2; shelf++)
            {
                float y = 1.5f + shelf * 0.55f;
                Part("Estante" + shelf, t, B(2.7f, 0.06f, 0.32f, 1f), "WoodDark", new Vector3(0, y, -1.38f));
                for (int i = 0; i < 7; i++)
                    Potion(t, new Vector3(-1.1f + i * 0.37f, y + 0.03f, -1.38f), potionMats[(i + shelf) % 3], 1f + ((i * 7 + shelf) % 3) * 0.2f);
            }
            Potion(t, new Vector3(-0.95f, 1.095f, 0.62f), "PotionAmber", 1.6f);
            Potion(t, new Vector3(-0.62f, 1.095f, 0.55f), "PotionCrimson", 1.3f);
            Potion(t, new Vector3(0.9f, 1.095f, 0.6f), "PotionGreen", 1.5f);
            Potion(t, new Vector3(0f, 3.02f, -0.7f), "PotionAmber", 3.2f); // botella-rótulo en el tejado

            // Caldero burbujeante y farol.
            Part("Caldero", t, K.Prism(8, 0.24f, 0.3f, 0.34f, 1f), "IronDark", new Vector3(1.05f, 0.2f, -0.95f));
            Part("Brebaje", t, K.Prism(8, 0.27f, 0.27f, 0.02f, 1f), "PotionGreen", new Vector3(1.05f, 0.52f, -0.95f));
            Part("Cadena", t, B(0.03f, 0.3f, 0.03f), "IronDark", new Vector3(-1.25f, 2.6f, 0.95f));
            Part("Farol", t, B(0.16f, 0.2f, 0.16f), "Flame", new Vector3(-1.25f, 2.36f, 0.95f));
            Part("FarolTapa", t, K.Prism(4, 0.13f, 0f, 0.1f, 2f), "IronDark", new Vector3(-1.25f, 2.46f, 0.95f));
            PointGlow(t, new Vector3(-1.25f, 2.3f, 0.95f), new Color(1f, 0.6f, 0.28f), 6f, 2f, "GlowFire", 0.9f, 0.15f);
            PointGlow(t, new Vector3(1.05f, 0.7f, -0.95f), new Color(0.45f, 0.95f, 0.35f), 3f, 1.2f, "GlowGreen", 0.9f, 0.1f);

            // Cajas y barril fuera.
            Solid("Caja", t, B(0.6f, 0.6f, 0.6f, 1.5f), "Wood", new Vector3(2.25f, 0.3f, 0.35f), new Vector3(0, 15, 0));
            Solid("Caja2", t, B(0.45f, 0.45f, 0.45f, 1.5f), "Wood", new Vector3(2.2f, 0.825f, 0.3f), new Vector3(0, -10, 0));
            Solid("Barril", t, K.Prism(8, 0.3f, 0.3f, 0.85f, 1f), "WoodDark", new Vector3(-2.2f, 0f, 0.45f), default, false);

            var merchant = root.AddComponent<Merchant>();
            merchant.radius = 1.8f;
            merchant.counterDistance = 1.15f;

            if (_goblinModel != null && _mGoblin != null)
            {
                // Duende grande (≈2,2 m): de pie tras el mostrador, le saca una cabeza al caballero.
                var goblin = Node("Duende", t, new Vector3(0, 0f, -0.6f));
                goblin.transform.localScale = Vector3.one * 1.85f;
                var g = _goblinModel.Spawn(goblin.transform, _mGoblin);
                // Pose de reposo: brazos más pegados y codos doblados hacia el mostrador.
                g["UpperArm.L"].localRotation = Quaternion.Euler(-20f, 0f, 28f);
                g["UpperArm.R"].localRotation = Quaternion.Euler(-20f, 0f, -28f);
                g["Forearm.L"].localRotation = Quaternion.Euler(-35f, 0f, 0f);
                g["Forearm.R"].localRotation = Quaternion.Euler(-35f, 0f, 0f);
                merchant.body = g["Hips"];
                merchant.chest = g["Chest"];
                merchant.neck = g["Neck"];
                merchant.head = g["Head"];
                merchant.armL = g["UpperArm.L"];
                merchant.armR = g["UpperArm.R"];
                merchant.forearmL = g["Forearm.L"];
                merchant.forearmR = g["Forearm.R"];
                // Orejas blandas: se mecen al mover la cabeza.
                var ears = goblin.AddComponent<SpringChains>();
                ears.chains = new[]
                {
                    new SpringChains.Chain { nodes = new[] { g["Ear.L"], g["EarTip.L"], g["EarTip.L_fin"] } },
                    new SpringChains.Chain { nodes = new[] { g["Ear.R"], g["EarTip.R"], g["EarTip.R_fin"] } },
                };
                ears.stiffness = 0.16f;
                ears.rootStiffness = 0.3f;
                ears.damping = 0.12f;
                ears.gravity = 1.5f;
                ears.inertia = 0.9f;
                ears.flutter = 0f;
            }
            return root;
        }

        static void Potion(Transform parent, Vector3 pos, string mat, float s)
        {
            var p = Node("Pocion", parent, pos);
            Part("Cuerpo", p.transform, K.Prism(6, 0.07f * s, 0.06f * s, 0.16f * s, 2f), mat, Vector3.zero);
            Part("Cuello", p.transform, K.Prism(6, 0.028f * s, 0.028f * s, 0.07f * s, 2f), mat, new Vector3(0, 0.16f * s, 0));
            Part("Corcho", p.transform, B(0.04f * s, 0.035f * s, 0.04f * s), "Wood", new Vector3(0, 0.245f * s, 0));
        }

        static GameObject BuildShrine()
        {
            var root = new GameObject("Santuario");
            Solid("Escalon1", root.transform, B(2.6f, 0.25f, 2.6f, 0.5f), "Stone", new Vector3(0, 0.125f, 0));
            Solid("Escalon2", root.transform, B(1.8f, 0.25f, 1.8f, 0.5f), "Stone", new Vector3(0, 0.375f, 0));
            Solid("Pilar", root.transform, K.Prism(8, 0.32f, 0.26f, 1.1f, 1f), "StoneDark", new Vector3(0, 0.5f, 0), default, false);
            Part("Cuenco", root.transform, K.Prism(8, 0.3f, 0.55f, 0.25f, 1f), "Gold", new Vector3(0, 1.6f, 0));
            var flame = Node("Llama", root.transform, new Vector3(0, 1.85f, 0));
            Part("Arriba", flame.transform, K.Prism(4, 0.18f, 0f, 0.6f, 1f), "Flame", Vector3.zero);
            Part("Abajo", flame.transform, K.Prism(4, 0.18f, 0f, 0.2f, 1f), "Flame", Vector3.zero, new Vector3(180, 0, 0));
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + 0.3f;
                var p = new Vector3(Mathf.Sin(a) * 1.05f, 0.25f, Mathf.Cos(a) * 1.05f);
                float h = 0.15f + (i % 3) * 0.08f;
                Part("Vela" + i, root.transform, B(0.07f, h, 0.07f), "Bone", p + Vector3.up * h * 0.5f);
                Part("Pabilo" + i, root.transform, B(0.04f, 0.06f, 0.04f), "Flame", p + Vector3.up * (h + 0.03f));
            }
            var shrine = root.AddComponent<Shrine>();
            shrine.flame = flame.transform;
            PointGlow(root.transform, new Vector3(0, 2.1f, 0), new Color(1f, 0.6f, 0.3f), 9f, 2.6f, "GlowFire", 2.2f, 0.12f);
            shrine.radius = 2.4f;
            return root;
        }

        static GameObject BuildStatue()
        {
            var root = new GameObject("EstatuaVigilante");
            Solid("Pedestal", root.transform, B(1.2f, 0.6f, 1.2f, 1f), "StoneDark", new Vector3(0, 0.3f, 0));
            Solid("Tunica", root.transform, K.Prism(6, 0.55f, 0.3f, 2.0f, 1f), "Stone", new Vector3(0, 0.6f, 0), default, false);
            Part("Manos", root.transform, B(0.5f, 0.2f, 0.3f, 1f), "Stone", new Vector3(0, 1.9f, 0.25f));
            var head = Node("Head", root.transform, new Vector3(0, 2.6f, 0));
            Part("Capucha", head.transform, K.Prism(5, 0.3f, 0.12f, 0.6f, 1f), "Stone", Vector3.zero);
            Part("Rostro", head.transform, B(0.26f, 0.32f, 0.1f, 1f), "StoneDark", new Vector3(0, 0.2f, 0.2f));
            var eyes = Node("Ojos", head.transform, Vector3.zero);
            Part("OjoL", eyes.transform, B(0.06f, 0.03f, 0.04f), "Eyes", new Vector3(-0.06f, 0.26f, 0.26f));
            Part("OjoR", eyes.transform, B(0.06f, 0.03f, 0.04f), "Eyes", new Vector3(0.06f, 0.26f, 0.26f));
            var w = root.AddComponent<WatchingStatue>();
            w.head = head.transform;
            w.eyes = eyes;
            return root;
        }

        static GameObject BuildRelic()
        {
            var root = new GameObject("Reliquia");
            Part("Arriba", root.transform, K.Prism(4, 0.16f, 0f, 0.24f, 2f), "Spectral", Vector3.zero);
            Part("Abajo", root.transform, K.Prism(4, 0.16f, 0f, 0.24f, 2f), "Spectral", Vector3.zero, new Vector3(180, 0, 0));
            PointGlow(root.transform, Vector3.zero, new Color(0.55f, 0.8f, 1f), 3.5f, 1.2f, "GlowSpectral", 1.1f, 0.08f);
            var r = root.AddComponent<Relic>();
            r.radius = 1.8f;
            return root;
        }

        static GameObject BuildGate()
        {
            var root = new GameObject("VerjaAtajo");
            Solid("PosteL", root.transform, B(0.6f, 4f, 0.8f, 1f), "StoneDark", new Vector3(-2.3f, 2f, 0));
            Solid("PosteR", root.transform, B(0.6f, 4f, 0.8f, 1f), "StoneDark", new Vector3(2.3f, 2f, 0));
            Solid("Dintel", root.transform, B(5.2f, 0.6f, 0.8f, 1f), "StoneDark", new Vector3(0, 4.3f, 0));
            var bars = Node("Barrotes", root.transform, Vector3.zero);
            var col = bars.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.9f, 0);
            col.size = new Vector3(4f, 3.8f, 0.25f);
            for (int i = -6; i <= 6; i++)
                Part("Barrote" + (i + 6), bars.transform, B(0.08f, 3.8f, 0.08f), "Iron", new Vector3(i * 0.31f, 1.9f, 0));
            Part("Travesano1", bars.transform, B(4f, 0.1f, 0.1f), "IronDark", new Vector3(0, 1f, 0));
            Part("Travesano2", bars.transform, B(4f, 0.1f, 0.1f), "IronDark", new Vector3(0, 2.8f, 0));
            var g = root.AddComponent<ShortcutGate>();
            g.bars = bars.transform;
            g.radius = 2.8f;
            return root;
        }

        static GameObject BuildRift()
        {
            var root = new GameObject("GrietaImposible");
            Part("Superior", root.transform, K.Prism(3, 0.55f, 0f, 2.2f, 1f), "Rift", new Vector3(0, 1.8f, 0));
            Part("Inferior", root.transform, K.Prism(3, 0.55f, 0f, 1.7f, 1f), "Rift", new Vector3(0, 1.8f, 0), new Vector3(180, 0, 0));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.1f;
                Part("Esquirla" + i, root.transform, B(0.14f, 0.3f, 0.06f), "Rift",
                     new Vector3(Mathf.Sin(a) * 1.0f, 0.8f + i * 0.45f, Mathf.Cos(a) * 0.4f), new Vector3(i * 37, i * 61, i * 23));
            }
            PointGlow(root.transform, new Vector3(0, 1.8f, 0.3f), new Color(0.6f, 0.3f, 1f), 7f, 2.2f, "GlowRift", 3.2f, 0.15f);
            var door = root.AddComponent<SceneDoor>();
            door.verb = "Entrar en la grieta";
            door.radius = 2.2f;
            return root;
        }

        static GameObject BuildArch()
        {
            var root = new GameObject("PuertaArco");
            Solid("ColumnaL", root.transform, B(0.8f, 4.6f, 1.2f, 1f), "StoneDark", new Vector3(-2.4f, 2.3f, 0));
            Solid("ColumnaR", root.transform, B(0.8f, 4.6f, 1.2f, 1f), "StoneDark", new Vector3(2.4f, 2.3f, 0));
            Solid("Dintel", root.transform, B(5.6f, 0.8f, 1.2f, 1f), "StoneDark", new Vector3(0, 5f, 0));
            Part("Clave", root.transform, K.Prism(4, 0.4f, 0f, 0.6f, 1f), "Gold", new Vector3(0, 5.4f, 0.4f), new Vector3(90, 0, 0));
            Solid("Vacio", root.transform, B(4f, 4.6f, 0.2f, 1f), "Abyss", new Vector3(0, 2.3f, 0.5f));
            var door = root.AddComponent<SceneDoor>();
            door.radius = 2.6f;
            return root;
        }

        static GameObject BuildRemnant()
        {
            var root = new GameObject("EcosPerdidos");
            var visual = Node("Visual", root.transform, Vector3.zero);
            Part("Brillo", visual.transform, K.Prism(5, 0.15f, 0f, 0.45f, 2f), "Flame", new Vector3(0, 0.1f, 0));
            Part("Base", visual.transform, K.Prism(5, 0.3f, 0.3f, 0.03f, 2f), "Gold", Vector3.zero);
            visual.SetActive(false);
            var r = root.AddComponent<EchoRemnant>();
            r.visual = visual;
            r.radius = 1.6f;
            return root;
        }

        static GameObject BuildBrazier()
        {
            var root = new GameObject("Brasero");
            Solid("Poste", root.transform, K.Prism(6, 0.18f, 0.12f, 1.2f, 1f), "IronDark", Vector3.zero, default, false);
            Part("Cuenco", root.transform, K.Prism(6, 0.22f, 0.38f, 0.25f, 1f), "Iron", new Vector3(0, 1.2f, 0));
            Part("Fuego", root.transform, K.Prism(4, 0.22f, 0f, 0.3f, 1f), "Flame", new Vector3(0, 1.42f, 0), new Vector3(0, 45, 0));
            PointGlow(root.transform, new Vector3(0, 1.7f, 0), new Color(1f, 0.55f, 0.22f), 8f, 2.4f, "GlowFire", 1.6f, 0.2f);
            return root;
        }

        // ================================================================= escenas

        static Scene NewScene(string name, out Transform world)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            world = new GameObject(name).transform;
            return scene;
        }

        static string Save(Scene scene, string name)
        {
            string path = SceneDir + "/" + name + ".unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        const string AtmoDir = Root + "/ScriptableObjects/Atmosfera";
        static AtmosphereProfile _atmo;

        /// <summary>Perfil de atmósfera guardado como asset: parte de los valores por defecto (la Biblia) y aplica los cambios.</summary>
        static AtmosphereProfile Profile(string name, System.Action<AtmosphereProfile> set)
        {
            RetroAssetKit.EnsureFolder(AtmoDir);
            string path = AtmoDir + "/" + name + ".asset";
            var p = AssetDatabase.LoadAssetAtPath<AtmosphereProfile>(path);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<AtmosphereProfile>();
                AssetDatabase.CreateAsset(p, path);
            }
            var fresh = ScriptableObject.CreateInstance<AtmosphereProfile>();
            EditorUtility.CopySerialized(fresh, p);
            Object.DestroyImmediate(fresh);
            p.name = name;
            set?.Invoke(p);
            EditorUtility.SetDirty(p);
            return p;
        }

        static Color H(int rgb) => AtmosphereProfile.Hex(rgb);

        /// <summary>
        /// Noche N64 a partir del perfil: niebla coloreada, ambiente en tres tonos, cielo pintado y luna real.
        /// Se aplica también a RenderSettings de la escena en el editor (así el build conserva las variantes de niebla).
        /// </summary>
        static SceneAtmosphere Atmosphere(AtmosphereProfile p)
        {
            _atmo = p;
            var a = new GameObject("Atmosfera").AddComponent<SceneAtmosphere>();
            a.profile = p;
            a.Apply();
            RenderSettings.skybox = K.Sky;

            var moon = new GameObject("Luna").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = p.moonLight;
            moon.intensity = p.moonLightIntensity;
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.LookRotation(-p.moonDirection.normalized);
            RenderSettings.sun = moon;
            return a;
        }

        static Camera MakeCamera(Transform parent, Vector3 pos, Vector3 euler)
        {
            var go = Node("Camara", parent, pos, euler);
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 260f; // la niebla corta el mundo; el cielo (y sus ojos) quedan lejos
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = RetroPalette.RitualViolet;
            cam.allowMSAA = true;
            cam.allowHDR = false;
            go.AddComponent<AudioListener>();
            return cam;
        }

        static void Spawn(Transform parent, string id, Vector3 pos, float yaw)
        {
            var go = Node("Spawn_" + id, parent, pos, new Vector3(0, yaw, 0));
            go.AddComponent<SpawnPoint>().id = id;
        }

        static void WallBox(Transform parent, string name, Vector3 center, Vector3 size, string mat = "Stone")
        {
            Solid(name, parent, K.Box(size, 0.5f), mat, center);
        }

        static void Crenellations(Transform parent, Vector3 from, Vector3 to, float y, float step = 2.4f)
        {
            float len = Vector3.Distance(from, to);
            int n = Mathf.FloorToInt(len / step);
            Vector3 dir = (to - from).normalized;
            for (int i = 0; i <= n; i++)
            {
                var p = from + dir * (i * step) + Vector3.up * (y + 0.35f);
                Part("Almena", parent, K.Box(new Vector3(0.9f, 0.7f, 0.9f), 0.5f), "Stone", p);
            }
        }

        static GameObject Pillar(Transform parent, Vector3 pos, float height, bool broken, int seed)
        {
            var go = Solid("Pilar", parent, K.Prism(8, 0.6f, 0.5f, height, 0.5f), "StoneDark", pos, default, false);
            if (broken)
            {
                go.transform.localEulerAngles = new Vector3(seed % 2 == 0 ? 6f : -5f, seed * 37f, seed % 3 == 0 ? 7f : -4f);
                Solid("Escombro", parent, K.Box(new Vector3(0.8f, 0.5f, 1.1f), 0.5f), "StoneDark",
                      pos + new Vector3(1.2f, 0.25f, 0.6f), new Vector3(0, seed * 53f, 8f));
            }
            else
            {
                Part("Capitel", go.transform, K.Box(new Vector3(1.5f, 0.35f, 1.5f), 0.5f), "Stone", new Vector3(0, height + 0.17f, 0));
            }
            return go;
        }

        // ------------------------------------------------ arquitectura de las referencias (Pase 2)

        /// <summary>Torre cilíndrica facetada con tejado cónico de teja y ventanas cálidas (8989cf49, image4).</summary>
        static void Tower(Transform parent, Vector3 pos, float radius, float height, string roof, int seed)
        {
            var t = Node("Torre", parent, pos).transform;
            Solid("Fuste", t, K.Prism(10, radius, radius * 0.92f, height, 0.5f), "Stone", Vector3.zero, default, false);
            Part("Cornisa", t, K.Prism(10, radius * 1.12f, radius * 1.12f, 0.45f, 0.5f), "StoneDark", new Vector3(0, height, 0));
            Part("Tejado", t, K.Prism(10, radius * 1.22f, 0f, radius * 2.4f, 0.6f), roof, new Vector3(0, height + 0.45f, 0));
            Part("Remate", t, K.Prism(4, 0.08f, 0f, 0.9f, 1f), "Gold", new Vector3(0, height + 0.45f + radius * 2.4f, 0));
            // Ventanas encendidas a distintas alturas (rendijas altas, como en las referencias).
            for (int i = 0; i < 3; i++)
            {
                float a = (seed * 73 + i * 131) % 360 * Mathf.Deg2Rad;
                float y = height * (0.4f + 0.18f * i);
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                Part("Ventana", t, K.Box(new Vector3(0.35f, 0.8f, 0.12f), 1f), "WindowWarm",
                     dir * (radius * 0.95f) + Vector3.up * y, new Vector3(0, a * Mathf.Rad2Deg, 0));
            }
        }

        /// <summary>Rosetón de vidriera emisivo con marco de piedra, mirando hacia -Z local.</summary>
        static void RoseWindowAt(Transform parent, Vector3 pos, float yaw, float diameter, Color lightColor)
        {
            var r = Node("Roseton", parent, pos, new Vector3(0, yaw, 0)).transform;
            Part("Vidriera", r, K.Box(new Vector3(diameter, diameter, 0.06f), 1f / diameter), "RoseWindow", Vector3.zero);
            Part("Marco", r, K.Prism(16, diameter * 0.56f, diameter * 0.56f, 0.3f, 1f), "StoneDark", new Vector3(0, 0, 0.12f), new Vector3(90, 0, 0));
            // Luz de color que tiñe el suelo delante del rosetón.
            var l = Node("LuzVidriera", r, new Vector3(0, -diameter * 0.3f, -2.2f)).AddComponent<Light>();
            l.type = LightType.Point; l.color = lightColor; l.range = 9f; l.intensity = 1.6f; l.shadows = LightShadows.None;
        }

        /// <summary>Antorcha de pared: soporte de hierro, llama, luz cálida con parpadeo y su crepitar 3D.</summary>
        static void WallTorch(Transform parent, Vector3 pos, float yaw)
        {
            var t = Node("AntorchaPared", parent, pos, new Vector3(0, yaw, 0)).transform;
            Part("Placa", t, B(0.3f, 0.45f, 0.06f), "IronDark", new Vector3(0, 0, 0));
            Part("Soporte", t, B(0.1f, 0.5f, 0.1f), "IronDark", new Vector3(0, 0.12f, 0.18f), new Vector3(30, 0, 0));
            Part("Fuego", t, K.Prism(4, 0.12f, 0f, 0.35f, 1f), "Flame", new Vector3(0, 0.38f, 0.32f), new Vector3(0, 45, 0));
            PointGlow(t, new Vector3(0, 0.5f, 1.1f), new Color(1f, 0.5f, 0.2f), 6f, 0.85f, "GlowFire", 0.9f, 0.2f);
        }

        /// <summary>Polvo de estrellas que flota y titila (VfxService) en una caja.</summary>
        static void Stardust(Transform parent, Vector3 pos, Vector3 box, float rate, Color a, Color b)
        {
            var fx = Node("PolvoEstrellas", parent, pos).AddComponent<AmbientVfx>();
            fx.kind = AmbientVfx.Kind.Stardust;
            fx.amount = rate; fx.box = box; fx.colorA = a; fx.colorB = b;
        }

        /// <summary>Mancha de musgo plana sobre el suelo.</summary>
        static void MossPatch(Transform parent, Vector3 pos, Vector2 size, float yaw)
        {
            Part("Musgo", parent, K.Box(new Vector3(size.x, 0.02f, size.y), 0.5f), "Moss", pos + Vector3.up * 0.012f, new Vector3(0, yaw, 0));
        }

        /// <summary>Árbol seco retorcido (8989cf49): tronco cónico y ramas desnudas.</summary>
        static void DeadTree(Transform parent, Vector3 pos, int seed)
        {
            var t = Node("ArbolSeco", parent, pos, new Vector3(0, seed * 47f, 0)).transform;
            Solid("Tronco", t, K.Prism(6, 0.35f, 0.16f, 4.2f, 1f), "WoodDark", Vector3.zero, new Vector3(4, 0, -3), false);
            for (int i = 0; i < 5; i++)
            {
                float y = 2.2f + i * 0.45f;
                float yaw = i * 137f + seed * 29f;
                float len = 1.8f - i * 0.2f;
                Part("Rama", t, K.Prism(5, 0.1f, 0.03f, len, 1f), "WoodDark", new Vector3(0, y, 0), new Vector3(55 - i * 4, yaw, 0));
            }
        }

        /// <summary>Cadena colgante de eslabones alternos.</summary>
        static void HangingChain(Transform parent, Vector3 top, float length)
        {
            var c = Node("Cadena", parent, top).transform;
            int links = Mathf.Max(2, Mathf.RoundToInt(length / 0.16f));
            for (int i = 0; i < links; i++)
                Part("Eslabon", c, B(0.07f, 0.18f, 0.02f), "Iron", new Vector3(0, -i * 0.16f, 0), new Vector3(0, i % 2 == 0 ? 0 : 90, 0));
        }

        static void Pew(Transform parent, Vector3 pos, float length)
        {
            var root = Node("Banco", parent, pos);
            Solid("Asiento", root.transform, K.Box(new Vector3(length, 0.12f, 0.55f), 1f), "Wood", new Vector3(0, 0.45f, 0));
            Solid("Respaldo", root.transform, K.Box(new Vector3(length, 0.7f, 0.08f), 1f), "Wood", new Vector3(0, 0.75f, -0.26f));
            Part("PataL", root.transform, K.Box(new Vector3(0.1f, 0.45f, 0.5f), 1f), "Wood", new Vector3(-length * 0.5f + 0.1f, 0.22f, 0));
            Part("PataR", root.transform, K.Box(new Vector3(0.1f, 0.45f, 0.5f), 1f), "Wood", new Vector3(length * 0.5f - 0.1f, 0.22f, 0));
        }

        static void PlayerAndCamera(Transform world, Vector3 spawn, float yaw)
        {
            var player = Place(_pKnight, world, spawn, yaw);
            player.name = "Jugador";
            var cam = MakeCamera(null, spawn + new Vector3(0, 2.4f, -4.5f), new Vector3(14, yaw, 0));
            cam.gameObject.AddComponent<PlayerCamera>().target = player.transform;
        }

        // ---------------------------------------------------------------- Bootstrap

        /// <summary>
        /// Menú principal (Pase 5): umbral de una catedral sin techo que se abre al cielo cobalto. Damero en la
        /// nave, rosetones con haces de luz, antorchas, la campana inmóvil en el arco y el Desnombrado de
        /// espaldas recortado contra la luna. Espacio negativo arriba para el título y a la izquierda para el menú.
        /// </summary>
        static string BuildMainMenu()
        {
            var scene = NewScene("MenuPrincipal", out var world);
            Atmosphere(Profile("Titulo", p =>
            {
                p.fogColor = H(0x1A1458); p.fogStart = 16f; p.fogEnd = 70f;
                p.ambientSky = H(0x5E4EC6); p.ambientEquator = H(0x3A2C80); p.ambientGround = H(0x161226);
                p.moonDirection = new Vector3(0.1f, 0.3f, 0.95f); p.moonSize = 0.0058f;
                p.moonLightIntensity = 0.8f;
                p.stars = 0.9f;
                p.droneVolume = 0.03f; // la música del menú ocupa ese hueco
            }));

            // Nave y terraza.
            Solid("Suelo", world, K.Box(new Vector3(16, 1, 26), 0.25f), "Floor", new Vector3(0, -0.5f, -3f));
            Solid("Terraza", world, K.Box(new Vector3(16, 1, 14), 0.5f), "Flagstone", new Vector3(0, -0.5f, 16f));
            WallBox(world, "MuroIzq", new Vector3(-8.6f, 6f, -3f), new Vector3(1.2f, 12f, 26f));
            WallBox(world, "MuroDer", new Vector3(8.6f, 6f, -3f), new Vector3(1.2f, 12f, 26f));
            WallBox(world, "MuroFondo", new Vector3(0f, 6f, -16.5f), new Vector3(18f, 12f, 1.2f));
            Crenellations(world, new Vector3(-8.6f, 0, -15f), new Vector3(-8.6f, 0, 9f), 12f);
            Crenellations(world, new Vector3(8.6f, 0, -15f), new Vector3(8.6f, 0, 9f), 12f);

            // Fachada con el gran arco apuntado (abertura de 6 x 10 m).
            WallBox(world, "FachadaIzq", new Vector3(-5.8f, 7f, 9f), new Vector3(5.6f, 14f, 1.6f), "StoneDark");
            WallBox(world, "FachadaDer", new Vector3(5.8f, 7f, 9f), new Vector3(5.6f, 14f, 1.6f), "StoneDark");
            WallBox(world, "Dintel", new Vector3(0f, 12.9f, 9f), new Vector3(6.4f, 2.2f, 1.6f), "StoneDark");
            Part("DovelaIzq", world, B(4.2f, 0.9f, 1.6f, 1f), "StoneDark", new Vector3(-1.75f, 10.9f, 9f), new Vector3(0, 0, 32f));
            Part("DovelaDer", world, B(4.2f, 0.9f, 1.6f, 1f), "StoneDark", new Vector3(1.75f, 10.9f, 9f), new Vector3(0, 0, -32f));
            Part("Clave", world, K.Prism(4, 0.45f, 0f, 0.7f, 1f), "Gold", new Vector3(0, 11.9f, 8.1f), new Vector3(90, 0, 0));
            Part("MolduraIzq", world, B(0.18f, 10f, 0.3f, 1f), "Bronze", new Vector3(-3.05f, 5f, 8.15f));
            Part("MolduraDer", world, B(0.18f, 10f, 0.3f, 1f), "Bronze", new Vector3(3.05f, 5f, 8.15f));

            // Campana inmóvil colgada del arco.
            HangingChain(world, new Vector3(0, 11.6f, 9f), 2.4f);
            Part("Campana", world, K.Prism(12, 0.95f, 0.38f, 1.35f, 1f), "Bronze", new Vector3(0, 7.85f, 9f));
            Part("Corona", world, K.Prism(8, 0.3f, 0.18f, 0.25f, 1f), "Bronze", new Vector3(0, 9.2f, 9f));
            Part("Badajo", world, K.Prism(8, 0.12f, 0.05f, 0.5f, 1f), "IronDark", new Vector3(0, 7.55f, 9f));

            // Columnas de la nave con antorchas hacia el centro.
            foreach (float z in new[] { -12f, -7f, -2f, 3f })
            {
                Pillar(world, new Vector3(-4.8f, 0, z), 8f, false, 0);
                Pillar(world, new Vector3(4.8f, 0, z), 8f, false, 0);
            }
            foreach (float z in new[] { -7f, 3f })
            {
                WallTorch(world, new Vector3(-4.15f, 3.2f, z), 90f);
                WallTorch(world, new Vector3(4.15f, 3.2f, z), -90f);
            }
            Place(_pBrazier, world, new Vector3(-2.1f, 0, 5.6f));
            Place(_pBrazier, world, new Vector3(2.1f, 0, 5.6f));

            // Rosetones altos y sus haces de luz sobre el damero.
            var violet = new Color(0.55f, 0.4f, 1f);
            foreach (float z in new[] { -6f, 1f })
            {
                RoseWindowAt(world, new Vector3(-7.95f, 8.2f, z), -90f, 3f, violet);
                RoseWindowAt(world, new Vector3(7.95f, 8.2f, z), 90f, 3f, violet);
                LightShaft(world, new Vector3(-7.6f, 8.2f, z), new Vector3(-1.8f, 0f, z + 1.5f), 2.6f, "LightShaftBlue");
                LightShaft(world, new Vector3(7.6f, 8.2f, z), new Vector3(1.8f, 0f, z + 1.5f), 2.6f, "LightShaftBlue");
            }
            // Luz de luna que entra por el arco.
            LightShaft(world, new Vector3(0f, 10.5f, 9.6f), new Vector3(0f, 0f, 1f), 5.2f, "LightShaftBlue");

            // Terraza: balaustrada, estatuas que vigilan y torres lejanas recortadas contra el cielo.
            WallBox(world, "Balaustrada", new Vector3(0f, 0.55f, 22.6f), new Vector3(16f, 1.1f, 0.5f), "StoneDark");
            Place(_pStatue, world, new Vector3(-5.5f, 0, 14f), 120f);
            Place(_pStatue, world, new Vector3(5.5f, 0, 14f), 240f);
            Tower(world, new Vector3(-15f, -6f, 38f), 2.4f, 18f, "RoofSlate", 1);
            Tower(world, new Vector3(13f, -8f, 46f), 2.8f, 22f, "RoofTeal", 2);
            Tower(world, new Vector3(-4f, -10f, 62f), 2f, 20f, "RoofSlate", 3);
            DeadTree(world, new Vector3(6.2f, 0, 18.5f), 4);

            MossPatch(world, new Vector3(-2.5f, 0, -4f), new Vector2(1.6f, 1.1f), 20f);
            MossPatch(world, new Vector3(3.1f, 0, 1.5f), new Vector2(1.2f, 0.9f), -35f);
            MossPatch(world, new Vector3(-6f, 0, 6.5f), new Vector2(1.4f, 2f), 5f);
            Stardust(world, new Vector3(0, 4.5f, -2f), new Vector3(12f, 8f, 22f), 16f, H(0xA4AAE8), H(0xE1A049));
            Stardust(world, new Vector3(0, 5f, 15f), new Vector3(16f, 9f, 12f), 10f, H(0xA4AAE8), H(0xB7DDF5));

            // El Desnombrado en el umbral, de espaldas, mirando la luna.
            ShowcaseKnight(world, new Vector3(0.5f, 0f, 6.3f), 10f);

            var cam = MakeCamera(null, new Vector3(0.8f, 1.7f, -5.5f), new Vector3(-12.8f, -3.2f, 0f));
            var title = new GameObject("MenuPrincipal").AddComponent<TitleScreen>();
            title.cameraRig = cam.transform;
            title.firstScene = "SilentChapel";
            // La escena de título anterior (Bootstrap) queda sustituida por MainMenu.
            AssetDatabase.DeleteAsset(SceneDir + "/Bootstrap.unity");
            return Save(scene, "MainMenu");
        }

        /// <summary>Haz de luz aditivo (dos planos cruzados) que cae de 'from' a 'to'.</summary>
        static void LightShaft(Transform parent, Vector3 from, Vector3 to, float width, string mat)
        {
            Vector3 dir = to - from;
            float len = dir.magnitude;
            dir /= len;
            Vector3 side = Vector3.Cross(dir, Vector3.forward).sqrMagnitude > 0.01f ? Vector3.Cross(dir, Vector3.forward).normalized : Vector3.right;
            for (int k = 0; k < 2; k++)
            {
                Vector3 normal = Vector3.Cross(side, dir).normalized;
                if (k == 1) normal = side;
                var go = Node("Haz", parent, from);
                go.transform.rotation = Quaternion.LookRotation(normal, -dir);
                go.transform.localScale = new Vector3(width, len, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = K.ShaftQuad();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = K.M(mat);
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }
        // ================================================================== build

        [MenuItem("Hollow Fable/Compilar Windows", priority = 20)]
        public static void BuildWindows()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows"));
            Directory.CreateDirectory(dir);
            var options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    SceneDir + "/MainMenu.unity", SceneDir + "/SilentChapel.unity",
                    SceneDir + "/" + AtriumScene + ".unity", SceneDir + "/" + ValleyScene + ".unity",
                },
                locationPathName = Path.Combine(dir, "TheHollowFable.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[HollowFable] Build: " + report.summary.result + " → " + options.locationPathName);
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
