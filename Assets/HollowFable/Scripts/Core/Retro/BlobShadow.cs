using UnityEngine;

namespace HollowFable.Core.Retro
{
    /// <summary>Sombra circular proyectada al suelo, como en N64 (sin shadow maps).</summary>
    public sealed class BlobShadow : MonoBehaviour
    {
        public Material material;
        public float radius = 0.55f;
        public float maxHeight = 6f;

        Transform _quad;

        void Start()
        {
            var go = new GameObject("BlobShadow");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _quad = go.transform;
        }

        void LateUpdate()
        {
            if (_quad == null) return;
            Vector3 origin = transform.position + Vector3.up * 0.3f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, maxHeight, ~0, QueryTriggerInteraction.Ignore))
            {
                _quad.gameObject.SetActive(true);
                _quad.position = hit.point + hit.normal * 0.02f;
                _quad.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
                float k = 1f - Mathf.Clamp01((hit.distance - 0.3f) / maxHeight);
                _quad.localScale = Vector3.one * radius * 2f * Mathf.Lerp(0.5f, 1f, k);
            }
            else
            {
                _quad.gameObject.SetActive(false);
            }
        }

        static Mesh _mesh;

        static Mesh QuadMesh()
        {
            if (_mesh != null) return _mesh;
            _mesh = new Mesh { name = "HF_BlobQuad" };
            _mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f),
            };
            _mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            _mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
            return _mesh;
        }
    }
}
