using HollowFable.Core;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>Reliquia: se recoge una vez (se guarda como flag). Da Ecos y/o Lucidez y un fragmento de lore.</summary>
    public sealed class Relic : Interactable
    {
        public string relicId = "relic";
        public string displayName = "Reliquia";
        [TextArea] public string lore;
        public int echoes = 150;
        public float lucidity = 5f;

        Vector3 _base;

        public override string Prompt => "Recoger";

        void Start()
        {
            _base = transform.position;
            if (GameSession.Instance != null && GameSession.Instance.HasFlag(relicId)) gameObject.SetActive(false);
        }

        void Update()
        {
            transform.position = _base + Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.12f);
            transform.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
        }

        public override void Interact(PlayerController player)
        {
            var s = GameSession.Instance;
            if (s != null)
            {
                s.SetFlag(relicId);
                s.AddEchoes(echoes);
                s.AddLucidity(lucidity);
                s.Save();
            }
            AudioService.Play(Sfx.Pickup);
            HUDMessages.ShowItem(displayName, lore);
            gameObject.SetActive(false);
        }
    }
}
