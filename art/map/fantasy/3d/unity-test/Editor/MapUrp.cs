using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Test only: the map in URP, with water, sun, shadows and a colour grade.
public static class MapUrp
{
    const string Glb = "Assets/Map/lands.glb";
    const string Tex = "Assets/Map/ground.jpg";
    static readonly Vector4 Rect = new Vector4(-16f, -10f, 32f, 20f); // x min, z min, width, depth
    const float MaxDist = 3f;

    // Everything, in order. Safe to run again.
    public static void Build()
    {
        SetupUrp();
        BuildScene();
    }

    public static void SetupUrp()
    {
        Directory.CreateDirectory("Assets/Settings");
        var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        if (asset == null)
        {
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(data, "Assets/Settings/MapRenderer.asset");
            asset = UniversalRenderPipelineAsset.Create(data);
            AssetDatabase.CreateAsset(asset, "Assets/Settings/MapURP.asset");
            GraphicsSettings.defaultRenderPipeline = asset;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("MAPURP: URP is on");
        }
        asset.supportsHDR = true;
        asset.msaaSampleCount = 4;
        asset.shadowDistance = 45f;
        asset.shadowCascadeCount = 1;
        asset.mainLightShadowmapResolution = 4096;
        EditorUtility.SetDirty(asset);

        // ground.jpg at its real size; then let glTFast import again with URP's shaders.
        var ti = (TextureImporter)AssetImporter.GetAtPath(Tex);
        ti.maxTextureSize = 4096;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.anisoLevel = 8;
        ti.SaveAndReimport();
        AssetDatabase.DeleteAsset("Assets/Map/Ground.mat");
        AssetDatabase.ImportAsset(Glb, ImportAssetOptions.ForceUpdate);
    }

    public static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // The map, turned so north is +Z and east is +X.
        var map = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
        map.name = "Map";
        map.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        UseFullTexture(map);

