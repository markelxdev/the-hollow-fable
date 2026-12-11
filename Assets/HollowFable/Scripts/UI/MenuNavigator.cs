using HollowFable.Core;
using HollowFable.Input;
using UnityEngine;

namespace HollowFable.UI
{
    /// <summary>Navegación vertical de menús con repetición (stick, cruceta, flechas, WASD).</summary>
    public sealed class MenuNavigator
    {
        public int Index;
        float _repeatAt;
        int _lastDir;

        /// <summary>Actualiza el índice; devuelve true si cambió.</summary>
        public bool Tick(int count)
        {
            if (count <= 0) return false;
            float y = InputRouter.Navigate.ReadValue<Vector2>().y;
            int dir = y > 0.5f ? -1 : (y < -0.5f ? 1 : 0);
            bool move = false;
            if (dir != 0 && dir != _lastDir) { move = true; _repeatAt = Time.unscaledTime + 0.4f; }
            else if (dir != 0 && Time.unscaledTime >= _repeatAt) { move = true; _repeatAt = Time.unscaledTime + 0.12f; }
            _lastDir = dir;
            if (!move) return false;
            Index = (Index + dir + count) % count;
            AudioService.Play(Sfx.UIMove, null, 0.6f, 0f);
            return true;
        }
    }
}
