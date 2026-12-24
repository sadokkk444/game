// Only in the preview app (Game > Map > Build Android Map Preview, which sets MAP_TOUR; the game never has it): the camera goes
// round the map by itself, at the light level and at the high one, and then shows how fast this phone drew each view.
// A picture of the last screen is all we need from someone who tries it.
#if MAP_TOUR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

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

        private const int SmoothFrames = 30;                     // so many quick frames in a row, and the start is over
        private const float Quick = 0.06f, Patience = 30f;       // seconds

        private readonly List<float> frames = new();
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private double cardTime, mainTime;
        private int timed;
        private float entering;                                  // the slowest frame while a view settles
        private bool starting = true;
        private float splash = -1, startSlowest, startSlow;
        private int quickInARow, startSlowCount;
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
            var opened = PlayerPrefs.GetInt("map.tour.opened", 0) + 1;
            PlayerPrefs.SetInt("map.tour.opened", opened);
            PlayerPrefs.Save();
            report.AppendLine($"Map ready in {dressing.BuildSeconds:0.00} s. This phone would get: {MapQuality.Suggested()}. Opened {opened} times");
            MapQuality.Use(MapQuality.Level.Light, cam);
            Application.targetFrameRate = 120;
            line = "Starting";
        }

        // From the end of Unity's logo until the map moves smoothly: what a player waits for, measured apart from the views.
        private void Starting()
        {
            if (!SplashScreen.isFinished) return;
            if (splash < 0) { splash = Time.realtimeSinceStartup; return; }
            var frame = Time.unscaledDeltaTime;
            startSlowest = Mathf.Max(startSlowest, frame);
            if (frame > Quick) { quickInARow = 0; startSlowCount++; startSlow += frame; }
            else quickInARow++;
            var waited = Time.realtimeSinceStartup - splash;
            if (quickInARow < SmoothFrames && waited < Patience) return;
            report.AppendLine($"Start: logo until {splash:0.0} s, smooth {waited:0.0} s later; {startSlowCount} slow frames, {startSlow:0.0} s in all, slowest {1000 * startSlowest:0} ms");
            starting = false;
            Next();
        }

        private void Next()
        {
            step++;
            since = entering = 0;
            (cardTime, mainTime, timed) = (0, 0, 0);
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
            if (starting) { Starting(); return; }
            if (step >= 2 * Views.Length) return;
            since += Time.unscaledDeltaTime;
            if (since <= Settle) entering = Mathf.Max(entering, Time.unscaledDeltaTime);
            FrameTimingManager.CaptureFrameTimings();
            if (since > Settle && FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                cardTime += timing[0].gpuFrameTime;
                mainTime += timing[0].cpuMainThreadFrameTime;
                timed++;
            }
            cam.transform.position += cam.transform.right * (0.12f * Time.unscaledDeltaTime);   // slowly on, so nothing stands still
            if (since > Settle) frames.Add(Time.unscaledDeltaTime);
            if (since < Settle + Measure) return;
            var sorted = frames.OrderBy(f => f).ToList();
            var (lands, props) = dressing.Triangles();
            report.AppendLine($"  {Views[step % Views.Length].name}: {frames.Count / frames.Sum():0} fps, slowest {1000 * sorted[(int)(sorted.Count * 0.95f)]:0} ms, on entering {1000 * entering:0} ms; graphics {cardTime / Mathf.Max(1, timed):0.0} ms, code {mainTime / Mathf.Max(1, timed):0.0} ms; {(lands + props) / 1000}k triangles");
            Next();
        }

        private void OnGUI()
        {
            text ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 34), wordWrap = false };
            var done = step >= 2 * Views.Length;
            var box = new Rect(Screen.safeArea.x + 20, 20, done ? Screen.width * 0.9f : Screen.width * 0.45f, done ? Screen.height - 40 : text.fontSize * 2);
            GUI.color = new Color(0, 0, 0, 0.75f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + 12, box.y + 6, box.width - 24, box.height - 12), done ? report.ToString() : line, text);
        }
    }
}
#endif
