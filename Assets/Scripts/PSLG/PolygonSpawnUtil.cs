using System;
using System.Collections.Generic;
using Systems.DomainPaintSystem;
using UnityEngine;

public static class PolygonSpawnUtil
{
    /// <summary>
    /// 生成非交叉多边形（遇到“共线重叠边”时，对后出现的边的起点做极小法线偏移以打破退化）
    /// </summary>
    public static PolygonCollider2D SpawnPolygons(GameObject gameObject, List<Vector2> points,
        float baseEps = 1e-4f, int maxFixIterations = 4)
    {
        if (gameObject == null) throw new ArgumentNullException(nameof(gameObject));
        if (points == null || points.Count < 3) throw new ArgumentException("points 至少需要 3 个点。");

        // 拷贝一份工作数组
        var p = new List<Vector2>(points);

        // 计算轮廓尺度，用于把 baseEps 放大到与图形大小相称的量级
        float scale = EstimateScale(p);
        float eps = Mathf.Max(baseEps * scale, 1e-7f * scale);

        // 迭代修正：直到没有共线重叠，或到达上限
        for (int iter = 0; iter < maxFixIterations; iter++)
        {
            if (!FixCollinearOverlaps(p, eps))
                break; // 无重叠，结束
            // 每次修正后再扩大一点点 eps，确保逐步“走出重合面”
            eps *= 1.001f;
        }

        // 写入碰撞器
        var poly = gameObject.GetComponent<PolygonCollider2D>();
        if (!poly) poly = gameObject.AddComponent<PolygonCollider2D>();
        poly.pathCount = 1;
        poly.SetPath(0, p);

        return poly;
    }

    public static PolygonCollider2D SpawnPolygonsPSLG(GameObject gameObject, List<Vector2> points,
        float baseEps = 1e-4f, int maxFixIterations = 4)
    {
        if (gameObject == null) throw new ArgumentNullException(nameof(gameObject));
        if (points == null || points.Count < 3) throw new ArgumentException("points 至少需要 3 个点。");

        // 拷贝一份工作数组
        var p = new List<Vector2>(points);

        // // 计算轮廓尺度，用于把 baseEps 放大到与图形大小相称的量级
        // float scale = EstimateScale(p);
        // float eps = Mathf.Max(baseEps * scale, 1e-7f * scale);
        //
        // // 迭代修正：直到没有共线重叠，或到达上限
        // for (int iter = 0; iter < maxFixIterations; iter++)
        // {
        //     if (!FixCollinearOverlaps(p, eps))
        //         break; // 无重叠，结束
        //     // 每次修正后再扩大一点点 eps，确保逐步“走出重合面”
        //     eps *= 1.001f;
        // }

        Mesh mesh = DomainMeshGenerator.GenerateMesh(
            p,
            out List<Node> nodesOut,
            out List<DirectedEdge> directedEdgesOut,
            out List<Vector3> vertsOut,
            out List<int> trisOut,
            out List<Vector4> edgesOut,
            out List<List<Vector2>> pathDataOut
        );

        DomainMeshDataContainer dataContainer = gameObject.AddComponent<DomainMeshDataContainer>();
        dataContainer.SetData(mesh, nodesOut, directedEdgesOut, vertsOut, trisOut, edgesOut, pathDataOut);

#if UNITY_EDITOR
        var debugDrawer = gameObject.AddComponent<DomainMeshDebugDrawer>();
#endif

        // 写入碰撞器
        var poly = gameObject.GetComponent<PolygonCollider2D>();
        if (!poly) poly = gameObject.AddComponent<PolygonCollider2D>();
        // poly.pathCount = 1;
        // poly.SetPath(0, p);

        poly.pathCount = pathDataOut.Count;
        for (int i = 0; i < pathDataOut.Count; i++)
        {
            poly.SetPath(i, pathDataOut[i]);
        }

        return poly;
    }

    // 估计轮廓尺寸（最大边界边长）
    private static float EstimateScale(List<Vector2> pts)
    {
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        for (int i = 0; i < pts.Count; i++)
        {
            var v = pts[i];
            if (v.x < minX) minX = v.x;
            if (v.y < minY) minY = v.y;
            if (v.x > maxX) maxX = v.x;
            if (v.y > maxY) maxY = v.y;
        }

        return Mathf.Max(maxX - minX, maxY - minY, 1f);
    }

