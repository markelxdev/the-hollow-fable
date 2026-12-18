using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Encuentro principal de una fábula. Al caer el jefe se guarda <c>bossResolved</c> al momento
    /// (sin reparar la fábula ni abrir cuadros). Un jefe vencido no reaparece. Muestra la barra del jefe
    /// abajo mientras el jugador está en la arena.
    /// </summary>
    public sealed class BossEncounter : MonoBehaviour
    {
        public string fableId = "P00";
        public string bossId = "boss_sacristan";
        public string displayName = "Sacristán Ciego";
        public float arenaRadius = 13f;
        public float phaseTwoThreshold = 0.5f;
        public float maxVerticalDelta = 7.5f;
        public bool useArenaBoundsXZ;
        public Rect arenaBoundsXZ;
        [TextArea] public string introLine;
        [TextArea] public string deathLine;
        [Tooltip("Segunda fase por debajo de la mitad de la vida: más rápido y más golpes pesados.")]
        [TextArea] public string phaseTwoLine;
        bool _phaseTwo;
        [Tooltip("Objeto que queda en la arena tras la derrota (p. ej. su campana en pie).")]
        public GameObject remains;

        public static BossEncounter Engaged { get; private set; }

        EnemyBrain _brain;
        Damageable _vitals;
        bool _introShown;
        float _hpShown = 1f;

        void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            _vitals = GetComponent<Damageable>();
            _vitals.Died += OnDied;
        }

        void Start()
        {
            var s = FableProgressionService.State(fableId);
            bool beaten = s != null && s.bossResolved;
            if (remains != null) remains.SetActive(beaten);
            if (beaten)
            {
                if (_brain != null) _brain.respawns = false;
                gameObject.SetActive(false);
            }
        }

        void OnDisable()
        {
            if (Engaged == this) Engaged = null;
        }

        public bool IsPlayerInsideArena(Vector3 playerPos)
        {
            if (Mathf.Abs(playerPos.y - transform.position.y) > maxVerticalDelta) return false;
            if (useArenaBoundsXZ)
                return arenaBoundsXZ.Contains(new Vector2(playerPos.x, playerPos.z));
            return Vector3.Distance(playerPos, transform.position) < arenaRadius;
        }

        void Update()
        {
            var p = PlayerController.Instance;
            bool inArena = p != null && !_vitals.IsDead && !p.Vitals.IsDead &&
                           IsPlayerInsideArena(p.transform.position);
            if (inArena && Engaged == null)
            {
                Engaged = this;
                if (!_introShown && !string.IsNullOrEmpty(introLine))
                {
                    _introShown = true;
                    HUDMessages.Show(Loc.T(displayName) + ": «" + Loc.T(introLine) + "»", 4f);
                }
            }
            else if (!inArena && Engaged == this) Engaged = null;
            _hpShown = Mathf.MoveTowards(_hpShown, _vitals.Health01, Time.deltaTime * 0.4f);
            if (!_phaseTwo && !_vitals.IsDead && _vitals.Health01 <= phaseTwoThreshold) EnterPhaseTwo();
        }

        void EnterPhaseTwo()
        {
            _phaseTwo = true;
            if (_brain != null)
            {
                _brain.chaseSpeed *= 1.3f;
                _brain.heavyChance = Mathf.Max(_brain.heavyChance, 0.6f);
                // Poderes más seguidos (sin alargar combos).
                _brain.specialCooldown *= 0.6f;
                if (_brain.bellWaveChance > 0f)
                {
                    // Sacristán: dos ondas por campanada (dos saltos a tiempo) y barre la espalda antes.
                    _brain.bellWaveCount = 2;
                    _brain.bellWaveChance = Mathf.Max(_brain.bellWaveChance, 0.7f);
                    _brain.backSweepCooldown *= 0.6f;
                }
                else
                {
                    // Resto de jefes: más llamas por ráfaga y más golpes de suelo.
                    _brain.volleyCount += 2;
                    _brain.slamChance = Mathf.Max(_brain.slamChance, 0.5f);
                    _brain.volleyChance = Mathf.Max(_brain.volleyChance, 0.4f);
                }
            }
            AudioService.Play(Sfx.Bell, transform.position);
            var clips = GetComponent<BossClips>();
            if (clips != null) clips.EnterPhaseTwo(); // máscara agrietada (B01)
            if (!string.IsNullOrEmpty(phaseTwoLine)) HUDMessages.Show(Loc.T(displayName) + ": «" + Loc.T(phaseTwoLine) + "»", 4f);
        }

        void OnDied(DamageInfo info)
        {
            if (_brain != null) _brain.respawns = false;
            if (Engaged == this) Engaged = null;
            // Fragmentos de Fábula (V3.3 §08): Sacristán +1, Rey +2; recompensa única por jefe. Se guarda con el jefe.
            var s = GameSession.Instance;
            int shards = bossId == "boss_pilgrim_king" ? 2 : 1;
            if (s != null && Progression.SkillTree.GrantShards(s.Data, "FF_" + bossId, shards))
                HUDMessages.ShowItem(Loc.F("+{0} Fragmento de Fábula", shards), "Se guarda aunque caigas.");
            FableProgressionService.MarkBossResolved(fableId, bossId);
            if (remains != null) remains.SetActive(true);
            if (!string.IsNullOrEmpty(deathLine)) HUDMessages.Show(Loc.T(displayName) + ": «" + Loc.T(deathLine) + "»", 5f);
            AudioService.Play(Sfx.Bell, transform.position);
        }

        void OnGUI()
        {
            if (Engaged != this) return;
            GUI.depth = 9;
            float vw = RetroGUI.VW, vh = RetroGUI.VH;
            // Kit (vista 14): entre la cruceta y los Ecos, una sola barra para las dos fases; granate en la segunda.
            float x = 146f, w = Mathf.Max(120f, vw - 124f - x), y = vh - 21f - 7f;
            RetroGUI.SerifText(new Rect(x, y - 13, w, 11), Loc.T(displayName), 9, UIKit.Ink, TextAnchor.MiddleLeft);
            UIKit.Bar(new Rect(x, y, w, 7), _vitals.Health01, _phaseTwo ? UIKit.BarKind.Boss : UIKit.BarKind.Health, _hpShown);
        }
    }
}
