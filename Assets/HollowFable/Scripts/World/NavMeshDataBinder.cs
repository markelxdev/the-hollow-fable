using UnityEngine;
using UnityEngine.AI;

namespace HollowFable.World
{
    /// <summary>
    /// Vincula un NavMeshData horneado en el constructor a la escena activa en tiempo de ejecución.
    /// </summary>
    public sealed class NavMeshDataBinder : MonoBehaviour
    {
        public NavMeshData navMeshData;
        NavMeshDataInstance _instance;

        void OnEnable()
        {
            if (navMeshData != null)
                _instance = NavMesh.AddNavMeshData(navMeshData, transform.position, transform.rotation);
        }

        void OnDisable()
        {
            if (_instance.valid)
                _instance.Remove();
        }
    }
}
