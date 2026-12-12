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
    /// MainMenu / PrototypeArena / SilentChapel, URP y los ajustes del proyecto.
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
        static GameObject _pKnight, _pHollow, _pBrute, _pShrine, _pStatue, _pRelic, _pGate, _pRift, _pArch, _pRemnant, _pBrazier, _pStall;
        static SkinnedModel _knightModel, _goblinModel;
        static SkinnedModel.Instance _knightInst;
        static Material _mKnight, _mKnightCape, _mGoblin;

        [MenuItem("Hollow Fable/Construir prototipo", priority = 0)]
        public static void BuildAllMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
            EditorSceneManager.OpenScene(SceneDir + "/PrototypeArena.unity");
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

            K = new RetroAssetKit();
            K.BuildTexturesAndMaterials();
            BuildWeapons();
            BuildBossWeapons();
            BuildProgressionBalance();
            BuildFableData();
            BuildPrefabs();
            _pSacristan = SavePrefab(BuildSacristan(), "Jefe_SacristanCiego");
            AssetDatabase.SaveAssets();

            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(BuildMainMenu(), true),
                new EditorBuildSettingsScene(BuildArena(), true),
                new EditorBuildSettingsScene(BuildChapel(), true),
                new EditorBuildSettingsScene(BuildAtrium(), true),
                new EditorBuildSettingsScene(BuildValley(), true),
            };
            EditorBuildSettings.scenes = scenes.ToArray();
            BuildChapterBlockout(); // capítulo I, bloque B: escenas de blockout fuera de la build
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
            // La rendija en V del yelmo va pintada en el atlas: su máscara es el mapa de emisión.
            _mKnight = K.TexturedMaterial("Caballero", Root + "/Art/Textures/T_Caballero.png", 1.45f, 0.45f,
                                          Root + "/Art/Textures/T_Caballero_Emision.png", new Color(0.8f, 0.92f, 1f));
            // El manto es una lámina de una cara: se pinta por las dos.
            _mKnightCape = K.TexturedMaterial("CaballeroCapa", Root + "/Art/Textures/T_CaballeroCapa.png", 1.45f, 0.15f, cullOff: true);
            _mGoblin = K.TexturedMaterial("Duende", Root + "/Art/Textures/T_Duende.png", 1.1f, 0.2f);
            if (_knightModel == null || _mKnight == null) Debug.LogWarning("[HollowFable] Sin modelo del caballero: se usa el procedural.");
            if (_goblinModel == null || _mGoblin == null) Debug.LogWarning("[HollowFable] Sin modelo del duende: la caseta no tendrá mercader.");
        }

        static void BuildPrefabs()
        {
            LoadModels();
            _pKnight = SavePrefab(BuildKnight(), "Jugador_Caballero");
            _pHollow = SavePrefab(BuildHollow(false), "Enemigo_Hueco");
            _pBrute = SavePrefab(BuildHollow(true), "Enemigo_HuecoDesfigurado");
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

        /// <summary>Altura canónica del Desnombrado (V3).</summary>
        const float KnightHeight = 2.12f;

        static GameObject BuildKnight()
        {
            var root = new GameObject("Jugador");
            var cc = root.AddComponent<CharacterController>();
            cc.height = KnightHeight - 0.06f; cc.radius = 0.38f; cc.center = new Vector3(0, (KnightHeight - 0.06f) * 0.5f, 0); cc.stepOffset = 0.38f; cc.slopeLimit = 50f;

            var rig = KnightVisual(root);

            var pc = root.AddComponent<PlayerController>();
            root.AddComponent<Mana>();
            pc.weapon = _sword;
            pc.rig = rig;
            var dmg = root.GetComponent<Damageable>();
            dmg.team = Team.Player; dmg.maxHealth = 100; dmg.maxPoise = 35; dmg.centerHeight = KnightHeight * 0.62f;
            root.GetComponent<Hitbox>().height = KnightHeight * 0.6f;
            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            return root;
        }

        /// <summary>Aspecto completo del Desnombrado (modelo, esqueleto, clips, capa, visor y contorno), sin control de juego.</summary>
        static CharacterRig KnightVisual(GameObject root)
        {
            GameObject body, torso, head, armL, armR, legL, legR;
            _knightInst = null;
            if (_knightModel != null && _mKnight != null)
                KnightFromModel(root.transform, out body, out torso, out head, out armL, out armR, out legL, out legR);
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
                var sword = Node("Espada", armR.transform, new Vector3(0, -0.58f, 0.02f));
                Part("Empuñadura", sword.transform, B(0.05f, 0.05f, 0.22f), "Wood", Vector3.zero);
                Part("Guarda", sword.transform, B(0.3f, 0.05f, 0.06f), "Gold", new Vector3(0, 0, 0.12f));
                Part("Hoja", sword.transform, B(0.07f, 0.03f, 1.0f), "Iron", new Vector3(0, 0, 0.64f));
                Part("Punta", sword.transform, K.Prism(4, 0.05f, 0f, 0.14f, 2f), "Iron", new Vector3(0, 0, 1.14f), new Vector3(90, 0, 0));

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
            KnightVisual(root);
            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            return root;
        }

        /// <summary>Caballero a partir de caballero.glb, con esqueleto y la capa separada (rig_characters.py).</summary>
        static void KnightFromModel(Transform root, out GameObject body, out GameObject torso, out GameObject head,
                                    out GameObject armL, out GameObject armR, out GameObject legL, out GameObject legR)
        {
            // Canon V3: el Desnombrado mide 2,12 m (cuernos incluidos). La escala va en un nodo intermedio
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
            // El modelo no trae arma: espada procedural en el puño derecho (el guantelete acaba 0,13 m bajo la muñeca).
            Sword(inst["Hand.R"], new Vector3(0f, -0.07f, 0.01f));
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
                new SpringChains.SphereCollider { bone = inst["Hips"], offset = new Vector3(0f, -0.02f, 0f), radius = 0.2f },
                new SpringChains.SphereCollider { bone = inst["Spine"], offset = new Vector3(0f, 0.12f, 0f), radius = 0.17f },
                new SpringChains.SphereCollider { bone = inst["Thigh.L"], offset = new Vector3(0f, -0.15f, 0f), radius = 0.13f },
                new SpringChains.SphereCollider { bone = inst["Thigh.R"], offset = new Vector3(0f, -0.15f, 0f), radius = 0.13f },
                new SpringChains.SphereCollider { bone = inst["Shin.L"], offset = new Vector3(0f, -0.18f, 0f), radius = 0.11f },
                new SpringChains.SphereCollider { bone = inst["Shin.R"], offset = new Vector3(0f, -0.18f, 0f), radius = 0.11f },
                new SpringChains.SphereCollider { bone = inst["Forearm.L"], offset = new Vector3(0f, -0.12f, 0f), radius = 0.09f },
                new SpringChains.SphereCollider { bone = inst["Forearm.R"], offset = new Vector3(0f, -0.12f, 0f), radius = 0.09f },
            };
            cape.stiffness = 0.05f;
            cape.rootStiffness = 0.3f;
            cape.damping = 0.08f;
            cape.gravity = 9f;
            cape.inertia = 0.85f;
            cape.flutter = 0.5f;
        }

        static void Sword(Transform hand, Vector3 pos)
        {
            var sword = Node("Espada", hand, pos);
            Part("Empuñadura", sword.transform, B(0.05f, 0.05f, 0.22f), "Wood", Vector3.zero);
            Part("Guarda", sword.transform, B(0.3f, 0.05f, 0.06f), "Gold", new Vector3(0, 0, 0.12f));
            Part("Hoja", sword.transform, B(0.07f, 0.03f, 1.0f), "Iron", new Vector3(0, 0, 0.64f));
            Part("Punta", sword.transform, K.Prism(4, 0.05f, 0f, 0.14f, 2f), "Iron", new Vector3(0, 0, 1.14f), new Vector3(90, 0, 0));
        }

        static GameObject BuildHollow(bool brute)
        {
            float s = brute ? 1.4f : 1f;
            var root = new GameObject(brute ? "HuecoDesfigurado" : "Hueco");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f * s; cc.radius = 0.33f * s; cc.center = new Vector3(0, 0.875f * s, 0); cc.stepOffset = 0.3f;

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

            var rig = root.AddComponent<CharacterRig>();
            rig.body = body.transform; rig.torso = torso.transform; rig.head = head.transform;
            rig.armL = armL; rig.armR = armR; rig.legL = legL; rig.legR = legR;
            rig.hunch = brute ? 24f : 18f;
            rig.strideDegrees = 26f;

            var brain = root.AddComponent<EnemyBrain>();
            brain.weapon = brute ? _bruteClaw : _claw;
            brain.rig = rig;
            brain.echoReward = brute ? 240 : 60;
            brain.chaseSpeed = brute ? 2.6f : 3.3f;
            brain.attackRange = brute ? 2.6f : 1.9f;
            brain.heavyChance = brute ? 0.45f : 0.3f;

            var dmg = root.GetComponent<Damageable>();
            dmg.team = Team.Enemy;
            dmg.maxHealth = brute ? 170 : 70;
            dmg.maxPoise = brute ? 70 : 25;
            dmg.centerHeight = 1.1f * s;
            root.GetComponent<Hitbox>().height = 1.1f * s;
            var per = root.GetComponent<Perception>();
            per.eyeHeight = 1.5f * s;
            per.sightRange = brute ? 13f : 11f;
            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            root.GetComponent<BlobShadow>().radius = 0.5f * s;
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
            title.firstScene = "PrototypeArena";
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

        // ------------------------------------------------------------- PrototypeArena

        static string BuildArena()
        {
            var scene = NewScene("PatioDeLasVoces", out var world);
            // Patio: castillo bajo cielo cobalto con luna (8989cf49, images1); antorchas naranjas.
            Atmosphere(Profile("Patio", p =>
            {
                p.fogColor = H(0x1C1650); p.fogStart = 16f; p.fogEnd = 64f;
                p.ambientSky = H(0x6852D4); p.ambientEquator = H(0x40308C); p.ambientGround = H(0x1A1430);
                p.moonDirection = new Vector3(-0.45f, 0.5f, 0.75f);
                p.moonLightIntensity = 0.85f;
            }));

            // Suelo y murallas exteriores (con almenas).
            Solid("Suelo", world, K.Box(new Vector3(64, 1, 64), 0.25f), "Floor", new Vector3(0, -0.5f, 0));
            var walls = Node("Murallas", world, Vector3.zero).transform;
            WallBox(walls, "Sur", new Vector3(0, 3, -30.5f), new Vector3(62, 6, 1));
            WallBox(walls, "Este", new Vector3(30.5f, 3, 0), new Vector3(1, 6, 62));
            WallBox(walls, "Oeste", new Vector3(-30.5f, 3, 0), new Vector3(1, 6, 62));
            WallBox(walls, "NorteO", new Vector3(-16.75f, 3, 30.5f), new Vector3(28.5f, 6, 1));
            WallBox(walls, "NorteE", new Vector3(16.75f, 3, 30.5f), new Vector3(28.5f, 6, 1));
            Crenellations(walls, new Vector3(-30, 0, -30.5f), new Vector3(30, 0, -30.5f), 6f);
            Crenellations(walls, new Vector3(30.5f, 0, -30), new Vector3(30.5f, 0, 30), 6f);
            Crenellations(walls, new Vector3(-30.5f, 0, -30), new Vector3(-30.5f, 0, 30), 6f);

            // Silueta de castillo (8989cf49): torres de esquina con tejado de teja verde azulado,
            // torres que flanquean la puerta norte y fachada con rosetón rojo y azul sobre el arco.
            var castle = Node("Castillo", world, Vector3.zero).transform;
            Tower(castle, new Vector3(-30.5f, 0, -30.5f), 3.2f, 12f, "RoofTeal", 1);
            Tower(castle, new Vector3(30.5f, 0, -30.5f), 3.2f, 13f, "RoofTeal", 2);
            Tower(castle, new Vector3(-30.5f, 0, 30.5f), 3.6f, 15f, "RoofSlate", 3);
            Tower(castle, new Vector3(30.5f, 0, 30.5f), 3.6f, 14f, "RoofSlate", 4);
            Tower(castle, new Vector3(-5.2f, 0, 31.2f), 2.1f, 11f, "RoofTeal", 5);
            Tower(castle, new Vector3(5.2f, 0, 31.2f), 2.1f, 11f, "RoofTeal", 6);
            WallBox(castle, "Fachada", new Vector3(0, 8.5f, 30.8f), new Vector3(8.4f, 5f, 1.4f));
            Crenellations(castle, new Vector3(-3.6f, 0, 30.8f), new Vector3(3.6f, 0, 30.8f), 11f);
            RoseWindowAt(castle, new Vector3(0, 8.4f, 30.05f), 0f, 3.2f, new Color(0.75f, 0.25f, 0.45f));

            // Antorchas de pared a lo largo de las murallas (charcos de luz cálida sobre piedra fría).
            var torches = Node("Antorchas", world, Vector3.zero).transform;
            foreach (float x in new[] { -22f, -12f, 17f, 24f }) WallTorch(torches, new Vector3(x, 2.6f, -29.95f), 0f);
            foreach (float x in new[] { -22f, -11f, 11f, 22f }) WallTorch(torches, new Vector3(x, 2.6f, 29.95f), 180f);
            foreach (float z in new[] { -20f, 0f, 14f }) WallTorch(torches, new Vector3(29.95f, 2.6f, z), -90f);
            foreach (float z in new[] { -20f, 0f, 14f }) WallTorch(torches, new Vector3(-29.95f, 2.6f, z), 90f);

            // Musgo en las juntas del patio, árboles secos y cadenas junto a la verja.
            var deco = Node("Decorado", world, Vector3.zero).transform;
            var rng = new System.Random(64);
            for (int i = 0; i < 16; i++)
            {
                float side = (float)rng.NextDouble();
                Vector3 p = side < 0.5f
                    ? new Vector3(-28f + (float)rng.NextDouble() * 56f, 0, rng.NextDouble() < 0.5 ? -28.6f : 28.6f)
                    : new Vector3(rng.NextDouble() < 0.5 ? -28.6f : 28.6f, 0, -28f + (float)rng.NextDouble() * 56f);
                MossPatch(deco, p, new Vector2(1f + (float)rng.NextDouble() * 1.6f, 0.8f + (float)rng.NextDouble() * 1.2f), (float)rng.NextDouble() * 360f);
            }
            foreach (var p in new[] { new Vector3(-6, 0, 6), new Vector3(7, 0, -3), new Vector3(-12, 0, 18), new Vector3(12, 0, 20) })
                MossPatch(deco, p, new Vector2(1.6f, 1.1f), p.x * 13f);
            DeadTree(deco, new Vector3(-25f, 0, 8f), 1);
            DeadTree(deco, new Vector3(25f, 0, -20f), 2);
            DeadTree(deco, new Vector3(-24f, 0, -26f), 3);
            HangingChain(deco, new Vector3(2.4f, 3.4f, -11.45f), 1.8f);
            HangingChain(deco, new Vector3(6.2f, 3.4f, -11.45f), 1.3f);

            // Muro interior con paso al oeste y la verja-atajo (se abre desde el norte).
            var inner = Node("MuroInterior", world, Vector3.zero).transform;
            WallBox(inner, "Tramo1", new Vector3(-28f, 1.75f, -12), new Vector3(4, 3.5f, 1), "StoneDark");
            WallBox(inner, "Tramo2", new Vector3(-10f, 1.75f, -12), new Vector3(24, 3.5f, 1), "StoneDark");
            WallBox(inner, "Tramo3", new Vector3(18.3f, 1.75f, -12), new Vector3(23.4f, 3.5f, 1), "StoneDark");
            var gate = Place(_pGate, world, new Vector3(4.3f, 0, -12));
            gate.GetComponent<ShortcutGate>().gateId = "arena_gate";

            // Entrada, santuario y puntos de aparición.
            Spawn(world, SpawnPoint.DefaultId, new Vector3(0, 0, -26), 0f);
            var shrine = Place(_pShrine, world, new Vector3(-6, 0, -21), 30f).GetComponent<Shrine>();
            shrine.shrineId = "arena_shrine";
            shrine.displayName = "Santuario del Patio";
            Spawn(world, "arena_shrine", new Vector3(-4.6f, 0, -17.6f), 20f);
            Place(_pBrazier, world, new Vector3(-3.5f, 0, -24));
            Place(_pBrazier, world, new Vector3(3.5f, 0, -24));

            // Caseta del boticario (el duende vende pociones), contra la muralla sur.
            Place(_pStall, world, new Vector3(9f, 0, -27.4f), 0f);

            // Puerta norte → Capilla Silenciosa.
            var arch = Place(_pArch, world, new Vector3(0, 0, 30.5f));
            var archDoor = arch.GetComponent<SceneDoor>();
            archDoor.targetScene = "SilentChapel";
            archDoor.targetSpawnId = SpawnPoint.DefaultId;
            archDoor.verb = "Entrar en la capilla";
            Spawn(world, "from_chapel", new Vector3(0, 0, 26.5f), 180f);
            Place(_pBrazier, world, new Vector3(-4, 0, 27));
            Place(_pBrazier, world, new Vector3(4, 0, 27));

            // Plaza central: anillo de pilares, algunos rotos.
            var plaza = Node("Plaza", world, Vector3.zero).transform;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.2f;
                Pillar(plaza, new Vector3(Mathf.Sin(a) * 10f, 0, 6 + Mathf.Cos(a) * 10f), i % 3 == 1 ? 2.2f : 5f, i % 3 == 1, i);
            }
            foreach (var bp in new[] { new Vector3(-5, 0, 0), new Vector3(5, 0, 0), new Vector3(-5, 0, 12), new Vector3(5, 0, 12), new Vector3(-20, 0, 17), new Vector3(20, 0, 17), new Vector3(-20, 0, -8), new Vector3(20, 0, -8) })
                Place(_pBrazier, plaza, bp);

            // Estatuas que observan (Percepción alterada).
            Place(_pStatue, world, new Vector3(-14, 0, -4), 60f);
            Place(_pStatue, world, new Vector3(14, 0, -4), -60f);
            Place(_pStatue, world, new Vector3(0, 0, 23), 180f);

            // Huecos.
            var enemies = Node("Enemigos", world, Vector3.zero).transform;
            foreach (var p in new[] { new Vector3(6, 0, 2), new Vector3(-7, 0, 8), new Vector3(3, 0, 14), new Vector3(14, 0, -7), new Vector3(-22, 0, -4) })
                Place(_pHollow, enemies, p, Random.Range(0f, 360f));

            // Hueco desfigurado en la plaza y grieta hacia la cripta de la capilla (ruta interna del prototipo).
            Place(_pBrute, enemies, new Vector3(0, 0, 6), 180f);
            var rift = Place(_pRift, world, new Vector3(24, 0, 22), -45f);
            var riftDoor = rift.GetComponent<SceneDoor>();
            riftDoor.targetScene = "SilentChapel";
            riftDoor.targetSpawnId = "rift";

            // Reliquia sobre un altar.
            Solid("Altar", world, K.Box(new Vector3(1.6f, 1f, 1f), 1f), "Stone", new Vector3(-22, 0.5f, 20));
            var relic = Place(_pRelic, world, new Vector3(-22, 1.6f, 20)).GetComponent<Relic>();
            relic.relicId = "relic_tooth";
            relic.displayName = "Diente de la Santa Muda";
            relic.lore = "Nunca pronunció una oración. Dicen que por eso todas las suyas fueron escuchadas.";
            relic.echoes = 200;

            // Charca violeta (decorado): refleja la luna.
            Part("CharcaVioleta", world, K.Box(new Vector3(7, 0.06f, 7), 0.25f), "PoolViolet", new Vector3(18, 0.03f, 13));
            var agua = Node("SonidoAgua", world, new Vector3(18, 0.4f, 13));
            agua.AddComponent<AudioSource>().playOnAwake = false;
            var ae = agua.AddComponent<AmbientEmitter>();
            ae.kind = LoopSfx.Water; ae.volume = 0.5f; ae.minDistance = 2f; ae.maxDistance = 11f;

            // Ojos en el cielo que siguen al jugador (ambientación).
            BuildSkyEyes(world);
            Stardust(world, new Vector3(0, 4f, 4f), new Vector3(50f, 7f, 50f), 14f, H(0xA4AAE8), H(0xB7DDF5));
            world.gameObject.AddComponent<FableSceneGuard>().fableId = "P00";

            Place(_pRemnant, world, Vector3.zero);
            PlayerAndCamera(world, new Vector3(0, 0, -26), 0f);
            return Save(scene, "PrototypeArena");
        }

        // ------------------------------------------------------------- SilentChapel

        static string BuildChapel()
        {
            var scene = NewScene("CapillaSilenciosa", out var world);
            // Capilla: interior violeta con vidriera roja y haz de luz (images7). Reverberación de piedra.
            Atmosphere(Profile("Capilla", p =>
            {
                p.fogColor = H(0x2E1A47); p.fogStart = 12f; p.fogEnd = 44f;
                p.ambientSky = H(0x6A46A4); p.ambientEquator = H(0x46306E); p.ambientGround = H(0x1C1228);
                p.skyZenith = H(0x120A2E); p.skyMid = H(0x2A1440); p.skyGround = H(0x0E0911);
                p.cloudShadow = H(0x24112E); p.cloudLit = H(0x3F154D); p.cloudRim = H(0x93403E); p.cobalt = H(0x3A1A8C);
                p.nebulaAmount = 0.5f;
                p.moonDirection = new Vector3(0.3f, 0.6f, 0.7f);
                p.moonLight = H(0x9A8CF0); p.moonLightIntensity = 0.45f;
                p.rimColor = H(0x9088FF);
                p.audioSnapshot = "Interior"; p.windVolume = 0.12f; p.reverb = AudioReverbPreset.StoneCorridor;
            }));

            Solid("Suelo", world, K.Box(new Vector3(24, 1, 48), 0.25f), "Floor", new Vector3(0, -0.5f, 0));
            Solid("Techo", world, K.Box(new Vector3(26, 1, 50), 0.25f), "StoneDark", new Vector3(0, 9.5f, 0));
            WallBox(world, "MuroE", new Vector3(12.5f, 4.5f, 0), new Vector3(1, 9, 50));
            WallBox(world, "MuroO", new Vector3(-12.5f, 4.5f, 0), new Vector3(1, 9, 50));
            WallBox(world, "MuroN", new Vector3(0, 4.5f, 24.5f), new Vector3(26, 9, 1));
            WallBox(world, "MuroS_O", new Vector3(-7.5f, 4.5f, -24.5f), new Vector3(10, 9, 1));
            WallBox(world, "MuroS_E", new Vector3(7.5f, 4.5f, -24.5f), new Vector3(10, 9, 1));
            WallBox(world, "MuroS_Sobre", new Vector3(0, 7f, -24.5f), new Vector3(6, 4, 1));

            // Salida al patio.
            var exit = Place(_pArch, world, new Vector3(0, 0, -24.5f), 180f);
            var exitDoor = exit.GetComponent<SceneDoor>();
            exitDoor.targetScene = "PrototypeArena";
            exitDoor.targetSpawnId = "from_chapel";
            exitDoor.verb = "Salir al patio";
            Spawn(world, SpawnPoint.DefaultId, new Vector3(0, 0, -20.5f), 0f);

            var shrine = Place(_pShrine, world, new Vector3(-8, 0, -18), 60f).GetComponent<Shrine>();
            shrine.shrineId = "chapel_shrine";
            shrine.displayName = "Santuario de la Capilla";
            Spawn(world, "chapel_shrine", new Vector3(-5.6f, 0, -15.4f), 30f);

            // Columnas y bancos.
            for (int i = 0; i < 5; i++)
            {
                float z = -14f + i * 6.5f;
                Solid("ColumnaO", world, K.Prism(8, 0.5f, 0.45f, 9f, 0.5f), "Stone", new Vector3(-5, 0, z), default, false);
                Solid("ColumnaE", world, K.Prism(8, 0.5f, 0.45f, 9f, 0.5f), "Stone", new Vector3(5, 0, z), default, false);
                if (i % 2 == 0)
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        // Antorcha de pared en la cara interior de la columna.
                        var sc = Node("Antorcha", world, new Vector3(sx * 4.45f, 2.6f, z)).transform;
                        Part("Soporte", sc, B(0.12f, 0.5f, 0.12f), "IronDark", Vector3.zero, new Vector3(0, 0, -sx * 25f));
                        Part("Fuego", sc, K.Prism(4, 0.1f, 0f, 0.3f, 1f), "Flame", new Vector3(-sx * 0.12f, 0.3f, 0), new Vector3(0, 45, 0));
                        PointGlow(sc, new Vector3(-sx * 0.6f, 0.4f, 0), new Color(1f, 0.55f, 0.25f), 9f, 1.5f, "GlowFire", 0.9f, 0.2f);
                    }
            }
            for (int i = 0; i < 7; i++)
            {
                float z = -12f + i * 3f;
                Pew(world, new Vector3(-8.5f, 0, z), 5f);
                Pew(world, new Vector3(8.5f, 0, z), 5f);
            }

            // Presbiterio y altar.
            Solid("Grada1", world, K.Box(new Vector3(9, 0.3f, 4.5f), 0.5f), "Stone", new Vector3(0, 0.15f, 13));
            Solid("Grada2", world, K.Box(new Vector3(6.5f, 0.3f, 3f), 0.5f), "Stone", new Vector3(0, 0.45f, 13.5f));
            Solid("Altar", world, K.Box(new Vector3(3, 1f, 1.2f), 1f), "Stone", new Vector3(0, 1.1f, 13.6f));
            Part("Mantel", world, K.Box(new Vector3(3.1f, 0.05f, 1.3f), 1f), "ClothViolet", new Vector3(0, 1.62f, 13.6f));
            for (int i = 0; i < 6; i++)
            {
                float x = -1.3f + i * 0.52f;
                float h = 0.2f + (i % 3) * 0.1f;
                Part("Vela" + i, world, K.Box(new Vector3(0.07f, h, 0.07f), 2f), "Bone", new Vector3(x, 1.65f + h * 0.5f, 13.4f));
                Part("Llama" + i, world, K.Box(new Vector3(0.05f, 0.08f, 0.05f), 2f), "Flame", new Vector3(x, 1.65f + h + 0.04f, 13.4f));
            }
            PointGlow(world, new Vector3(0, 2.1f, 13.1f), new Color(1f, 0.7f, 0.4f), 7f, 2f, "GlowFire", 0.6f, 0.1f);
            var big = Place(_pStatue, world, new Vector3(0, 0, 16.2f), 180f);
            // Rosetón del ábside (images7): vidriera roja y azul que tiñe la nave de violeta.
            RoseWindowAt(world, new Vector3(0, 6.4f, 23.95f), 0f, 4.2f, new Color(0.62f, 0.3f, 0.85f));
            Stardust(world, new Vector3(0, 4f, 4f), new Vector3(20f, 7f, 40f), 10f, H(0x8C5CE0), H(0xC08CF0));
            foreach (float x in new[] { -9f, 9f }) WallTorch(world, new Vector3(x, 2.8f, 23.95f), 180f);
            var cdeco = Node("Musgo", world, Vector3.zero).transform;
            foreach (var p in new[] { new Vector3(-10.5f, 0, -6), new Vector3(10.6f, 0, 4), new Vector3(-10.4f, 0, 18), new Vector3(3, 0, -21), new Vector3(10.5f, 0, -16) })
                MossPatch(cdeco, p, new Vector2(1.2f, 1.8f), p.z * 7f);
            big.transform.localScale = Vector3.one * 1.8f;

            // Muro del ábside con verja: el atajo se abre desde la cripta secreta (+Z).
            WallBox(world, "Absid_O", new Vector3(-8.5f, 4.5f, 17.8f), new Vector3(7f, 9, 1), "StoneDark");
            WallBox(world, "Absid_C", new Vector3(1.35f, 4.5f, 17.8f), new Vector3(4.7f, 9, 1), "StoneDark");
            // (el tramo x −5…−1 es el pasaje tras el altar: lo construye BuildChapelFable)
            WallBox(world, "Absid_E", new Vector3(10.15f, 4.5f, 17.8f), new Vector3(3.7f, 9, 1), "StoneDark");
            WallBox(world, "Absid_Sobre", new Vector3(6f, 6.8f, 17.8f), new Vector3(4.6f, 4.4f, 1), "StoneDark");
            var gate = Place(_pGate, world, new Vector3(6f, 0, 17.8f));
            gate.GetComponent<ShortcutGate>().gateId = "chapel_crypt_gate";

            // Cripta secreta (sólo se llega por la grieta imposible del patio).
            Spawn(world, "rift", new Vector3(0, 0, 21f), 90f);
            Solid("AltarCripta", world, K.Box(new Vector3(1.4f, 1f, 1f), 1f), "StoneDark", new Vector3(-8, 0.5f, 21.5f));
            var relic = Place(_pRelic, world, new Vector3(-8, 1.6f, 21.5f)).GetComponent<Relic>();
            relic.relicId = "relic_eyelid";
            relic.displayName = "Párpado de Cera";
            relic.lore = "Quien lo lleva no puede cerrar los ojos. Tampoco puede dejar de soñar.";
            relic.echoes = 400;
            Place(_pBrazier, world, new Vector3(-10, 0, 23));

            // Huecos entre los bancos.
            var enemies = Node("Enemigos", world, Vector3.zero).transform;
            foreach (var p in new[] { new Vector3(-8, 0, -5.5f), new Vector3(8, 0, 0.5f), new Vector3(-8, 0, 4f), new Vector3(0, 0, -4f) })
                Place(_pHollow, enemies, p, 180f);

            // P00: Sacristán Ciego, campana funeraria, pasaje y marco de salida al Atrio.
            BuildChapelFable(world, enemies);
            world.gameObject.AddComponent<FableSceneGuard>().fableId = "P00";

            Place(_pRemnant, world, Vector3.zero);
            PlayerAndCamera(world, new Vector3(0, 0, -20.5f), 0f);
            return Save(scene, "SilentChapel");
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
                    SceneDir + "/MainMenu.unity", SceneDir + "/PrototypeArena.unity", SceneDir + "/SilentChapel.unity",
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
