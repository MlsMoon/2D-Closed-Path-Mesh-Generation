using System.Collections.Generic;
using Systems.DomainPaintSystem;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosedPathMeshGeneration.UI
{
    [DisallowMultipleComponent]
    public class DomainMeshEffectRenderer : MonoBehaviour
    {
        private const string DomainShaderName = "LyShader/MetroTD/DomainEffect";
        private static readonly int PolyBufferId = Shader.PropertyToID("_PolyBuffer");
        private static readonly int PolyCountId = Shader.PropertyToID("_PolyCount");

        private readonly List<GameObject> spawnedParticles = new List<GameObject>();

        private ComputeBuffer polyBuffer;
        private Material runtimeFallbackMaterial;
        private MaterialPropertyBlock propertyBlock;
        private MeshRenderer meshRenderer;

        public void Initialize(DomainMeshDataContainer dataContainer, DomainMeshVisualSettings visualSettings)
        {
            if (dataContainer == null || dataContainer.mesh == null)
            {
                Debug.LogWarning("DomainMeshEffectRenderer.Initialize: mesh data is missing.");
                return;
            }

            EnsureRenderer(dataContainer.mesh, visualSettings);
            BindPolygonBuffer(dataContainer.pathData);
            SpawnEdgeParticles(dataContainer.edges, visualSettings);
        }

        private void EnsureRenderer(Mesh mesh, DomainMeshVisualSettings visualSettings)
        {
            var meshFilter = GetComponent<MeshFilter>();
            if (meshFilter == null)
            {
                meshFilter = gameObject.AddComponent<MeshFilter>();
            }
            meshFilter.sharedMesh = mesh;

            meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer == null)
            {
                meshRenderer = gameObject.AddComponent<MeshRenderer>();
            }
            meshRenderer.sharedMaterial = ResolveMaterial(visualSettings);

            var sortingGroup = GetComponent<SortingGroup>();
            if (sortingGroup == null)
            {
                sortingGroup = gameObject.AddComponent<SortingGroup>();
            }
            sortingGroup.sortingOrder = visualSettings != null ? visualSettings.sortingOrder : 0;
        }

        private Material ResolveMaterial(DomainMeshVisualSettings visualSettings)
        {
            if (visualSettings != null && visualSettings.domainEffectMaterial != null)
            {
                return visualSettings.domainEffectMaterial;
            }

            if (runtimeFallbackMaterial != null)
            {
                return runtimeFallbackMaterial;
            }

            Shader shader = Shader.Find(DomainShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"DomainMeshEffectRenderer: cannot find shader '{DomainShaderName}'.");
                return null;
            }

            runtimeFallbackMaterial = new Material(shader)
            {
                name = "Runtime_DomainEffect"
            };
            return runtimeFallbackMaterial;
        }

        private void BindPolygonBuffer(List<List<Vector2>> pathData)
        {
            ReleaseBuffer();

            if (meshRenderer == null || pathData == null || pathData.Count == 0)
            {
                return;
            }

            int edgeCount = 0;
            for (int i = 0; i < pathData.Count; i++)
            {
                edgeCount += pathData[i].Count;
            }

            if (edgeCount <= 0)
            {
                return;
            }

            var bufferData = new List<Vector4>(edgeCount);
            for (int pathIndex = 0; pathIndex < pathData.Count; pathIndex++)
            {
                List<Vector2> path = pathData[pathIndex];
                for (int i = 0; i < path.Count; i++)
                {
                    Vector2 start = path[i];
                    Vector2 end = i == path.Count - 1 ? path[0] : path[i + 1];
                    bufferData.Add(new Vector4(start.x, start.y, end.x, end.y));
                }
            }

            polyBuffer = new ComputeBuffer(edgeCount, sizeof(float) * 4);
            polyBuffer.SetData(bufferData);

            propertyBlock ??= new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetBuffer(PolyBufferId, polyBuffer);
            propertyBlock.SetInt(PolyCountId, edgeCount);
            meshRenderer.SetPropertyBlock(propertyBlock);
        }

        private void SpawnEdgeParticles(List<Vector4> edges, DomainMeshVisualSettings visualSettings)
        {
            ClearParticles();

            if (visualSettings == null
                || !visualSettings.enableEdgeParticles
                || visualSettings.edgeParticlePrefab == null
                || edges == null)
            {
                return;
            }

            for (int i = 0; i < edges.Count; i++)
            {
                Vector4 edge = edges[i];
                Vector2 start = new Vector2(edge.x, edge.y);
                Vector2 end = new Vector2(edge.z, edge.w);

                GameObject particleObject = Object.Instantiate(visualSettings.edgeParticlePrefab, transform);
                particleObject.transform.localPosition = (start + end) * 0.5f;

                Vector2 direction = end - start;
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                particleObject.transform.localRotation = Quaternion.Euler(0f, 0f, angle);

                if (!particleObject.TryGetComponent(out ParticleSystem particleSystem))
                {
                    Debug.LogWarning("DomainMeshEffectRenderer: edge particle prefab has no ParticleSystem component.");
                    Object.Destroy(particleObject);
                    continue;
                }

                var shape = particleSystem.shape;
                shape.radius = direction.magnitude * 0.5f;

                var main = particleSystem.main;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    visualSettings.edgeParticleStartColor1,
                    visualSettings.edgeParticleStartColor2);

                if (visualSettings.edgeParticleMaterial != null)
                {
                    var particleRenderer = particleObject.GetComponent<Renderer>();
                    if (particleRenderer != null)
                    {
                        particleRenderer.sharedMaterial = visualSettings.edgeParticleMaterial;
                    }
                }

                spawnedParticles.Add(particleObject);
            }
        }

        private void ClearParticles()
        {
            for (int i = 0; i < spawnedParticles.Count; i++)
            {
                if (spawnedParticles[i] != null)
                {
                    Object.Destroy(spawnedParticles[i]);
                }
            }
            spawnedParticles.Clear();
        }

        private void ReleaseBuffer()
        {
            if (polyBuffer != null)
            {
                polyBuffer.Release();
                polyBuffer = null;
            }
        }

        private void OnDestroy()
        {
            ClearParticles();
            ReleaseBuffer();

            if (runtimeFallbackMaterial != null)
            {
                Destroy(runtimeFallbackMaterial);
                runtimeFallbackMaterial = null;
            }
        }
    }
}
