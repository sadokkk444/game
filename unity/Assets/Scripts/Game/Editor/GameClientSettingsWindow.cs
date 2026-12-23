// Game > Game Client Settings (#133): where the game client connects in the editor, or which recorded match it
// plays instead. Kept in EditorPrefs, per computer: changing them changes no file in the repo.
using Game.Client;
using UnityEditor;
using UnityEngine;

namespace Game.Client.EditorTools
{
    public sealed class GameClientSettingsWindow : EditorWindow
    {
        private const string UrlKey = "Game.ServerUrl";
        private const string RecordingKey = "Game.Recording";
        private const string SpeedKey = "Game.PlaybackSpeed";
        private const string StepKey = "Game.StepByStep";

        [InitializeOnLoadMethod]
        private static void Register() => GameClientSettings.Loader = LoadForPlay;

        /// <summary>The saved settings, unless a test set its own for this editor session.</summary>
        private static GameClientSettings LoadForPlay()
        {
            var recording = SessionState.GetString(GameClientSettings.TestRecordingKey, "");
            if (recording.Length > 0)
                return new GameClientSettings { Recording = AssetDatabase.LoadAssetAtPath<TextAsset>(recording), StepByStep = true };
            var url = SessionState.GetString(GameClientSettings.TestServerUrlKey, "");
            return url.Length > 0 ? new GameClientSettings { ServerUrl = url } : Load();
        }

        private static GameClientSettings Load() => new GameClientSettings
        {
            ServerUrl = EditorPrefs.GetString(UrlKey, GameClient.DefaultLocalServerUrl),
            Recording = AssetDatabase.LoadAssetAtPath<TextAsset>(EditorPrefs.GetString(RecordingKey, "")),
            PlaybackSpeed = EditorPrefs.GetFloat(SpeedKey, 1f),
            StepByStep = EditorPrefs.GetBool(StepKey, false),
        };

        [MenuItem("Game/Game Client Settings")]
        private static void Open() => GetWindow<GameClientSettingsWindow>("Game Client");

        [MenuItem("Game/Next Recorded Message")]
        private static void Next() => GameClient.Instance?.NextRecordedMessage();

        [MenuItem("Game/Next Recorded Message", true)]
        private static bool CanNext() => Application.isPlaying && GameClient.Instance != null && GameClient.Instance.PlayingRecording;

        private void OnGUI()
        {
            var settings = Load();
            EditorGUILayout.LabelField("Used when you press Play. A build always connects to the online server.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space();
            var url = EditorGUILayout.TextField("Server Url", settings.ServerUrl);
            EditorGUILayout.HelpBox("The local server: npm run server (port 8080, or PORT=8787 npm run server if Windows reserves 8080).", MessageType.None);
            EditorGUILayout.Space();
            var recording = (TextAsset)EditorGUILayout.ObjectField("Play a recording", settings.Recording, typeof(TextAsset), false);
            EditorGUILayout.HelpBox("With a recording, no server is used: a recorded match plays (Assets/Scripts/Game/Recordings). Empty: connect to the server.", MessageType.None);
            var speed = EditorGUILayout.Slider("Speed", settings.PlaybackSpeed, 0.1f, 20f);
            var step = EditorGUILayout.Toggle("Step by step", settings.StepByStep);
            if (url != settings.ServerUrl) EditorPrefs.SetString(UrlKey, url.Trim());
            if (recording != settings.Recording) EditorPrefs.SetString(RecordingKey, recording == null ? "" : AssetDatabase.GetAssetPath(recording));
            if (!Mathf.Approximately(speed, settings.PlaybackSpeed)) EditorPrefs.SetFloat(SpeedKey, speed);
            if (step != settings.StepByStep) EditorPrefs.SetBool(StepKey, step);
        }
    }
}
