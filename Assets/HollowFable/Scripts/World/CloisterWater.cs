using HollowFable.Fables;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Agua somera del Claustro Inundado (C02): completamente inmóvil antes de concluir el oficio
    /// y con flujo UV lento y suave tras tocar la última campanada (C_RITE_DONE).
    /// </summary>
    public sealed class CloisterWater : MonoBehaviour
    {
        public Renderer waterRenderer;
        public Vector2 tiling = new Vector2(3.5f, 4.5f);
        public Vector2 flowVelocity = new Vector2(0.015f, -0.042f);

        MaterialPropertyBlock _mpb;
        Vector2 _offset;

        void Update()
        {
            if (waterRenderer == null) return;
            if (FableProgressionService.Flag("C_RITE_DONE"))
            {
                _offset += flowVelocity * Time.deltaTime;
                _offset.x = Mathf.Repeat(_offset.x, 1f);
                _offset.y = Mathf.Repeat(_offset.y, 1f);
            }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            waterRenderer.GetPropertyBlock(_mpb);
            _mpb.SetVector("_BaseMap_ST", new Vector4(tiling.x, tiling.y, _offset.x, _offset.y));
            waterRenderer.SetPropertyBlock(_mpb);
        }
    }
}
