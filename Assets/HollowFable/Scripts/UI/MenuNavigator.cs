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

        float _hRepeatAt;
        int _hLastDir;

        /// <summary>Izquierda/derecha con repetición: -1, 0 o 1 (para ajustar valores).</summary>
        public int TickHorizontal()
        {
            float x = InputRouter.Navigate.ReadValue<Vector2>().x;
            int dir = x > 0.5f ? 1 : (x < -0.5f ? -1 : 0);
            int result = 0;
            if (dir != 0 && dir != _hLastDir) { result = dir; _hRepeatAt = Time.unscaledTime + 0.4f; }
            else if (dir != 0 && Time.unscaledTime >= _hRepeatAt) { result = dir; _hRepeatAt = Time.unscaledTime + 0.12f; }
            _hLastDir = dir;
            return result;
        }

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
