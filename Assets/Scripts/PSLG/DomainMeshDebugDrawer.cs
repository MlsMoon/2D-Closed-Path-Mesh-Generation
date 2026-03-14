using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Systems.DomainPaintSystem
{
    [RequireComponent(typeof(DomainMeshDataContainer))]
    public class DomainMeshDebugDrawer : MonoBehaviour
    {
        public DomainMeshDataContainer dataContainer
        {
            get
            {
                if (_dataContainer == null)
                    _dataContainer = GetComponent<DomainMeshDataContainer>();
                return _dataContainer;
            }
        }

        private DomainMeshDataContainer _dataContainer;

        [Header("Debug Switches")] public bool drawNodes = false;
        public bool drawNodeLabels = false;
        public bool drawEdges = false;
        public bool drawEdgeLabels = false;
        public bool drawFaces = false;

        [Header("Style")] public float nodeSize = 0.06f;
        public float edgeThickness = 3f;
        public Vector3 labelOffset = new Vector3(0.05f, 0.05f, 0);
        public float edgeLabelSideOffset = 0.6f; // 法线方向偏移（左右分开）
        public float edgeLabelVerticalOffset = 0.42f; // 世界Y方向偏移（上下分层）

        [Header("Debug Face Options")] public float faceAlpha = 0.25f; // 填充透明度

        private void OnDrawGizmos()
        {
#if UNITY_EDITOR
            if (dataContainer == null) return;
            
            List<Node> nodes = dataContainer.nodes;
            List<DirectedEdge> edges = dataContainer.directedEdges;
            List<Vector3> faceVertices = dataContainer.faceVertices;
            List<int> faceTriangles = dataContainer.faceTriangles;
            
            if ( nodes == null || edges == null) return;

            // ===========================
            // Draw Nodes
            // ===========================
            if (drawNodes)
            {
                Gizmos.color = Color.yellow;
                for (int i = 0; i < nodes.Count; i++)
                {
                    Gizmos.DrawSphere(nodes[i].pos, nodeSize);
                }
            }


            // Node Labels
            if (drawNodeLabels)
            {
                Handles.color = Color.white;
                for (int i = 0; i < nodes.Count; i++)
                {
                    Vector3 pos = nodes[i].pos;
                    Handles.Label(pos + labelOffset,
                        $"Node {i}\n({pos.x:F2}, {pos.y:F2})");
                }
            }


            // ===========================
            // Draw Edges (thick lines)
            // ===========================
            if (drawEdges)
            {
                Handles.color = Color.cyan;

                foreach (var e in edges)
                {
                    Vector3 A = nodes[e.from].pos;
                    Vector3 B = nodes[e.to].pos;

                    // 绘制粗线
                    Handles.DrawAAPolyLine(edgeThickness, A, B);
                }
            }

            // Edge Labels (include angle and from→to)
            if (drawEdgeLabels && nodes != null && edges != null)
            {
                Handles.color = Color.green;

                for (int i = 0; i < edges.Count; i++)
                {
                    var e = edges[i];

                    Vector3 A = nodes[e.from].pos;
                    Vector3 B = nodes[e.to].pos;

                    Vector3 mid = (A + B) * 0.5f;

                    // edge 方向和法线
                    Vector3 dir = (B - A).normalized;
                    Vector3 normal = new Vector3(-dir.y, dir.x, 0);

                    float angleDeg = e.angle * Mathf.Rad2Deg;

                    // 用角度决定 label 在“法线的哪一侧”
                    // angleDeg >= 0 认为是“左侧”，<0 是“右侧”（只是约定）
                    float sideSign = (angleDeg >= 0f) ? 1f : -1f;

                    // 法线方向偏移（左右）
                    Vector3 sideOffset = normal * sideSign * edgeLabelSideOffset;

                    // 垂直方向偏移（世界Y），给多条边分层
                    // -1, 0, +1 循环
                    int rowIndex = (i % 3) - 1;
                    Vector3 verticalOffset = Vector3.up * (rowIndex * edgeLabelVerticalOffset);

                    Vector3 finalPos = mid + sideOffset + verticalOffset;

                    Handles.Label(finalPos,
                        $"Edge {i}\n{e.from} → {e.to}\nθ:{angleDeg:F1}°");
                }
            }

            if (drawFaces && faceVertices != null && faceTriangles != null)
            {
                for (int i = 0; i < faceTriangles.Count; i += 3)
                {
                    int i0 = faceTriangles[i];
                    int i1 = faceTriangles[i + 1];
                    int i2 = faceTriangles[i + 2];

                    if (i0 >= faceVertices.Count ||
                        i1 >= faceVertices.Count ||
                        i2 >= faceVertices.Count)
                        continue;

                    Vector3 v0 = new Vector3(faceVertices[i0].x, faceVertices[i0].y, faceVertices[i0].z);
                    Vector3 v1 = new Vector3(faceVertices[i1].x, faceVertices[i1].y, faceVertices[i1].z);
                    Vector3 v2 = new Vector3(faceVertices[i2].x, faceVertices[i2].y, faceVertices[i2].z);

                    // 填充颜色
                    Color col = Color.HSVToRGB((i * 0.15f) % 1f, 0.6f, 1f);
                    col.a = faceAlpha;
                    Handles.color = col;

                    // 填充三角形
                    Handles.DrawAAConvexPolygon(new Vector3[] { v0, v1, v2 });

                    // 画三角的 outline
                    Handles.color = Color.red;
                    Handles.DrawAAPolyLine(2f, v0, v1);
                    Handles.DrawAAPolyLine(2f, v1, v2);
                    Handles.DrawAAPolyLine(2f, v2, v0);
                }
            }
#endif
        }
    }
}
