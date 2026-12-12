using System.Collections;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Marco/cuadro (canon V3). Tres usos:
    ///   - <see cref="Kind.AtriumFrame"/>: cuadro de la galería del Atrio. Sellado → solo se inspecciona;
    ///     abierto/en curso/reparado → se entra a la fábula.
    ///   - <see cref="Kind.ReturnThreshold"/>: umbral de retorno dentro de una fábula → Atrio, frente a su cuadro.
    ///   - <see cref="Kind.ConclusionExit"/>: salida tras la acción de conclusión: confirma la reparación
    ///     (Sello del Margen, abre exactamente el siguiente cuadro) y lleva al Atrio.
    /// Al cruzar, el pigmento ondula ~0,7 s con un roce de pincel antes del fundido.
    /// </summary>
    public sealed class FramePortal : Interactable
    {
        public enum Kind { AtriumFrame, ReturnThreshold, ConclusionExit }

        public Kind kind = Kind.AtriumFrame;
        public string fableId = "P00";

        [Header("Aspecto")]
        public Renderer canvas;
        [Tooltip("Cortina oscura del estado SELLADO.")]
        public GameObject curtain;
        [Tooltip("Marca de cera del estado REPARADO.")]
        public GameObject waxSeal;
        public Light glow;

        bool _crossing;
        MaterialPropertyBlock _mpb;

        FableDefinition Def => FableCatalog.Current.Get(fableId);

        public override string Prompt
        {
            get
            {
                switch (kind)
                {
                    case Kind.ReturnThreshold: return "Volver al Atrio";
                    case Kind.ConclusionExit: return "Cruzar el marco";
                    default:
                        var st = FableProgressionService.FrameStateOf(fableId);
                        var d = Def;
                        string name = d != null ? d.displayName : fableId;
                        return st == FrameState.Sealed ? Loc.F("Inspeccionar ({0}, sellado)", fableId) : Loc.F("Entrar: {0}", Loc.T(name));
                }
            }
        }

        public override bool CanInteract(PlayerController player) =>
            base.CanInteract(player) && !MenuState.AnyOpen && !_crossing && !SceneTransition.IsBusy && BossEncounter.Engaged == null;

        void Start() => Refresh();

        public void Refresh()
        {
            if (kind != Kind.AtriumFrame) return;
            var st = FableProgressionService.FrameStateOf(fableId);
            if (curtain != null) curtain.SetActive(st == FrameState.Sealed);
            if (waxSeal != null) waxSeal.SetActive(st == FrameState.Repaired);
            if (glow != null) glow.enabled = st != FrameState.Sealed;
        }

        void Update()
        {
            // Animación muy lenta del pigmento (cuadros abiertos) y ondulación al cruzar.
            if (canvas == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            canvas.GetPropertyBlock(_mpb);
            _mpb.SetFloat("_Ripple", _crossing ? 1f : 0f);
            canvas.SetPropertyBlock(_mpb);
        }

        public override void Interact(PlayerController player)
        {
            var def = Def;
            switch (kind)
            {
                case Kind.AtriumFrame:
                    var st = FableProgressionService.FrameStateOf(fableId);
                    // Inspeccionar un cuadro también registra el hecho de que llevan a lugares reales.
                    if (GameSession.Instance != null && FableProgressionService.HubUnlocked) GameSession.Instance.SetFlag(Maevra.PortalsReal);
                    if (st == FrameState.Sealed)
                    {
                        AudioService.Play(Sfx.UISelect);
                        HUDMessages.ShowItem(def != null ? Loc.F("{0} · sellado", def.id) : "Sellado",
                                             Loc.T("El camino aún no se ha abierto.") + (def != null ? " " + Loc.T(def.sealedHint) : ""));
                        return;
                    }
                    if (def == null || !def.IsPlayable)
                    {
                        // Build del capítulo I: P02 se abre al reparar P01, pero no es jugable.
                        HUDMessages.ShowItem("Fin del capítulo disponible", "El pigmento aún está fresco: no se puede cruzar todavía.");
                        return;
                    }
                    ChoiceMenu.Open(def.displayName, string.IsNullOrEmpty(def.inspectLine) ? def.sealedHint : def.inspectLine,
                                    new[] { "Entrar", "Apartarse" }, i => { if (i == 0) Cross(def.entryScene, def.entrySpawnId); });
                    break;

                case Kind.ReturnThreshold:
                    if (!FableProgressionService.HubUnlocked)
                    {
                        HUDMessages.Show("Al otro lado no hay nada todavía.");
                        return;
                    }
                    Cross(FableCatalog.AtriumScene, "frame_" + fableId);
                    break;

                case Kind.ConclusionExit:
                    if (!FableProgressionService.CommitResolution(fableId))
                    {
                        HUDMessages.Show("La superficie se resiste. La fábula aún no ha encontrado su curso.");
                        return;
                    }
                    HUDMessages.ShowItem("La fábula ha encontrado su curso",
                        Loc.T(def != null ? def.sealName : "Sello del Margen") + " · " + Loc.T("Reliquia de Resonancia"));
                    Cross(FableCatalog.AtriumScene, "frame_" + fableId);
                    break;
            }
        }

        void Cross(string scene, string spawn)
        {
            if (_crossing) return;
            StartCoroutine(CrossRoutine(scene, spawn));
        }

        IEnumerator CrossRoutine(string scene, string spawn)
        {
            _crossing = true;
            AudioService.Play(Sfx.Canvas, transform.position);
            if (GameSession.Instance != null) GameSession.Instance.Save();
            yield return new WaitForSecondsRealtime(0.7f);
            SceneTransition.Load(scene, spawn);
            _crossing = false;
        }
    }
}
