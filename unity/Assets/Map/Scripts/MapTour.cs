// Only in the preview app (Game > Map > Build Android Map Preview, which sets MAP_TOUR; the game never has it): the camera goes
// round the map by itself, at the light level and at the high one, and then shows how fast this phone drew each view.
// A picture of the last screen is all we need from someone who tries it.
#if MAP_TOUR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Game.Map
{
    public sealed class MapTour : MonoBehaviour
    {
        private const float Settle = 1.5f, Measure = 5f;         // seconds per view: first let it settle, then count
        private static readonly (string name, bool wide, float size, Vector3 at, Vector3 look)[] Views =
        {
            ("Whole map", true, 6f, default, new Vector3(1.3f, 0.3f, 0.35f)),
            ("Zoomed in", true, 2.4f, default, new Vector3(-4.6f, 0.3f, 0.6f)),
            ("Forest", false, 35f, new Vector3(-6.25f, 2.65f, -1.95f), new Vector3(-6.95f, 0.36f, 1.6f)),
            ("Coast and sea", false, 35f, new Vector3(2.79f, 1.85f, -8.59f), new Vector3(1.35f, 0.31f, -5.24f)),
        };

        private readonly List<float> frames = new();
        private readonly StringBuilder report = new();
        private Camera cam;
        private MapDressing dressing;
        private Quaternion down;
        private int step = -1;
        private float since;
        private string line = "";
        private GUIStyle text;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin() => new GameObject("Map tour").AddComponent<MapTour>();

        private void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            cam = Camera.main;
            down = cam.transform.rotation;
            dressing = FindAnyObjectByType<MapDressing>();
            report.AppendLine($"{SystemInfo.deviceModel}, {SystemInfo.systemMemorySize} MB, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {Screen.width} x {Screen.height}");
            report.AppendLine($"Map ready in {dressing.BuildSeconds:0.00} s. This phone would get: {MapQuality.Suggested()}");
            Next();
        }

        private void Next()
        {
            step++;
            since = 0;
            frames.Clear();
            if (step >= 2 * Views.Length)
            {
                report.AppendLine("\nDone. Please send a picture of this screen.");
                Debug.Log("Map tour:\n" + report);
                return;
            }
            var level = step < Views.Length ? MapQuality.Level.Light : MapQuality.Level.High;
            if (step % Views.Length == 0)
            {
                MapQuality.Use(level, cam);
                Application.targetFrameRate = 120;             // as fast as the phone can, to see how much is left
                report.AppendLine($"\n{level}");
            }
            var view = Views[step % Views.Length];
            line = $"{level}: {view.name}  ({step + 1} of {2 * Views.Length})";
            cam.orthographic = view.wide;
            if (view.wide)
            {
                cam.orthographicSize = view.size;
                cam.transform.rotation = down;
                cam.transform.position = view.look - cam.transform.forward * 14f;
            }
            else
            {
                cam.fieldOfView = view.size;
                cam.transform.position = view.at;
                cam.transform.LookAt(view.look);
            }
        }

        private void Update()
        {
            if (step >= 2 * Views.Length) return;
            since += Time.unscaledDeltaTime;
            cam.transform.position += cam.transform.right * (0.12f * Time.unscaledDeltaTime);   // slowly on, so nothing stands still
            if (since > Settle) frames.Add(Time.unscaledDeltaTime);
            if (since < Settle + Measure) return;
            var sorted = frames.OrderBy(f => f).ToList();
            var (lands, props) = dressing.Triangles();
            report.AppendLine($"  {Views[step % Views.Length].name}: {frames.Count / frames.Sum():0} fps, slowest {1000 * sorted[(int)(sorted.Count * 0.95f)]:0} ms, {(lands + props) / 1000}k triangles");
            Next();
        }

        private void OnGUI()
        {
            text ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 30), wordWrap = false };
            var done = step >= 2 * Views.Length;
            var box = new Rect(Screen.safeArea.x + 20, 20, done ? Screen.width * 0.8f : Screen.width * 0.45f, done ? Screen.height - 40 : text.fontSize * 2);
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + 12, box.y + 6, box.width - 24, box.height - 12), done ? report.ToString() : line, text);
        }
    }
}
#endif