        // Warm sun, fairly low.
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.93f, 0.80f);
        sun.intensity = 1.42f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.88f;
        sun.transform.rotation = Quaternion.Euler(40f, 68f, 0f); // from the west-south-west, so the faces the camera sees are lit
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.50f, 0.64f);
        RenderSettings.ambientEquatorColor = new Color(0.34f, 0.36f, 0.38f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.17f, 0.14f);
        RenderSettings.skybox = null;

        // Water, with the distance to the coast for shallows and foam.
        var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        water.name = "Water";
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.transform.position = new Vector3(0f, 0.08f, 0f);
        water.transform.localScale = new Vector3(20f, 1f, 20f);
        var wm = new Material(Shader.Find("Map/Water"));
        wm.SetTexture("_CoastDistance", CoastDistance(map));
        wm.SetVector("_MapRect", Rect);
        wm.SetFloat("_MaxDistance", MaxDist);
        AssetDatabase.DeleteAsset("Assets/Map/Water.mat");
        AssetDatabase.CreateAsset(wm, "Assets/Map/Water.mat");
        var wr = water.GetComponent<MeshRenderer>();
        wr.sharedMaterial = wm;
        wr.shadowCastingMode = ShadowCastingMode.Off;

        // Colour grade.
        var volume = new GameObject("Post").AddComponent<Volume>();
        volume.isGlobal = true;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
        var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.35f); bloom.threshold.Override(1.1f);
        var ca = profile.Add<ColorAdjustments>(true); ca.saturation.Override(7f); ca.contrast.Override(8f); ca.postExposure.Override(0f);
        var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.22f);
        AssetDatabase.DeleteAsset("Assets/Map/Post.asset");
        AssetDatabase.CreateAsset(profile, "Assets/Map/Post.asset");
        foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        volume.sharedProfile = profile;

        // The game camera: tilted, from the south.
        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.20f, 0.36f);
        cam.orthographic = true;
        cam.orthographicSize = 6.0f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 300f;
        var cd = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        cd.renderPostProcessing = true;
        cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var look = new Vector3(1.3f, 0.3f, 0.35f);
        cam.transform.rotation = Quaternion.Euler(54f, 0f, 0f);       // elevated, north at the top
        cam.transform.position = look - cam.transform.forward * 40f;

        EditorSceneManager.SaveScene(scene, "Assets/Map/MapUrp.unity");
        AssetDatabase.SaveAssets();

        // Show it: the Scene view looks through the game camera.
        var sv = SceneView.lastActiveSceneView;
        if (sv != null) { sv.AlignViewToObject(cam.transform); sv.Repaint(); }

        Shots();
    }

    // Renders the pictures again, from the cameras in the open scene.
    public static void Shots()
    {
        var cam = Camera.main;
        Directory.CreateDirectory("Renders");
        var pos = cam.transform.position; var rot = cam.transform.rotation;
        Shoot(cam, "Renders/urp-tilted.png");
        cam.orthographic = false; cam.fieldOfView = 35f;
        var ice = Find(GameObject.Find("Map").transform, "icewall-label").position;
        cam.transform.position = ice + new Vector3(0.6f, 2.6f, -4.2f);
        cam.transform.LookAt(ice + new Vector3(0f, 0f, -0.4f));
        Shoot(cam, "Renders/urp-close.png");
        var coast = Find(GameObject.Find("Map").transform, "pearlport-label").position;
        cam.transform.position = coast + new Vector3(-1.5f, 2.2f, -3.2f);
        cam.transform.LookAt(coast + new Vector3(0.8f, 0f, 0f));
        Shoot(cam, "Renders/urp-coast.png");
        var vale = Find(GameObject.Find("Map").transform, "midvale-label").position;
        cam.transform.position = vale + new Vector3(-0.4f, 1.9f, -2.4f);
        cam.transform.LookAt(vale + new Vector3(0f, 0f, 0.2f));
        Shoot(cam, "Renders/urp-village.png");
        var mir = Find(GameObject.Find("Map").transform, "mirage-label").position;
        cam.transform.position = mir + new Vector3(0.9f, 0.9f, -3.0f);
        cam.transform.LookAt(mir + new Vector3(0.3f, -0.05f, -0.9f));
        Shoot(cam, "Renders/urp-cliffs.png");
        cam.orthographic = true;
        cam.transform.SetPositionAndRotation(pos, rot);
        Debug.Log("MAPURP: pictures saved in Renders/");
    }

    // A picture that holds numbers, not colours, at its real size.
    static Texture2D Data(string path)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.sRGBTexture = false; ti.maxTextureSize = 4096; ti.npotScale = TextureImporterNPOTScale.None; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void UseFullTexture(GameObject map)
    {
        var full = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex);
        AssetDatabase.DeleteAsset("Assets/Map/Ground.mat"); AssetDatabase.DeleteAsset("Assets/Map/Cliff.mat");
        Material gm = null;
        foreach (var r in map.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name.StartsWith("cliff"))
                {
                    var cm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Map/Cliff.mat");
                    if (cm == null) { cm = new Material(Shader.Find("Map/Cliff")) { name = "Cliff" }; AssetDatabase.CreateAsset(cm, "Assets/Map/Cliff.mat"); }
                    mats[i] = cm;
                    continue;
                }
                if (mats[i] == null || !mats[i].name.StartsWith("ground")) continue;
                if (gm == null)
                {
                    gm = new Material(Shader.Find("Map/Ground")) { name = "Ground" };
                    gm.SetTexture("_Ground", full);
                    gm.SetTexture("_Relief", Data("Assets/Map/ground-normal.jpg"));
                    gm.SetTexture("_Kinds", Data("Assets/Map/ground-kinds.jpg"));
                    AssetDatabase.CreateAsset(gm, "Assets/Map/Ground.mat");
                    Debug.Log("MAPURP: ground shader " + gm.shader.name);
                }
                mats[i] = gm;
            }
            r.sharedMaterials = mats;
        }
    }

    // Distance from each water point to the nearest land, in world units / MaxDist (0 on land).
    static Texture2D CoastDistance(GameObject map)
    {
        const float cell = 0.025f;
        int w = Mathf.RoundToInt(Rect.z / cell), h = Mathf.RoundToInt(Rect.w / cell);
        var d = new float[w * h];
        for (int i = 0; i < d.Length; i++) d[i] = 1e9f;

        // Land: every triangle of every land mesh, seen from above.
        foreach (var mf in map.GetComponentsInChildren<MeshFilter>())
        {
            var m = mf.sharedMesh; var tf = mf.transform.localToWorldMatrix;
            var v = m.vertices; var t = m.triangles;
            var p = new Vector2[v.Length]; var ys = new float[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var wpos = tf.MultiplyPoint3x4(v[i]);
                p[i] = new Vector2((wpos.x - Rect.x) / cell, (wpos.z - Rect.y) / cell); ys[i] = wpos.y;
            }
            for (int k = 0; k < t.Length; k += 3)
            {
                Vector2 a = p[t[k]], b = p[t[k + 1]], c = p[t[k + 2]];
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var q = new Vector2(x + 0.5f, y + 0.5f);
                    float w0 = ((b.x - q.x) * (c.y - q.y) - (b.y - q.y) * (c.x - q.x)) / area;
                    float w1 = ((c.x - q.x) * (a.y - q.y) - (c.y - q.y) * (a.x - q.x)) / area;
                    if (w0 >= 0 && w1 >= 0 && w0 + w1 <= 1)
                    {
                        float yy = w0 * ys[t[k]] + w1 * ys[t[k + 1]] + (1 - w0 - w1) * ys[t[k + 2]];
                        if (yy > 0.085f) d[y * w + x] = 0;                 // land under the water (the river) counts as water
                    }
                }
            }
        }

        // Chamfer distance, two passes.
        const float D1 = 1f, D2 = 1.4142f;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x; float v = d[i];
            if (x > 0) v = Mathf.Min(v, d[i - 1] + D1);
            if (y > 0) { v = Mathf.Min(v, d[i - w] + D1); if (x > 0) v = Mathf.Min(v, d[i - w - 1] + D2); if (x < w - 1) v = Mathf.Min(v, d[i - w + 1] + D2); }
            d[i] = v;
        }
        for (int y = h - 1; y >= 0; y--)
        for (int x = w - 1; x >= 0; x--)
        {
            int i = y * w + x; float v = d[i];
            if (x < w - 1) v = Mathf.Min(v, d[i + 1] + D1);
            if (y < h - 1) { v = Mathf.Min(v, d[i + w] + D1); if (x < w - 1) v = Mathf.Min(v, d[i + w + 1] + D2); if (x > 0) v = Mathf.Min(v, d[i + w - 1] + D2); }
            d[i] = v;
        }

        var tex = new Texture2D(w, h, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "CoastDistance" };
        var px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(Mathf.Min(1f, d[i] * cell / MaxDist), 0, 0, 1);
        tex.SetPixels(px);
        tex.Apply();
        AssetDatabase.DeleteAsset("Assets/Map/CoastDistance.asset");
        AssetDatabase.CreateAsset(tex, "Assets/Map/CoastDistance.asset");
        return tex;
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var f = Find(c, name); if (f != null) return f; }
        return null;
    }

    static void Shoot(Camera cam, string path)
    {
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var img = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        img.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        img.Apply();
        File.WriteAllBytes(path, img.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
    }
}
