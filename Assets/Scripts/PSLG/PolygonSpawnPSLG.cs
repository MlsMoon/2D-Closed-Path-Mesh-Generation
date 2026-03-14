using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Systems.DomainPaintSystem
{
    public struct EdgeIntersection
    {
        public int edgeA; // edgeA = i → i+1
        public int edgeB; // edgeB = j → j+1
        public Vector2 point; // intersection
        public float tA; // intersection param on edge A (0~1)
        public float tB; // intersection param on edge B (0~1)
    }

    public struct EdgeSegment
    {
        public Vector2 from;
        public Vector2 to;
        public int originalEdge; // 来自哪条边 i→i+1
    }

    public class Node
    {
        public Vector2 pos;
        public List<int> outEdges = new List<int>();
    }

    public class DirectedEdge
    {
        public int from;
        public int to;
        public float angle; // atan2(to - from)
        public bool used = false;
    }

    public struct EdgeKey2
    {
        public Vector2 a;
        public Vector2 b;

        public EdgeKey2(Vector2 p1, Vector2 p2)
        {
            // Canonical ordering（较小的点放前面）
            if (p1.x < p2.x || (Mathf.Approximately(p1.x, p2.x) && p1.y <= p2.y))
            {
                a = p1;
                b = p2;
            }
            else
            {
                a = p2;
                b = p1;
            }
        }

        public static List<Vector4> ConvertEdgeKeySetToVec4List(HashSet<EdgeKey2> edgeSet)
        {
            List<Vector4> result = new List<Vector4>(edgeSet.Count);

            foreach (var e in edgeSet)
            {
                result.Add(new Vector4(e.a.x, e.a.y, e.b.x, e.b.y));
            }

            return result;
        }
    }

    public class EdgeKeyComparer : IEqualityComparer<EdgeKey2>
    {
        const float EPS = 1e-5f;

        public bool Equals(EdgeKey2 e1, EdgeKey2 e2)
        {
            return NearlyEqual(e1.a, e2.a) && NearlyEqual(e1.b, e2.b);
        }

        public int GetHashCode(EdgeKey2 e)
        {
            // 用 rounded hash，避免浮点差异导致 HashSet 无法匹配
            int ha = HashVec(e.a);
            int hb = HashVec(e.b);
            return ha ^ (hb << 1);
        }

        private bool NearlyEqual(Vector2 a, Vector2 b)
        {
            return Mathf.Abs(a.x - b.x) < EPS &&
                   Mathf.Abs(a.y - b.y) < EPS;
        }

        private int HashVec(Vector2 v)
        {
            int x = Mathf.RoundToInt(v.x / EPS);
            int y = Mathf.RoundToInt(v.y / EPS);
            return x * 73856093 ^ y * 19349663;
        }
    }

    public static class DomainMeshGenerator
    {
        public static Mesh GenerateMesh(
            List<Vector2> pts, out List<Node> nodesOut,
            out List<DirectedEdge> directedEdgesOut,
            out List<Vector3> vertsOut,
            out List<int> trisOut,
            out List<Vector4> edgesOut,
            out List<List<Vector2>> pathDataOut)
        {
            List<Node> nodes = new List<Node>();
            List<DirectedEdge> edges = new List<DirectedEdge>();
            Dictionary<Vector2, int> nodeMap = new Dictionary<Vector2, int>();
            List<List<Vector2>> polygonCollider2DPathData = new List<List<Vector2>>();

            Mesh mesh = new Mesh();
            mesh.name = "DomainMesh_PSLG";

            List<EdgeIntersection> inters = FindAllIntersections(pts);
            List<EdgeSegment> edgeSegments = SplitEdgesByIntersections(pts, inters);

            // 过滤无效线段
            edgeSegments.RemoveAll(seg => Vector2.Distance(seg.from, seg.to) < 1e-6f);

            foreach (var seg in edgeSegments)
            {
                int idA = GetOrCreateNode(seg.from, nodeMap, nodes);
                int idB = GetOrCreateNode(seg.to, nodeMap, nodes);
            }

            HashSet<EdgeKey2> uniqueEdges = new HashSet<EdgeKey2>(new EdgeKeyComparer());
            foreach (var seg in edgeSegments)
            {
                int A = nodeMap[seg.from];
                int B = nodeMap[seg.to];

                CreateEdge(A, B, nodes, edges);
                CreateEdge(B, A, nodes, edges);

                // 在遍历的同时，保存一份非有向边的数据，给pixel shader使用
                uniqueEdges.Add(new EdgeKey2(seg.from, seg.to));
            }

            edgesOut = EdgeKey2.ConvertEdgeKeySetToVec4List(uniqueEdges);
            SortEdges(edgesOut, false);

            // 排除死路
            PruneDeadEnds(nodes, edges);
            // 对每个节点的出边按角度排序
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].outEdges.Sort((e1, e2) =>
                    edges[e1].angle.CompareTo(edges[e2].angle));
            }

            List<List<Vector2>> faces = ExtractFaces(nodes, edges);

            List<List<Vector2>> orderedFaces = faces.OrderBy(f => PolygonArea(f)).ToList();
            orderedFaces.RemoveAt(orderedFaces.Count - 1); // remove biggest

            // deubg输出这个面的点
            // Debug.LogWarning("Debug当前最大的面（保留）: ");
            // for (int i = 0; i < biggestFace.Count; i++)
            // {
            //     // Debug.Log($"当前face点: {i}，当前face点坐标: {biggestFace[i]}");
            // }

            // Debug.Log("当前faces数量: " + orderedFaces.Count);

            // -- 构建最终的mesh
            Dictionary<Vector2, int> globalVertexMap = new Dictionary<Vector2, int>();
            List<Vector3> finalVerts = new List<Vector3>();
            List<int> finalTris = new List<int>();

            for (int faceIndex = 0; faceIndex < orderedFaces.Count; faceIndex++)
            {
                var face = orderedFaces[faceIndex];
                if (face.Count < 3)
                    continue;

                // 如果该face内的顶点完全属于另一个face的子集，直接忽略
                /*
                 * tips:
                 * 如果需要镂空的效果，可以取消这个判断
                 * (但需要把最后一个桥接洞的函数实现一下，否则效果对不上)
                 * 因为PolygonCollider2D SetPath的时候,
                 * 如果你给一个外圈的同时再给一内圈，内圈就自动被干掉了
                 * 原因未知，大概需要阅读源码才能知道了
                 */
                if (IsFaceSubsetOfAnother(face, orderedFaces))
                    continue;

                // Debug.Log($"开始处理face是否有hole: {faceIndex}");
                // 对face里的所有点用PSLG算法分割，从而判断是否有hole
                BuildPSLGFromFace(face, out var faceNodes, out var faceEdges);
                // 优先从 degree>2 的节点开始遍历 PSLG
                List<int> startEdges = new List<int>();


                for (int i = 0; i < faceNodes.Count; i++)
                {
                    int deg = faceNodes[i].outEdges.Count;
                    // Debug.Log($"当前face节点: {faceNodes[i].pos}，当前face节点出边数量: {deg}");
                    if (deg != 2)
                    {
                        foreach (var e in faceNodes[i].outEdges)
                        {
                            if (EdgePointsInside(e, faceNodes, faceEdges, face))
                            {
                                startEdges.Add(e);
                            }
                        }
                    }
                }

                for (int i = 0; i < faceNodes.Count; i++)
                {
                    int deg = faceNodes[i].outEdges.Count;
                    if (deg != 2)
                    {
                        foreach (var e in faceNodes[i].outEdges)
                        {
                            if (!EdgePointsInside(e, faceNodes, faceEdges, face))
                            {
                                startEdges.Add(e);
                            }
                        }
                    }
                }

                for (int i = 0; i < faceNodes.Count; i++)
                {
                    int deg = faceNodes[i].outEdges.Count;
                    if (deg == 2)
                    {
                        foreach (var e in faceNodes[i].outEdges)
                        {
                            startEdges.Add(e);
                        }
                    }
                }

                // string s = "startEdges list content: ";
                // for (int i = 0; i < startEdges.Count; i++)
                // {
                //     s += $" from: {nodes[edges[startEdges[i]].from]} to: {nodes[edges[startEdges[i]].to]}, ";
                // }

                // Debug.Log(s);

                var contours = DetectContoursFromStartEdges(faceNodes, faceEdges, startEdges);


                // 检查是否有hole
                if (IsFaceHasHole(contours, out var outerLoops, out var innerLoops))
                {
                    for (int i = 0; i < innerLoops.Count; i++)
                    {
                        SeparateSharedVertices(outerLoops, innerLoops[i]);
                    }

                    // Debug.LogWarning($"当前face: {faceIndex}，有hole");
                    // string outerLoopsStr = " outer 有顶点：";
                    // for (int i = 0; i < outerLoops.Count; i++)
                    // {
                    //     outerLoopsStr += $" {outerLoops[i]} ,";
                    // }

                    // Debug.Log(outerLoopsStr);

                    for (int i = 0; i < innerLoops.Count; i++)
                    {
                        // string innerLoopsStr = " inner 有顶点：";
                        // foreach (var p in innerLoops[i])
                        // {
                        //     innerLoopsStr += $" {p}, ";
                        // }

                        // Debug.Log(innerLoopsStr);
                    }

                    // if (innerLoops.Count > 1)
                    // {
                    //     Debug.LogWarning("未实现多hole桥接");
                    //     continue;
                    // }

                    // var bridgedList = MergeOuterAndHole(outerLoops, innerLoops[0]);
                    //
                    // string bridgedListStr = "bridgedList有顶点：";
                    // foreach (var p in bridgedList)
                    // {
                    //     bridgedListStr += $" {p}, ";
                    // }

                    // Debug.Log(outerLoops);

                    List<int> mergedGlobalIds = new List<int>();
                    List<Vector2> pathDataProcessed = new List<Vector2>();

                    foreach (var p in outerLoops)
                    {
                        if (!globalVertexMap.TryGetValue(p, out int vid))
                        {
                            vid = finalVerts.Count;
                            globalVertexMap[p] = vid;
                            finalVerts.Add(new Vector3(p.x, p.y, 0));
                        }

                        pathDataProcessed.Add(new Vector2(p.x, p.y));
                        mergedGlobalIds.Add(vid);
                    }

                    polygonCollider2DPathData.Add(pathDataProcessed);

                    List<int> localTrisWithHole = TriangulatePolygon(outerLoops);

                    // 6. 映射 local tris → finalTris（global index）
                    for (int t = 0; t < localTrisWithHole.Count; t += 3)
                    {
                        int i0 = mergedGlobalIds[localTrisWithHole[t]];
                        int i1 = mergedGlobalIds[localTrisWithHole[t + 1]];
                        int i2 = mergedGlobalIds[localTrisWithHole[t + 2]];

                        finalTris.Add(i0);
                        finalTris.Add(i2);
                        finalTris.Add(i1);
                    }

                    continue;
                }

                // PSLG 算法分出来的面的顶点一定是按顺序排列的 因此不必再进行排序

                // var orderedFace = SortPolygonGreedy(face);

                // Debug.Log($"当前face: {faceIndex}，当前face点数: {orderedFace.Count}");
                // for (int i = 0; i < orderedFace.Count; i++)
                // {
                //     Debug.Log($"当前face点: {i}，当前face点坐标: {orderedFace[i]}");
                // }

                // --- 为三角化准备索引映射 ---
                List<int> faceVertIndices = new List<int>();
                List<Vector2> pathData = new List<Vector2>();

                foreach (var p in face)
                {
                    if (!globalVertexMap.TryGetValue(p, out int vid))
                    {
                        vid = finalVerts.Count;
                        globalVertexMap[p] = vid;
                        finalVerts.Add(new Vector3(p.x, p.y, 0));
                    }

                    pathData.Add(new Vector2(p.x, p.y));
                    faceVertIndices.Add(vid);
                }

                polygonCollider2DPathData.Add(pathData);

                // --- 把 face 的局部点列表传给 Triangulator ---
                // 这里需构建“局部 polygon”用于三角化
                // 三角化本地 polygon
                List<int> localTris = TriangulatePolygon(face);

                // --- Step 3：把 faceTrisLocal 映射为 global vertex index ---
                for (int t = 0; t < localTris.Count; t += 3)
                {
                    int i0 = faceVertIndices[localTris[t]];
                    int i1 = faceVertIndices[localTris[t + 1]];
                    int i2 = faceVertIndices[localTris[t + 2]];

                    // 翻转三角形顺序
                    finalTris.Add(i0);
                    finalTris.Add(i2);
                    finalTris.Add(i1);
                }
            }

            mesh.Clear();
            mesh.SetVertices(finalVerts);
            mesh.SetTriangles(finalTris, 0);

            // 暂时不考虑uv
            // 重新计算法线（Z 朝相机）
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.Optimize();

            vertsOut = finalVerts;
            trisOut = finalTris;
            nodesOut = nodes;
            directedEdgesOut = edges;
            pathDataOut = polygonCollider2DPathData;
            return mesh;
        }

        private static List<EdgeIntersection> FindAllIntersections(List<Vector2> pts)
        {
            int n = pts.Count;
            List<EdgeIntersection> results = new List<EdgeIntersection>();

            int edgeCount = n; // 闭合：有 n 条边：0→1, 1→2, ..., n-2→n-1, n-1→0

            for (int ei = 0; ei < edgeCount; ei++)
            {
                int i0 = ei;
                int i1 = (ei + 1) % n;
                Vector2 a1 = pts[i0];
                Vector2 a2 = pts[i1];

                for (int ej = ei + 1; ej < edgeCount; ej++)
                {
                    int j0 = ej;
                    int j1 = (ej + 1) % n;

                    // 跳过相邻边（包括首尾）
                    if (i0 == j0 || i0 == j1 || i1 == j0 || i1 == j1)
                        continue;

                    Vector2 b1 = pts[j0];
                    Vector2 b2 = pts[j1];

                    if (LineSegmentIntersection(a1, a2, b1, b2,
                            out Vector2 p, out float tA, out float tB))
                    {
                        results.Add(new EdgeIntersection
                        {
                            edgeA = ei,
                            edgeB = ej,
                            point = p,
                            tA = tA,
                            tB = tB
                        });
                    }
                }
            }

            return results;
        }

        private static bool LineSegmentIntersection(
            Vector2 p1, Vector2 p2,
            Vector2 p3, Vector2 p4,
            out Vector2 intersection,
            out float t1,
            out float t2)
        {
            intersection = Vector2.zero;
            t1 = t2 = 0f;

            Vector2 s1 = p2 - p1;
            Vector2 s2 = p4 - p3;

            float denom = (-s2.x * s1.y + s1.x * s2.y);
            if (Mathf.Abs(denom) < 1e-6f)
                return false; // 平行或重叠，不算交点

            float s = (-s1.y * (p1.x - p3.x) + s1.x * (p1.y - p3.y)) / denom;
            float t = (s2.x * (p1.y - p3.y) - s2.y * (p1.x - p3.x)) / denom;

            if (t >= 0 && t <= 1 && s >= 0 && s <= 1)
            {
                intersection = p1 + (t * s1);
                t1 = t;
                t2 = s;
                return true;
            }

            return false;
        }

        private static List<EdgeSegment> SplitEdgesByIntersections(
            List<Vector2> pts,
            List<EdgeIntersection> inters)
        {
            int n = pts.Count;
            int edgeCount = n; // 闭合多边形：同样是 n 条边

            List<EdgeSegment> segments = new List<EdgeSegment>();
            Dictionary<int, List<(float t, Vector2 p)>> edgeMap = new();

            for (int ei = 0; ei < edgeCount; ei++)
                edgeMap[ei] = new List<(float, Vector2)>();

            // 把交点挂回各自边上
            foreach (var it in inters)
            {
                edgeMap[it.edgeA].Add((it.tA, it.point));
                edgeMap[it.edgeB].Add((it.tB, it.point));
            }

            // 遍历每条边 ei: i0 → i1
            for (int ei = 0; ei < edgeCount; ei++)
            {
                int i0 = ei;
                int i1 = (ei + 1) % n;

                Vector2 start = pts[i0];
                Vector2 end = pts[i1];

                var list = edgeMap[ei];
                list.Sort((a, b) => a.t.CompareTo(b.t));

                Vector2 prev = start;

                for (int k = 0; k < list.Count; k++)
                {
                    segments.Add(new EdgeSegment
                    {
                        from = prev,
                        to = list[k].p,
                        originalEdge = ei
                    });
                    prev = list[k].p;
                }

                // 收尾到 end（包括最后一段，可能是没有交点的整段）
                segments.Add(new EdgeSegment
                {
                    from = prev,
                    to = end,
                    originalEdge = ei
                });
            }

            return segments;
        }

        private static int GetOrCreateNode(Vector2 p, Dictionary<Vector2, int> nodeMap, List<Node> nodes)
        {
            if (nodeMap.TryGetValue(p, out int id))
                return id;

            id = nodes.Count;
            nodeMap[p] = id;

            nodes.Add(new Node { pos = p });
            return id;
        }

        private static void CreateEdge(int from, int to, List<Node> nodes, List<DirectedEdge> edges)
        {
            foreach (int eid in nodes[from].outEdges)
            {
                if (edges[eid].to == to)
                {
                    // duplicate edge detected
                    return;
                }
            }

            float angle = Mathf.Atan2(
                nodes[to].pos.y - nodes[from].pos.y,
                nodes[to].pos.x - nodes[from].pos.x);

            int edgeId = edges.Count;
            edges.Add(new DirectedEdge
            {
                from = from,
                to = to,
                angle = angle,
                used = false
            });

            nodes[from].outEdges.Add(edgeId);
        }

        private static List<List<Vector2>> ExtractFaces(List<Node> nodes, List<DirectedEdge> edges)
        {
            // Debug.Log("Extracting faces...");
            List<List<Vector2>> faces = new List<List<Vector2>>();

            // 重置 used 状态（防止多次调用）
            for (int i = 0; i < edges.Count; i++)
                edges[i].used = false;

            // 遍历所有 DirectedEdge
            for (int e = 0; e < edges.Count; e++)
            {
                if (edges[e].used)
                {
                    // Debug.LogWarning("Edge " + e + " already used! 跳过");
                    continue;
                }

                // Debug.Log($"当前遍历的边是 {e}");

                if (!EdgeCanFormFace(edges[e], nodes))
                {
                    // Debug.LogWarning("Edge " + e + " can't form face! 跳过");
                    continue; // 跳过无效边
                }

                List<Vector2> face = WalkFaceFrom(e, nodes, edges);

                if (face.Count >= 3 && PolygonArea(face) > 0.000001f)
                {
                    faces.Add(face);
                }
            }

            return faces;
        }

        private static List<Vector2> WalkFaceFrom(int startEdgeId, List<Node> nodes, List<DirectedEdge> edges)
        {
            // Debug.Log("Walking face from edge " + startEdgeId);
            List<Vector2> face = new List<Vector2>();

            int curEdge = startEdgeId;
            // Debug.Log("Walking edge start, startEdgeId = " + curEdge);

            int safe = 0;

            while (true)
            {
                if (safe++ > 49)
                {
                    Debug.LogWarning("Face walking infinite loop detected!");
                    // Debug.LogError("Face walking infinite loop detected!");
                    break;
                }

                var e = edges[curEdge];
                edges[curEdge].used = true;

                // 添加当前边的 from 点
                face.Add(nodes[e.from].pos);

                int nextEdge = NextLeftEdge(curEdge, nodes, edges);

                if (nextEdge == startEdgeId)
                {
                    // 完成闭合
                    // Debug.LogWarning("Walking edge end 闭合, startEdgeId = " + curEdge);
                    break;
                }

                curEdge = nextEdge;
            }

            return face;
        }

        private static int NextLeftEdge(int curEdgeId, List<Node> nodes, List<DirectedEdge> edges)
        {
            // Debug.Log("Start NextLeftEdge, Walking left edge from edge " + curEdgeId);
            var e = edges[curEdgeId];
            int A = e.from;
            int B = e.to;

            // 如果 B 是死节点（只有1条边），没有 face 可以继续
            if (nodes[B].outEdges.Count <= 1)
                return -1; // face-walk 必须终止

            Vector2 dir = nodes[B].pos - nodes[A].pos;

            List<int> outList = nodes[B].outEdges;

            int bestEdge = -1;
            float bestLeft = float.MaxValue; // 最小左转角
            float bestRight = float.MaxValue; // 最小右转（绝对值最小）

            // Phase 1：找左转（角度 > 0）
            // Debug.Log("Phase 1: Find left turn");
            foreach (int eid in outList)
            {
                if (eid == curEdgeId) continue; // 不走自己

                var cand = edges[eid];

                // cand.to 是死节点？跳过
                if (nodes[cand.to].outEdges.Count <= 1)
                    continue;

                Vector2 vec = nodes[cand.to].pos - nodes[B].pos;

                float ang = Vector2.SignedAngle(dir, vec); // (-180~180)
                // Debug.Log("边 " + eid + " 的角度 = " + ang + "");

                if (ang < 0f) // 左边
                {
                    if (ang < bestLeft)
                    {
                        bestLeft = ang;
                        bestEdge = eid;
                    }
                }
            }

            if (bestEdge != -1)
            {
                // Debug.Log("Left turn found, edge = " + bestEdge);
                return bestEdge;
            }


            // Phase 2：没有左转 → 选右侧角度绝对值最小的（最接近直行）
            // Debug.Log("Phase 2: left turn not found, Find right turn");
            foreach (int eid in outList)
            {
                if (eid == curEdgeId) continue;

                var cand = edges[eid];

                if (nodes[cand.to].outEdges.Count <= 1)
                    continue;

                Vector2 vec = nodes[cand.to].pos - nodes[B].pos;

                float ang = Vector2.SignedAngle(dir, vec);

                float absAng = Mathf.Abs(ang);

                if (absAng < bestRight)
                {
                    bestRight = absAng;
                    bestEdge = eid;
                }
            }

            // Debug.Log("no left, return edge = " + bestEdge);
            return bestEdge;
        }

        private static float PolygonArea(List<Vector2> poly, bool absolute = true)
        {
            float sum = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                sum += (a.x * b.y - b.x * a.y);
            }

            if (absolute)
                return Mathf.Abs(sum * 0.5f);
            else
                return sum * 0.5f;
        }

        private static bool EdgeCanFormFace(DirectedEdge e, List<Node> nodes)
        {
            // 如果它的 from 或 to 只有一条边，永远不可能属于面
            if (nodes[e.from].outEdges.Count <= 1) return false;
            if (nodes[e.to].outEdges.Count <= 1) return false;

            return true;
        }

        private static List<int> TriangulatePolygon(List<Vector2> poly)
        {
            int n = poly.Count;
            List<int> result = new List<int>();
            if (n < 3)
            {
                // Debug.LogError("TriangulatePolygon: 点数不足 3");
                return result;
            }

            // 构建索引序列
            List<int> V = new List<int>();
            for (int i = 0; i < n; i++) V.Add(i);

            // 确保逆时针（CCW）
            float area = PolygonArea(poly, false);
            // Debug.Log($"TriangulatePolygon: 初始面积 = {area}");

            if (area < 0)
            {
                V.Reverse();
                // Debug.Log($"TriangulatePolygon: 顺序为 CW，已反转为 CCW");
            }

            // Debug.Log($"TriangulatePolygon: 初始 V 列表 = [{string.Join(",", V)}]");

            int guard = 0;
            while (V.Count > 3)
            {
                guard++;
                if (guard > 49)
                {
                    Debug.LogWarning("TriangulatePolygon: 无法生成三角剖分，点数过多,超过迭代限制");
                    return result;
                }

                bool earFound = false;

                // Debug.Log($"----- Loop #{guard} | 剩余顶点数 = {V.Count} -----");

                for (int i = 0; i < V.Count; i++)
                {
                    int prev = V[(i - 1 + V.Count) % V.Count];
                    int curr = V[i];
                    int next = V[(i + 1) % V.Count];

                    Vector2 pPrev = poly[prev];
                    Vector2 pCurr = poly[curr];
                    Vector2 pNext = poly[next];

                    // Debug.Log(
                    //     $"尝试耳朵: prev={prev}, curr={curr}, next={next} | " +
                    //     $"pPrev={pPrev}, pCurr={pCurr}, pNext={pNext}"
                    // );

                    // 检查凸点
                    if (!IsConvex(pPrev, pCurr, pNext))
                    {
                        // Debug.Log(
                        //     $" → 不是凸点，跳过 curr={curr}"
                        // );
                        continue;
                    }

                    // Debug.Log($" → 是凸点，检查内部是否有点...");

                    // 检查是否有点在三角形内部
                    bool containsPoint = false;

                    for (int j = 0; j < V.Count; j++)
                    {
                        int vid = V[j];
                        if (vid == prev || vid == curr || vid == next)
                            continue;

                        if (PointInTriangle(poly[vid], pPrev, pCurr, pNext))
                        {
                            // Debug.Log(
                            //     $"   × 点 {vid} ({poly[vid]}) 在三角形内部 → 不能当耳朵"
                            // );
                            containsPoint = true;
                            break;
                        }
                    }

                    if (containsPoint) continue;

                    // Debug.Log(
                    //     $" → 成功找到耳朵 ({prev}, {curr}, {next})，执行剪切"
                    // );

                    // 添加耳朵三角形
                    result.Add(prev);
                    result.Add(curr);
                    result.Add(next);

                    // 删除耳朵点 curr
                    // Debug.Log($"删除点 {curr} (V[{i}])");
                    V.RemoveAt(i);

                    // Debug.Log($"新的 V 列表 = [{string.Join(",", V)}]");

                    earFound = true;
                    break;
                }

                if (!earFound)
                {
                    // Debug.LogError("Triangulate FAILED: 遍历所有点都找不到耳朵！");
                    // Debug.LogError($"当前 V 列表: [{string.Join(",", V)}]");

                    Debug.LogError("Triangulate FAILED: 遍历所有点都找不到耳朵！");
                    Debug.LogError($"当前 V 列表: [{string.Join(",", V)}]");

                    // 输出所有三角形尝试情况
                    for (int i = 0; i < V.Count; i++)
                    {
                        int prev = V[(i - 1 + V.Count) % V.Count];
                        int curr = V[i];
                        int next = V[(i + 1) % V.Count];

                        string debugStr = $"候选耳朵: ({prev},{curr},{next}) | " +
                                          $"pPrev={poly[prev]}, pCurr={poly[curr]}, pNext={poly[next]}";
                        // Debug.Log(debugStr);
                        Debug.LogError(debugStr);
                    }

                    break;
                }
            }

            // 剩余 3 点
            if (V.Count == 3)
            {
                // Debug.Log($"最后三角形: {V[0]}, {V[1]}, {V[2]}");
                result.Add(V[0]);
                result.Add(V[1]);
                result.Add(V[2]);
            }

            // Debug.Log($"Triangulate 完成，生成三角数 = {result.Count / 3}");
            return result;
        }

        private static bool IsConvex(Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross(b - a, c - b) > 0;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float area = Mathf.Abs(Cross(b - a, c - a));
            float area1 = Mathf.Abs(Cross(a - p, b - p));
            float area2 = Mathf.Abs(Cross(b - p, c - p));
            float area3 = Mathf.Abs(Cross(c - p, a - p));
            return Mathf.Abs(area - (area1 + area2 + area3)) < 1e-4f;
        }

        /// <summary>
        /// 中心点排序，在凹多边形的情况下，可能失效
        /// </summary>
        private static void SortEdges(List<Vector4> edgesIn,bool clockwise = true)
        {
            // 1. 收集顶点
            List<Vector2> pts = new List<Vector2>();
            foreach (var e in edgesIn)
            {
                pts.Add(new Vector2(e.x, e.y));
                pts.Add(new Vector2(e.z, e.w));
            }

            // 去重
            float eps = 0.0001f;
            List<Vector2> uniq = new List<Vector2>();
            foreach (var p in pts)
            {
                bool dup = false;
                foreach (var u in uniq)
                {
                    if ((p - u).sqrMagnitude < eps)
                    {
                        dup = true;
                        break;
                    }
                }
                if (!dup)
                    uniq.Add(p);
            }

            // 2. 计算中心
            Vector2 center = Vector2.zero;
            foreach (var p in uniq)
                center += p;
            center /= uniq.Count;

            // 3. 按角度排序
            uniq.Sort((a, b) =>
            {
                float angA = Mathf.Atan2(a.y - center.y, a.x - center.x);
                float angB = Mathf.Atan2(b.y - center.y, b.x - center.x);

                // 顺时针：角度从大到小
                if (clockwise)
                    return angB.CompareTo(angA);
                else
                    return angA.CompareTo(angB);
            });

            // 4. 重建边
            edgesIn.Clear();
            for (int i = 0; i < uniq.Count; i++)
            {
                Vector2 a = uniq[i];
                Vector2 b = uniq[(i + 1) % uniq.Count];
                edgesIn.Add(new Vector4(a.x, a.y, b.x, b.y));
            }
        }

        private static List<Vector2> SortPolygonGreedy(List<Vector2> pts)
        {
            // Debug.LogWarning($"SortPolygonGreedy: {pts.Count} points");
            int n = pts.Count;
            if (n <= 2)
                return new List<Vector2>(pts);

            List<Vector2> sorted = new List<Vector2>();
            HashSet<int> used = new HashSet<int>();

            // Step 1: 找最左下点
            int startId = 0;
            for (int i = 1; i < n; i++)
            {
                if (pts[i].x < pts[startId].x ||
                    (Mathf.Approximately(pts[i].x, pts[startId].x) && pts[i].y < pts[startId].y))
                {
                    startId = i;
                }
            }

            int curr = startId;
            sorted.Add(pts[curr]);
            used.Add(curr);

            // 用一个“伪方向”作为第一个方向（向下）
            Vector2 prevDir = new Vector2(0, -1);

            for (int step = 1; step < n; step++)
            {
                int nextId = -1;
                float bestAngle = float.MaxValue;
                // Debug.Log($"step: {step}, curr: {curr} curr.x: {pts[curr].x}, curr.y: {pts[curr].y}");

                for (int j = 0; j < n; j++)
                {
                    if (used.Contains(j)) continue;

                    // Debug.Log($"j: {j}, j.x: {pts[j].x}, j.y: {pts[j].y}");

                    Vector2 v = (pts[j] - pts[curr]).normalized;
                    float angle = LeftAngle(prevDir, v);

                    // Debug.Log($"angle: {angle}");

                    if (angle < bestAngle)
                    {
                        bestAngle = angle;
                        nextId = j;
                    }
                }

                if (nextId == -1)
                {
                    // Debug.LogError("SortPolygonGreedy: 找不到下一个点，可能存在重复点或输入错误。");
                    break;
                }

                // 更新
                used.Add(nextId);
                sorted.Add(pts[nextId]);
                prevDir = (pts[nextId] - pts[curr]).normalized;
                curr = nextId;
            }

            return sorted;
        }

        private static float LeftAngle(Vector2 a, Vector2 b)
        {
            float cross = a.x * b.y - a.y * b.x; // >0: b 在 a 的左侧
            float dot = a.x * b.x + a.y * b.y;

            float angle = Mathf.Atan2(cross, dot); // 弧度，(-π, π]

            if (angle < 0)
                angle += Mathf.PI * 2f;

            return angle;
        }

        private static void PruneDeadEnds(List<Node> nodes, List<DirectedEdge> edges)
        {
            int N = nodes.Count;
            bool[] removed = new bool[N]; // 标记节点是否已处理

            bool changed = true;

            int guard = 0;
            while (changed)
            {
                guard++;
                if (guard > 49)
                {
                    Debug.LogWarning("PruneDeadEnds: 超过迭代次数");
                    break;
                }

                changed = false;

                for (int i = 0; i < N; i++)
                {
                    if (removed[i])
                        continue; // 已处理过的节点跳过

                    var node = nodes[i];

                    // 死路：出边 <= 1
                    if (node.outEdges.Count <= 1)
                    {
                        // Debug.Log($"PruneDeadEnds: remove node {i}");

                        removed[i] = true;
                        changed = true;

                        // 1. 清掉 outEdges
                        foreach (var eId in node.outEdges)
                        {
                            var e = edges[eId];
                            edges[eId].used = true;

                            nodes[e.to].outEdges.Remove(eId);
                        }

                        node.outEdges.Clear();

                        // 2. 清掉所有指向该节点的入边
                        for (int eId = 0; eId < edges.Count; eId++)
                        {
                            var e = edges[eId];
                            if (e.to == i && !e.used)
                            {
                                edges[eId].used = true;
                                nodes[e.from].outEdges.Remove(eId);
                            }
                        }
                    }
                }
            }
        }

        private static bool IsFaceHasHole(
            List<List<Vector2>> contours,
            out List<Vector2> outerLoops,
            out List<List<Vector2>> innerLoops)
        {
            outerLoops = new List<Vector2>();
            innerLoops = new List<List<Vector2>>();

            if (contours == null || contours.Count == 0)
                return false;

            // Step 1：几何去重（消除 CW / CCW）
            List<List<Vector2>> logicalLoops = new();
            foreach (var c in contours)
            {
                bool merged = false;
                foreach (var g in logicalLoops)
                {
                    if (AreLoopsSameGeometry(c, g))
                    {
                        merged = true;
                        break;
                    }
                }

                if (!merged)
                    logicalLoops.Add(c);
            }

            if (logicalLoops.Count <= 1)
            {
                outerLoops = logicalLoops[0];
                return false;
            }

            //从剩余轮廓中选面积最大者为 true outer
            float maxArea = -1;

            foreach (var loop in logicalLoops)
            {
                float a = Mathf.Abs(PolygonArea(loop, false));
                if (a > maxArea)
                {
                    maxArea = a;
                    outerLoops = loop;
                }
            }

            foreach (var loop in logicalLoops)
            {
                if (!ReferenceEquals(loop, outerLoops))
                    innerLoops.Add(loop);
            }

            return innerLoops.Count > 0;
        }

        private static bool AreLoopsSameGeometry(List<Vector2> a, List<Vector2> b)
        {
            // Debug.Log($"AreLoopsSameGeometry: a.Count: {a.Count}, b.Count: {b.Count}");
            // string s_a = "";
            // foreach (var p in a)
            // {
            //     s_a += $"({p.x}, {p.y}), ";
            // }
            // Debug.Log($"AreLoopsSameGeometry: s_a: {s_a}");
            // string s_b = "";
            // foreach (var p in b)
            // {
            //     s_b += $"({p.x}, {p.y}), ";
            // }
            // Debug.Log($"AreLoopsSameGeometry: s_b: {s_b}");

            if (a.Count != b.Count)
                return false;

            int n = a.Count;

            // 为 b 构建一个使用坐标匹配的 used 标记
            bool[] used = new bool[n];

            for (int i = 0; i < n; i++)
            {
                Vector2 p = a[i];
                bool found = false;

                for (int j = 0; j < n; j++)
                {
                    if (used[j]) continue;

                    if (Vector2.Distance(p, b[j]) < 0.001f)
                    {
                        used[j] = true;
                        found = true;
                        break;
                    }
                }

                if (!found)
                    return false;
            }

            return true;
        }

        private static void BuildPSLGFromFace(
            List<Vector2> face,
            out List<Node> nodesOut,
            out List<DirectedEdge> edgesOut)
        {
            List<Node> nodes = new List<Node>();
            List<DirectedEdge> edges = new List<DirectedEdge>();

            int n = face.Count;

            // 创建节点
            for (int i = 0; i < n; i++)
            {
                nodes.Add(new Node { pos = face[i] });
            }

            // 构建双向边
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                CreateEdge(i, j, nodes, edges);
                CreateEdge(j, i, nodes, edges);
            }

            // 关键：合并相同位置的节点
            MergeDuplicateNodes(nodes, edges);

            // 最后：按角度排序出边
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].outEdges.Sort((e1, e2) =>
                    edges[e1].angle.CompareTo(edges[e2].angle));
            }

            nodesOut = nodes;
            edgesOut = edges;
        }

        private static List<List<Vector2>> DetectContoursFromStartEdges(
            List<Node> nodes,
            List<DirectedEdge> edges,
            List<int> startEdges)
        {
            // Debug.Log($"Start detect");
            List<List<Vector2>> contours = new List<List<Vector2>>();

            foreach (var e in edges)
            {
                e.used = false;
            }

            // string s = "当前节点有：";
            // for (int i = 0; i < nodes.Count; i++)
            // {
            //     s += $"{i}: {nodes[i].pos}\n";
            // }
            //
            // Debug.Log(s);

            foreach (int startE in startEdges)
            {
                if (edges[startE].used)
                    continue;

                // Debug.Log(
                //     $"Start detect edge {startE}, {nodes[edges[startE].from].pos} -> {nodes[edges[startE].to].pos}");

                List<Vector2> contour = new List<Vector2>();
                int cur = startE;
                int guard = 0;

                while (true)
                {
                    if (guard++ > 49)
                    {
                        Debug.LogWarning("DetectContoursFromStartEdges: guard overflow");
                        break;
                    }


                    var e = edges[cur];
                    edges[cur].used = true;

                    contour.Add(nodes[e.from].pos);

                    int next = NextLeftEdge(cur, nodes, edges);
                    // Debug.Log($"Next edge {next}, {nodes[edges[next].from].pos} -> {nodes[edges[next].to].pos}");
                    // Debug.Log($"edges[next].to {edges[next].to} , edges[startE].from {edges[startE].from}");

                    if (nodes[edges[next].to].pos == nodes[edges[startE].from].pos)
                    {
                        edges[next].used = true;
                        contour.Add(nodes[edges[next].from].pos);
                        // Debug.LogWarning($"Closed contour");
                        break;
                    }

                    if (next < 0 || next == startE)
                    {
                        // 闭合
                        // Debug.LogWarning($"Closed contour");
                        break;
                    }

                    cur = next;
                }

                if (contour.Count >= 3)
                    contours.Add(contour);
            }

            // Debug.LogWarning($"Detect done, {contours.Count} contours");
            return contours;
        }

        private static bool PointInPolygon(int edgeId, List<Node> nodes, List<DirectedEdge> edges, List<Vector2> face)
        {
            var e = edges[edgeId];

            Vector2 from = nodes[e.from].pos;
            Vector2 to = nodes[e.to].pos;
            Vector2 mid = (from + to) * 0.5f;
            Vector2 dir = (to - from).normalized;

            Vector2 normalLeft = new Vector2(-dir.y, dir.x); // +90°
            Vector2 normalRight = new Vector2(dir.y, -dir.x); // -90°

            Vector2 rayStart1 = mid + normalLeft * 0.1f;
            Vector2 rayStart2 = mid + normalRight * 0.1f;
            Vector2 rayEnd1 = mid + normalLeft * 10000f;
            Vector2 rayEnd2 = mid + normalRight * 10000f;

            // 测试射线：from → from + dir * large
            Vector2 rayEnd = to + dir * 10000f;

            // 检查射线是否与 face 的任意边相交
            int hitCount = 0;
            bool leftHit = false;
            bool rightHit = false;

            for (int i = 0; i < edges.Count; i++)
            {
                Vector2 a = nodes[edges[i].from].pos;
                Vector2 b = nodes[edges[i].to].pos;

                if (RaySegmentIntersect(rayStart1, rayEnd1, a, b))
                    leftHit = true;
            }

            for (int i = 0; i < edges.Count; i++)
            {
                Vector2 a = nodes[edges[i].from].pos;
                Vector2 b = nodes[edges[i].to].pos;

                if (RaySegmentIntersect(rayStart2, rayEnd2, a, b))
                    rightHit = true;
            }

            // Debug.Log($"leftHit {leftHit}, rightHit {rightHit}");

            if (leftHit && rightHit)
                return true;
            return false;
        }

        private static bool RaySegmentIntersect(Vector2 rayStart, Vector2 rayEnd, Vector2 a, Vector2 b)
        {
            Vector2 r = rayEnd - rayStart;
            Vector2 s = b - a;

            float rxs = Cross(r, s);
            float qpxr = Cross(a - rayStart, r);

            // 若 r × s == 0，平行或共线，不算交点
            if (Mathf.Abs(rxs) < 1e-9f)
                return false;

            float t = Cross(a - rayStart, s) / rxs;
            float u = qpxr / rxs;

            // 射线：t >= 0
            // 线段：u ∈ [0,1]
            return (t >= 0f && u >= 0f && u <= 1f);
        }

        private static bool OnSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            return (p.x >= Mathf.Min(a.x, b.x) && p.x <= Mathf.Max(a.x, b.x) &&
                    p.y >= Mathf.Min(a.y, b.y) && p.y <= Mathf.Max(a.y, b.y));
        }

        private static bool RayHitOdd(Vector2 p, List<Vector2> poly, Vector2 dir)
        {
            bool inside = false;
            int n = poly.Count;

            // 避免和顶点共线
            Vector2 offset = new Vector2(0f, 1e-9f);
            p += offset;

            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = poly[j];
                Vector2 b = poly[i];

                // 保证 a.y <= b.y
                if (a.y > b.y)
                {
                    (a, b) = (b, a);
                }

                // // 射线水平向右/左 → 只判断 y 区间
                // if (p.y < a.y || p.y > b.y)
                //     continue;
                //
                // // 边水平 → 跳过
                // if (Mathf.Abs(a.y - b.y) < 1e-9f)
                //     continue;

                // 求交点 x 坐标
                float tEdge = (p.y - a.y) / (b.y - a.y);
                float xInt = a.x + tEdge * (b.x - a.x);

                // 射线方向判断
                if (dir.x > 0)
                {
                    if (xInt > p.x)
                        inside = !inside;
                }
                else
                {
                    if (xInt < p.x)
                        inside = !inside;
                }
            }

            return inside;
        }

        private static bool EdgePointsInside(int edgeId, List<Node> nodes, List<DirectedEdge> edges, List<Vector2> face)
        {
            // Debug.Log($"EdgePointsInside:");
            var e = edges[edgeId];
            Vector2 from = nodes[e.from].pos;
            Vector2 to = nodes[e.to].pos;
            // Debug.Log($"EdgePointsInside: {from} -> {to}");

            bool result = PointInPolygon(edgeId, nodes, edges, face);
            // Debug.Log($"EdgePointsInside: {result}");
            return result;
        }

        private static void MergeDuplicateNodes(List<Node> nodes, List<DirectedEdge> edges)
        {
            const float EPS = 1e-6f;

            // 映射：pos → 主节点 index
            Dictionary<Vector2, int> rep = new Dictionary<Vector2, int>();

            for (int i = 0; i < nodes.Count; i++)
            {
                Vector2 p = nodes[i].pos;

                if (!rep.ContainsKey(p))
                {
                    rep[p] = i;
                }
                else
                {
                    // 把节点 i 合并到 rep[p]
                    int root = rep[p];

                    // 1）把 i 的出边搬到 root
                    foreach (int eid in nodes[i].outEdges)
                    {
                        edges[eid].from = root;
                        nodes[root].outEdges.Add(eid);
                    }

                    nodes[i].outEdges.Clear();

                    // 2）修正所有指向 i 的边，使其指向 root
                    for (int eid = 0; eid < edges.Count; eid++)
                    {
                        if (edges[eid].to == i)
                            edges[eid].to = root;
                    }
                }
            }
        }

        private static void SeparateSharedVertices(
            List<Vector2> outer,
            List<Vector2> inner,
            float snapEps = 1e-5f, // 判断“重合”的阈值
            float moveEps = 0.1f) // 实际偏移距离
        {
            // 计算洞的几何中心
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < inner.Count; i++)
                centroid += inner[i];
            centroid /= inner.Count;

            for (int i = 0; i < inner.Count; i++)
            {
                Vector2 h = inner[i];

                // 检测是否与 outer 顶点重合
                bool shared = false;
                for (int j = 0; j < outer.Count; j++)
                {
                    if ((outer[j] - h).sqrMagnitude < snapEps * snapEps)
                    {
                        shared = true;
                        break;
                    }
                }

                if (!shared)
                    continue;

                // 朝洞中心偏移
                Vector2 dir = centroid - h;
                if (dir.sqrMagnitude < 1e-12f)
                {
                    // 极端情况：洞中心刚好就在这个点上
                    // 随便给一个稳定方向，比如 y 轴
                    dir = new Vector2(0, 1);
                }

                dir.Normalize();
                inner[i] = h + dir * moveEps;
            }
        }

        // 目前改用备用方案，直接用Outer多边形
        public static List<Vector2> MergeOuterAndHole(
            List<Vector2> outer,
            List<Vector2> inner)
        {
            // -----------------------------------------
            // 1. Ensure orientation: outer CCW, inner CW
            // -----------------------------------------
            if (PolygonArea(outer, false) < 0) outer.Reverse(); // make CCW
            if (PolygonArea(inner, false) > 0) inner.Reverse(); // make CW

            // -----------------------------------------
            // 2. Find hole's leftmost vertex H (lowest x)
            // -----------------------------------------
            int hi = 0;
            for (int i = 1; i < inner.Count; i++)
                if (inner[i].x < inner[hi].x)
                    hi = i;

            Vector2 H = inner[hi];
            // Debug.Log($"MergeOuterAndHole: H = {H}");

            // -----------------------------------------
            // 3. Perform horizontal ray cast from H to the left
            //    to find the closest intersection on outer.
            // -----------------------------------------
            float bestX = float.NegativeInfinity;
            int bestOuterVertex = -1;

            for (int i = 0; i < outer.Count; i++)
            {
                Vector2 A = outer[i];
                Vector2 B = outer[(i + 1) % outer.Count];

                // check if edge AB crosses horizontal line y = H.y
                if ((A.y > H.y && B.y <= H.y) ||
                    (B.y > H.y && A.y <= H.y))
                {
                    // find t for intersection at H.y
                    float t = (H.y - A.y) / (B.y - A.y);
                    float x = A.x + t * (B.x - A.x);

                    // must be left of H, and largest among them
                    if (x <= H.x && x > bestX)
                    {
                        bestX = x;

                        // choose the vertex on AB that is closer in x
                        // (this is the “visible endpoint” rule)
                        bestOuterVertex = (A.x > B.x ? i : (i + 1) % outer.Count);
                    }
                }
            }

            if (bestOuterVertex < 0)
            {
                Debug.LogError("MergeOuterAndHole: no valid bridge point found!");
                return new List<Vector2>(outer);
            }

            // Debug.Log($"MergeOuterAndHole: bestOuterVertex id = {bestOuterVertex} , pos = {outer[bestOuterVertex]}");
            int bi = bestOuterVertex; // bridge vertex index on outer

            // -----------------------------------------
            // 4. Construct merged polygon
            //    outer[0..bi], hole[hi..end], hole[0..hi], outer[bi..end]
            // -----------------------------------------
            List<Vector2> merged = new List<Vector2>();

            int N = outer.Count;
            int M = inner.Count;

            // outer[0..bi]
            for (int i = 0; i <= bi; i++)
                merged.Add(outer[i]);

            // hole from hi to end
            for (int k = 0; k < M; k++)
                merged.Add(inner[(hi + k) % M]);

            // finally add the bridge vertex again to seal the cut
            merged.Add(outer[bi]);

            // outer[bi+1..end]
            for (int i = bi + 1; i < N; i++)
                merged.Add(outer[i]);

            return merged;
        }

        private static bool IsFaceSubsetOfAnother(List<Vector2> face, List<List<Vector2>> faces)
        {
            foreach (var other in faces)
            {
                if (other == face) continue;

                bool allInside = true;
                foreach (var p in face)
                {
                    if (!other.Contains(p))
                    {
                        allInside = false;
                        break;
                    }
                }

                if (allInside)
                    return true;
            }

            return false;
        }
    }
}
