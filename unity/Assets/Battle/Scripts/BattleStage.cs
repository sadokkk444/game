// The battle close-up (#106): a painted battlefield laid over a simple ground and a far wall, so that the camera can move in it,
// and one mesh with everything that moves in front of it: soldiers, banners, arrows, dust, shadows.
//
//     stage.Show(play);      // plays the scene, then raises Done
//     stage.Skip();          // ends it now; so does the Skip button
//     stage.Sound += name => ...   // a sound of art/sound/README.md to play now
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Battle
{
    public sealed class BattleStage : MonoBehaviour
    {
        // The camera the battlefield was painted from.
        public const float PaintedHeight = 8.5f, PaintedFov = 40, PaintedAspect = 16 / 9f, PaintedPitch = 15.49f;
        public const float WallAt = 42;                 // the foot of the village wall

        [SerializeField] private Camera view;
        [SerializeField] private MeshFilter field, figures;
        [SerializeField] private Material fieldMaterial, figuresMaterial;
        [SerializeField] private TextAsset sheetFile;
        [SerializeField] private BattleHud hud;
        [SerializeField] private bool playExample = true;

        private static readonly int Painted = Shader.PropertyToID("_Painted");
        private readonly List<Figure> list = new();
        private Sheet sheet;
        private BattleFight fight;
        private BattlePlay play;
        private Mesh mesh;
        private float time;
        private int cue;
        private float[] depth = new float[512];
        private int[] order = new int[512];
        private Vector3[] points = Array.Empty<Vector3>();
        private Vector2[] uvs;
        private Vector4[] looks;
        private Color[] colours;
        private int[] triangles;

        public event Action Done;
        public event Action<string> Sound;
        public BattleHud Hud => hud;
        public bool Playing { get; private set; }
        public Camera View => view;

        private void Start()
        {
            if (playExample && fight == null) Show(BattlePlay.Example);
        }

        public void Show(BattlePlay battle)
        {
            sheet ??= new Sheet(sheetFile.text);
            if (field.sharedMesh == null) field.sharedMesh = Ground();
            fight = new BattleFight(battle, sheet);
            (play, time, Playing) = (battle, 0, true);
            fieldMaterial.SetMatrix(Painted, PaintedFrom());
            hud.Skipped -= Skip;
            hud.Skipped += Skip;
            hud.Show(battle);
            cue = 0;
            Pose(0);
        }

        public void Skip()
        {
            if (!Playing) return;
            Playing = false;
            hud.Hide();
            Done?.Invoke();
        }

        private void Update()
        {
            if (!Playing) return;
            time += Time.deltaTime;
            Pose(Mathf.Min(time, BattleFight.Seconds));
            for (var cues = Cues(play); cue < cues.Length && time >= cues[cue].At; cue++) Sound?.Invoke(cues[cue].Name);
            if (time >= BattleFight.Seconds) Skip();
        }

        /// <summary>The sounds of the scene and when they start, by their names in art/sound/README.md.</summary>
        public static (float At, string Name)[] Cues(in BattlePlay play) => play.Mine
            ? new[] { (0f, "march"), (BattleFight.Meet - .15f, "battle"), (BattleFight.Turn + .2f, play.NearWins ? "battle-won" : "battle-lost") }
            : new[] { (0f, "march"), (BattleFight.Meet - .15f, "battle") };

        /// <summary>Draws the scene as it is after some seconds.</summary>
        public void Pose(float t)
        {
            var (place, turn, fov) = CameraAt(t, view.aspect);
            view.transform.SetPositionAndRotation(place, turn);
            view.fieldOfView = fov;
            hud.Pose(t);
            fight.At(t, list);
            Build(turn * Vector3.right, turn * Vector3.forward, place);
        }

        /// <summary>The camera comes down and forward, stays with the clash, and shakes a little when the lines meet. A screen longer than the painting sees a little less of its height, so never past its sides.</summary>
        public static (Vector3 Place, Quaternion Turn, float Fov) CameraAt(float t, float aspect)
        {
            float Ease(float a, float b) { var k = Mathf.Clamp01((t - a) / (b - a)); return k * k * (3 - 2 * k); }
            var down = Ease(0, 1.5f);
            var closer = Ease(.6f, 4.4f);
            var place = Vector3.Lerp(new Vector3(-1.2f, 9.6f, 1.5f), new Vector3(-.3f, 7.4f, 4f), down) + new Vector3(1.1f, -.5f, 3f) * closer;
            var hit = Mathf.Max(0, t - BattleFight.Meet + .3f);
            var shake = hit > 0 ? Mathf.Exp(-hit * 1.6f) * .09f : 0;
            place += new Vector3(Mathf.Sin(t * 47) * shake, Mathf.Sin(t * 61 + 1) * shake, 0);
            var half = Mathf.Tan(Mathf.Lerp(32.5f, 27.5f, closer) * .5f * Mathf.Deg2Rad) * Mathf.Min(1, PaintedAspect / aspect);
            return (place, Quaternion.Euler(Mathf.Lerp(16.2f, 14.6f, down), Mathf.Lerp(-1.5f, 1.2f, closer), 0), 2 * Mathf.Atan(half) * Mathf.Rad2Deg);
        }

        /// <summary>From a place in the world to its place in the painting.</summary>
        public static Matrix4x4 PaintedFrom()
        {
            var camera = Matrix4x4.TRS(new Vector3(0, PaintedHeight, 0), Quaternion.Euler(PaintedPitch, 0, 0), new Vector3(1, 1, -1)).inverse;
            return Matrix4x4.Perspective(PaintedFov, PaintedAspect, 1, 200) * camera;
        }

        private static Mesh Ground()
        {
            const float wide = 90, high = 60;
            var ground = new Mesh { name = "Battlefield", hideFlags = HideFlags.HideAndDontSave };
            ground.vertices = new[] { new Vector3(-wide, 0, 3), new(wide, 0, 3), new(wide, 0, WallAt), new(-wide, 0, WallAt), new(-wide, high, WallAt), new(wide, high, WallAt) };
            ground.triangles = new[] { 0, 3, 2, 0, 2, 1, 3, 4, 5, 3, 5, 2 };
            ground.bounds = new Bounds(new Vector3(0, 20, 25), new Vector3(400, 200, 200));
            return ground;
        }

        private void Build(Vector3 right, Vector3 forward, Vector3 eye)
        {
            var n = list.Count;
            if (points.Length < n * 4) Grow(n + 64);
            for (var i = 0; i < n; i++)
            {
                order[i] = i;
                // shadows first, then from far to near
                depth[i] = list[i].Flat ? -1000 : -Vector3.Dot(list[i].At - eye, forward);
            }
            Array.Sort(depth, order, 0, n);
            for (var i = 0; i < n; i++) Quad(i, list[order[i]], right, forward, eye);
            for (var i = n * 4; i < points.Length; i++) points[i] = Vector3.zero;   // nothing left of the frame before
            mesh.vertices = points;
            mesh.uv = uvs;
            mesh.SetUVs(1, looks);
            mesh.colors = colours;
        }

        private void Quad(int i, in Figure f, Vector3 right, Vector3 forward, Vector3 eye)
        {
            var at = i * 4;
            var place = sheet.Place(f.Part);
            var wide = f.Size * sheet.WidthPerHeight(f.Part);
            Vector3 x, y, low;
            if (f.Flat) { x = Vector3.right * f.Size; y = Vector3.forward * (f.Size * .5f); low = f.At - (x + y) / 2; }
            else if (f.Along != Vector3.zero)
            {
                x = f.Along * f.Size;
                y = Vector3.Cross(forward, f.Along).normalized * (f.Size / 11);
                low = f.At - (x + y) / 2;
            }
            else
            {
                var angle = f.Lean * Mathf.Deg2Rad;
                Vector3 r = right * Mathf.Cos(angle) - Vector3.up * Mathf.Sin(angle), u = Vector3.up * Mathf.Cos(angle) + right * Mathf.Sin(angle);
                (x, y) = (r * wide, u * f.Size);
                var stands = sheet.Stands(f.Part);
                low = f.At - x * (f.Flip ? 1 - stands : stands);
                if (Array.IndexOf(sheet.Dust, f.Part) >= 0) low -= y / 2;
            }
            points[at] = low; points[at + 1] = low + x; points[at + 2] = low + x + y; points[at + 3] = low + y;
            float l = f.Flip ? place.xMax : place.xMin, r2 = f.Flip ? place.xMin : place.xMax;
            uvs[at] = new Vector2(l, place.yMin); uvs[at + 1] = new Vector2(r2, place.yMin);
            uvs[at + 2] = new Vector2(r2, place.yMax); uvs[at + 3] = new Vector2(l, place.yMax);
            var far = Mathf.Clamp01((Vector3.Dot(f.At - eye, forward) - 12) / 45);
            var look = new Vector4(f.Alpha, f.Bright, far * .45f, f.Side >= 0 ? 1 : 0);
            var colour = f.Side == 1 ? play.Far.Colour : play.Near.Colour;
            for (var c = 0; c < 4; c++) { looks[at + c] = look; colours[at + c] = colour; }
        }

        private void Grow(int quads)
        {
            points = new Vector3[quads * 4]; uvs = new Vector2[quads * 4]; looks = new Vector4[quads * 4]; colours = new Color[quads * 4];
            triangles = new int[quads * 6];
            for (var i = 0; i < quads; i++)
                (triangles[i * 6], triangles[i * 6 + 1], triangles[i * 6 + 2], triangles[i * 6 + 3], triangles[i * 6 + 4], triangles[i * 6 + 5]) = (i * 4, i * 4 + 3, i * 4 + 2, i * 4, i * 4 + 2, i * 4 + 1);
            if (depth.Length < quads) { depth = new float[quads]; order = new int[quads]; }
            if (mesh == null) { mesh = new Mesh { name = "Soldiers", hideFlags = HideFlags.HideAndDontSave }; mesh.MarkDynamic(); }
            mesh.Clear();
            mesh.vertices = points;
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(new Vector3(0, 5, 25), new Vector3(200, 60, 120));
            figures.sharedMesh = mesh;
        }

        private void OnDestroy()
        {
            if (mesh != null) DestroyImmediate(mesh);
        }
    }
}