    /// <summary>
    /// 检测并修复“共线且重叠”的非相邻边。
    /// 返回：是否做了修复
    /// </summary>
    private static bool FixCollinearOverlaps(List<Vector2> p, float eps)
    {
        int n = p.Count;
        if (n < 4) return false;

        bool fixedAny = false;

        // 遍历所有非相邻边对：边 i:(A,B), 边 j:(C,D)
        for (int i = 0; i < n; i++)
        {
            int iA = i;
            int iB = (i + 1) % n;
            Vector2 A = p[iA], B = p[iB];

            // 边向量和法线
            Vector2 vAB = B - A;
            float lenAB = vAB.magnitude;
            if (lenAB <= eps) continue;
            Vector2 nAB = new Vector2(-vAB.y, vAB.x) / lenAB; // 单位法线

            for (int j = i + 2; j < n; j++)
            {
                // 跳过相邻以及共享端点的边（注意首尾 wrap）
                int iWrapDiff = (i - j + n) % n;
                if (Mathf.Abs(iWrapDiff) <= 1 || (i == 0 && j == n - 1)) continue;

                int jC = j;
                int jD = (j + 1) % n;
                Vector2 C = p[jC], D = p[jD];

                Vector2 vCD = D - C;
                float lenCD = vCD.magnitude;
                if (lenCD <= eps) continue;

                // 检查两条边是否“几乎共线”
                if (!AlmostCollinear(A, B, C, D, eps)) continue;

                // 共线 → 再看投影是否重叠（1D 重叠）
                if (!ProjectedOverlap1D(A, B, C, D, eps)) continue;

                // 命中“共线重叠”：把“后出现的边”的起点沿 AB 的法线偏移一个极小量
                // 这样能最小化形状改变，且可以反复叠加解决多个重叠段
                p[jC] = C + nAB * eps;

                fixedAny = true;
            }
        }

        return fixedAny;
    }

    // 判定两条线段是否“几乎共线”
    private static bool AlmostCollinear(Vector2 A, Vector2 B, Vector2 C, Vector2 D, float eps)
    {
        // 两个方向互相接近同向或反向，且端点到对方直线的距离很小
        Vector2 v1 = (B - A);
        Vector2 v2 = (D - C);

        float l1 = v1.magnitude;
        float l2 = v2.magnitude;
        if (l1 < eps || l2 < eps) return false;

        v1 /= l1;
        v2 /= l2;
        float dirDot = Mathf.Abs(Vector2.Dot(v1, v2)); // 同/反向均可，取绝对值
        if (dirDot < 1f - 1e-4f) return false;

        float distC = DistancePointLine(C, A, B);
        float distD = DistancePointLine(D, A, B);
        float distA = DistancePointLine(A, C, D);
        float distB = DistancePointLine(B, C, D);

        float tol = eps * 4f;
        return distA <= tol && distB <= tol && distC <= tol && distD <= tol;
    }

    // 线段投影在 AB 轴上的 1D 重叠检测（包含端点）
    private static bool ProjectedOverlap1D(Vector2 A, Vector2 B, Vector2 C, Vector2 D, float eps)
    {
        Vector2 axis = (B - A);
        float len = axis.magnitude;
        if (len < eps) return false;
        axis /= len;

        float pA = Vector2.Dot(A, axis);
        float pB = Vector2.Dot(B, axis);
        float pC = Vector2.Dot(C, axis);
        float pD = Vector2.Dot(D, axis);

        float min1 = Mathf.Min(pA, pB), max1 = Mathf.Max(pA, pB);
        float min2 = Mathf.Min(pC, pD), max2 = Mathf.Max(pC, pD);

        return !(max1 < min2 - eps || max2 < min1 - eps);
    }

    // 点到直线 AB 的距离
    private static float DistancePointLine(Vector2 P, Vector2 A, Vector2 B)
    {
        Vector2 AB = B - A;
        float den = AB.sqrMagnitude;
        if (den <= 1e-20f) return (P - A).magnitude;
        float t = Vector2.Dot(P - A, AB) / den;
        Vector2 proj = A + t * AB;
        return (P - proj).magnitude;
    }
}
