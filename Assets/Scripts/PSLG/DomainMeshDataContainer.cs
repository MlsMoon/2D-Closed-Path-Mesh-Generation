using System.Collections.Generic;
using UnityEngine;

namespace Systems.DomainPaintSystem
{
    public class DomainMeshDataContainer : MonoBehaviour
    {
        public  Mesh mesh { get; private set; }
        public List<Node> nodes { get; private set; }
        public List<DirectedEdge> directedEdges { get; private set; }
        public List<Vector3> faceVertices { get; private set; }
        public List<int> faceTriangles { get; private set; }
        public List<Vector4> edges { get; private set; }
        public List<List<Vector2>> pathData { get; private set; }

        public void SetData(
            Mesh meshIn,
            List<Node> nodesIn,
            List<DirectedEdge> directedEdgesIn,
            List<Vector3> faceVerticesIn,
            List<int> faceTrianglesIn,
            List<Vector4> edgesIn,
            List<List<Vector2>> pathDataIn)
        {
            mesh = meshIn;
            nodes = nodesIn;
            directedEdges = directedEdgesIn;
            faceVertices = faceVerticesIn;
            faceTriangles = faceTrianglesIn;
            edges = edgesIn;
            pathData = pathDataIn;
        }
    }
}
