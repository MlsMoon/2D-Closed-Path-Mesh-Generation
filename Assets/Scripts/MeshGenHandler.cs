using System.Collections.Generic;
using Systems.DomainPaintSystem;
using UnityEngine;

namespace ClosedPathMeshGeneration.UI
{
    public class MeshGenHandler
    {
        private readonly Transform meshParent;
        private readonly DomainMeshVisualSettings visualSettings;
        private GameObject currentMeshObject;

        public MeshGenHandler(Transform meshParent, DomainMeshVisualSettings visualSettings)
        {
            this.meshParent = meshParent;
            this.visualSettings = visualSettings;
        }

        public Transform MeshParent => meshParent;

        public void Clear()
        {
            if (currentMeshObject != null)
            {
                Object.Destroy(currentMeshObject);
                currentMeshObject = null;
            }
        }

        public void Generate(IReadOnlyList<Vector2> points)
        {
            if (meshParent == null)
            {
                Debug.LogError("MeshGenHandler.Generate: meshParent is null.");
                return;
            }

            if (points == null || points.Count < 3)
            {
                Debug.LogWarning("MeshGenHandler.Generate: points is null or has < 3 points.");
                return;
            }

            Clear();

            GameObject meshObject = new GameObject("GeneratedMesh");
            meshObject.transform.SetParent(meshParent, false);

            PolygonSpawnUtil.SpawnPolygonsPSLG(meshObject, new List<Vector2>(points));

            var dataContainer = meshObject.GetComponent<DomainMeshDataContainer>();
            if (dataContainer == null || dataContainer.mesh == null)
            {
                Debug.LogWarning("MeshGenHandler.Generate: DomainMeshDataContainer or its mesh is null; mesh effect setup skipped.");
            }
            else
            {
                var effectRenderer = meshObject.GetComponent<DomainMeshEffectRenderer>();
                if (effectRenderer == null)
                {
                    effectRenderer = meshObject.AddComponent<DomainMeshEffectRenderer>();
                }

                effectRenderer.Initialize(dataContainer, visualSettings);
            }

            currentMeshObject = meshObject;
        }
    }
}
