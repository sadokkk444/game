// Test: builds the river's water surface from Assets/Map/river.json (written by art/map/fantasy/3d/build-lands.py).
// A ribbon along the river's path at its water level; its collider also keeps trees and houses out of the water.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class MapRiver
{
    public static void Build()
    {
        var old = GameObject.Find("River");
        if (old != null) Object.DestroyImmediate(old);

        var json = File.ReadAllText("Assets/Map/river.json");
        var pts = new List<Vector4>();
        foreach (Match m in Regex.Matches(json, @"\[(-?[\d.]+),(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\]"))
        {
            float f(int i) => float.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
            pts.Add(new Vector4(f(1), f(2), f(3), f(4)));
        }
        // Map units to Unity: x = (mx - 480) / 40, z = -(my - 270) / 40 (the map root is turned 180 degrees).
        var centre = new List<Vector3>(); var half = new List<float>();
        foreach (var p in pts) { centre.Add(new Vector3((p.x - 480f) / 40f, p.z + 0.004f, -(p.y - 270f) / 40f)); half.Add(p.w * 1.25f / 40f); }

        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float along = 0;
        for (int i = 0; i < centre.Count; i++)
        {
            var dir = centre[Mathf.Min(i + 1, centre.Count - 1)] - centre[Mathf.Max(i - 1, 0)]; dir.y = 0; dir.Normalize();
            var side = new Vector3(-dir.z, 0, dir.x);
            if (i > 0) along += Vector3.Distance(centre[i], centre[i - 1]);
            v.Add(centre[i] - side * half[i]); v.Add(centre[i] + side * half[i]);
            uv.Add(new Vector2(0, along)); uv.Add(new Vector2(1, along));
            if (i > 0) { int a = 2 * i - 2; tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
        }
        var mesh = new Mesh { name = "River" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
        // The normals must point up whichever way the triangles wind.
        var n = mesh.normals; if (n.Length > 0 && n[0].y < 0) { tri.Reverse(); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); }

        var go = new GameObject("River");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Map/River.mat");
        if (mat == null) { mat = new Material(Shader.Find("Map/River")) { name = "River" }; AssetDatabase.CreateAsset(mat, "Assets/Map/River.mat"); }
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        Debug.Log("MAPRIVER: " + centre.Count + " points");
    }
}
