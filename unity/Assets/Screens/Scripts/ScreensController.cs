// The app's 2D screens (#136): home, room, questions, results, and the split, the capital and planning on the 3D map (MapStage).
// One UI Toolkit document in the Boot scene; GameClient.Step says which screen is shown (docs/game-client.md).
//
// Arabic: Unity 6's Advanced Text Generator joins the letters and lays them out right to left (Project
// Settings > UI Toolkit; Screens.uss sets -unity-text-generator). The fonts are made here at start from the
// two Noto files, Arabic and Latin, each the other's fallback, so no generated font file is kept in git.
using System.Collections.Generic;
using System.Linq;
using Game.Client;
using Game.Net;
using Game.Sound;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using TextElement = UnityEngine.UIElements.TextElement;

namespace Game.Screens
{
    [DefaultExecutionOrder(100)]   // after the map has moved: the towns' names go with it in the same frame
    public sealed class ScreensController : MonoBehaviour
    {
        [SerializeField] private PanelSettings panelSettings;
        [SerializeField] private VisualTreeAsset layout;
        [SerializeField] private Font latinFont;
        [SerializeField] private Font arabicFont;

        private const float TickSeconds = 0.2f;
        private const long ToastMs = 3500;
        private const int ToastsKept = 3;

        public static ScreensController Instance { get; private set; }

        /// <summary>The panel the screens are drawn on (a copy of Screens.asset, so nothing changes the asset).</summary>
        public PanelSettings Panel { get; private set; }
        public VisualElement Root { get; private set; }
        public GameScreen Current { get; private set; }
        public MapStage Map { get; private set; }
        public ScreenSounds Sounds { get; private set; }

        /// <summary>The player chose "Play against bots": the room is theirs alone, with no code to share.</summary>
        public bool AgainstBots { get; set; }
        /// <summary>The last question asked, kept after it closes, to show its right answer.</summary>
        public QuestionView LastQuestion { get; private set; }
        public bool LastQuestionWasSplit { get; private set; }

        private readonly List<GameScreen> screens = new();
        private readonly Dictionary<TextElement, string> keys = new();
        private UIDocument document;
        private FontAsset latin;
        private FontAsset arabic;
        private VisualElement banner;
        private Label bannerText;
        private VisualElement toasts;
        private VisualElement modal;
        private float nextTick;
        private GameClient subscribed;
        private Rect safeArea;
        private Vector2Int screenSize;

        private void Awake()
        {
            Instance = this;
            Map = new MapStage(OnMapReady);
            Panel = Instantiate(panelSettings);
            latin = latinFont != null ? FontAsset.CreateFontAsset(latinFont) : null;
            arabic = arabicFont != null ? FontAsset.CreateFontAsset(arabicFont) : null;
            var text = Panel.textSettings != null ? Instantiate(Panel.textSettings) : ScriptableObject.CreateInstance<PanelTextSettings>();
            text.fallbackFontAssets = new List<FontAsset> { latin, arabic }.Where(f => f != null).ToList();
            Panel.textSettings = text;

            var holder = new GameObject("Screens document");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            document = holder.AddComponent<UIDocument>();
            document.panelSettings = Panel;
            document.visualTreeAsset = layout;
            holder.SetActive(true);

            document.rootVisualElement.AddToClassList("unity-ui-document__root");   // fills the screen (Screens.uss)
            Root = document.rootVisualElement.Q("screens");
            foreach (var element in Root.Query<TextElement>(className: "t").ToList()) keys[element] = element.text;
            // No rich text anywhere: a player's name is shown as typed, so "<size=99>" in it changes nothing (#137).
            // UI.Label and UI.Button do the same for what the screens add.
            foreach (var element in Root.Query<TextElement>().ToList()) element.enableRichText = false;
            banner = Root.Q("banner");
            bannerText = Root.Q<Label>("bannerText");
            toasts = Root.Q("toasts");
            modal = Root.Q("updateModal");
            foreach (var button in Root.Query<Button>().ToList()) UI.Listen(button);   // UI.Button does the same for what the screens add
            _ = new SoundSwitches(Root, text => Toast(text));
            Root.Q<Button>("updateOk").clicked += () => UI.Show(modal, false);

            screens.Add(new HomeScreen(this, Root.Q("home")));
            screens.Add(new RoomScreen(this, Root.Q("room")));
            var question = new QuestionScreen(this, Root.Q("question"));
            screens.Add(question);
            Sounds = new ScreenSounds(question);
            screens.Add(new PickScreen(this, Root.Q("pick")));
            screens.Add(new PlanningScreen(this, Root.Q("planning")));
            screens.Add(new ResultsScreen(this, Root.Q("results")));
            screens.Add(new MatchOverScreen(this, Root.Q("matchOver")));
            foreach (var screen in screens) UI.Show(screen.Root, false);

            Texts.Changed += ApplyLanguage;
            ApplyLanguage();
        }

        private void Start()
        {
            Subscribe(GameClient.Instance);
            ShowStep(GameClient.Instance != null ? GameClient.Instance.Step : Step.Home);
            UpdateBanner();
        }

        private void Update()
        {
            if (subscribed != GameClient.Instance) { Subscribe(GameClient.Instance); ShowStep(GameClient.Instance?.Step ?? Step.Home); }
            FitSafeArea();
            Current?.EveryFrame();
            Sounds.EveryFrame();
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + TickSeconds;
            Current?.Tick();
            UpdateBanner();
        }

        private void OnDestroy()
        {
            Texts.Changed -= ApplyLanguage;
            Subscribe(null);
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ what the screens share

        public VisualElement Toast(string text, bool error = false)
        {
            if (string.IsNullOrEmpty(text) || toasts == null) return null;
            if (error) ScreenSounds.Play(Sfx.UiError);
            while (toasts.childCount >= ToastsKept) toasts.RemoveAt(0);
            var toast = UI.Label(text, "toast");
            toast.pickingMode = PickingMode.Ignore;
            toast.EnableInClassList("toast--error", error);
            toasts.Add(toast);
            toast.schedule.Execute(() => toast.RemoveFromHierarchy()).StartingIn(ToastMs);
            return toast;
        }

        /// <summary>Draws the screens into a texture instead of the screen (the screenshot test).</summary>
        public void RenderTo(RenderTexture texture)
        {
            Panel.targetTexture = texture;
            screenSize = default;   // fits the safe area again
        }

        public void RefreshCurrent() => Current?.Refresh();

        // ------------------------------------------------------------ the notch

        /// <summary>The app draws under the notch and the rounded corners (Android "render outside safe area"):
        /// the screens, the toasts and the banner's text keep inside Screen.safeArea, and the paper colour fills the rest.</summary>
        private void FitSafeArea()
        {
            var area = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (area == safeArea && size == screenSize) return;
            // Pixels to the panel's units, once the panel has its size. A panel drawn into a texture (the
            // screenshot test) has no notch.
            var width = Root.resolvedStyle.width;
            var drawn = Panel.targetTexture != null;
            if (!drawn && (size.x <= 0 || float.IsNaN(width) || width <= 0)) return;
            safeArea = area;
            screenSize = size;
            var scale = drawn ? 0f : width / size.x;
            var left = area.xMin * scale;
            var right = (size.x - area.xMax) * scale;
            var top = (size.y - area.yMax) * scale;   // Screen.safeArea starts at the bottom left
            var bottom = area.yMin * scale;
            foreach (var screen in screens)
            {
                screen.Root.style.left = left;
                screen.Root.style.right = right;
                screen.Root.style.top = top;
                screen.Root.style.bottom = bottom;
            }
            toasts.style.left = left;
            toasts.style.right = right;
            toasts.style.bottom = bottom + 24f;   // Screens.uss: .toasts bottom
            banner.style.paddingLeft = left + 8f;   // Screens.uss: .banner padding
            banner.style.paddingRight = right + 8f;
            banner.style.paddingTop = top + 8f;
        }

        // ------------------------------------------------------------ language

        private void ApplyLanguage()
        {
            Root.languageDirection = Texts.Rtl ? LanguageDirection.RTL : LanguageDirection.LTR;
            Root.EnableInClassList("rtl", Texts.Rtl);
            var font = Texts.Rtl ? arabic ?? latin : latin ?? arabic;
            if (font != null) Root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(font));
            foreach (var pair in keys) pair.Key.text = Texts.Get(pair.Value);
            toasts?.Clear();   // written in the other language
            Current?.Refresh();
            UpdateBanner();
        }

        // ------------------------------------------------------------ the game client's events

        private void Subscribe(GameClient client)
        {
            if (subscribed == client) return;
            if (subscribed != null)
            {
                subscribed.StepChanged -= ShowStep;
                subscribed.ConnectionChanged -= OnConnection;
                subscribed.Error -= OnError;
                subscribed.UpdateRequired -= OnUpdateRequired;
                subscribed.QuickChat -= OnQuickChat;
                subscribed.PlayerConnection -= OnPlayerConnection;
                subscribed.QuestionOpened -= OnQuestionOpened;
                subscribed.QuestionClosed -= OnQuestionClosed;
                subscribed.RoundEnded -= OnRoundEnded;
                subscribed.RoomChanged -= RefreshCurrent;
                subscribed.ViewChanged -= RefreshCurrent;
                subscribed.PlanningChanged -= RefreshCurrent;
                subscribed.DonePlayersChanged -= RefreshCurrent;
                subscribed.RevealOpened -= RefreshCurrent;
                subscribed.RoundResolved -= RefreshCurrent;
                subscribed.MatchOver -= RefreshCurrent;
            }
            subscribed = client;
            Sounds?.Follow(client);
            if (client == null) return;
            client.StepChanged += ShowStep;
            client.ConnectionChanged += OnConnection;
            client.Error += OnError;
            client.UpdateRequired += OnUpdateRequired;
            client.QuickChat += OnQuickChat;
            client.PlayerConnection += OnPlayerConnection;
            client.QuestionOpened += OnQuestionOpened;
            client.QuestionClosed += OnQuestionClosed;
            client.RoundEnded += OnRoundEnded;
            client.RoomChanged += RefreshCurrent;
            client.ViewChanged += RefreshCurrent;
            client.PlanningChanged += RefreshCurrent;
            client.DonePlayersChanged += RefreshCurrent;
            client.RevealOpened += RefreshCurrent;
            client.RoundResolved += RefreshCurrent;
            client.MatchOver += RefreshCurrent;
        }

        private void ShowStep(Step step)
        {
            var next = screens.FirstOrDefault(s => s.Shows(step)) ?? screens[0];
            if (step == Step.Home) AgainstBots = false;
            else Map.Load();   // from the waiting room on, so that it is ready for the first pick
            if (next != Current)
            {
                if (Current != null) UI.Show(Current.Root, false);
                Current = next;
                UI.Show(Current.Root, true);
                Root.EnableInClassList("planning", Current is PlanningScreen);
                Map.Show(Current.OnMap, Panel, Root);
                Current.OnShow();
            }
            Current.Refresh();
        }

        private void OnMapReady()
        {
            if (this == null || Current == null) return;
            Map.Show(Current.OnMap, Panel, Root);
            if (!Current.OnMap) return;
            Current.OnMapReady();
            Current.Refresh();
        }

        private void OnConnection(ConnectionState state)
        {
            foreach (var screen in screens) screen.OnConnectionChanged(state);
            UpdateBanner();
            RefreshCurrent();
        }

        private void UpdateBanner()
        {
            var client = GameClient.Instance;
            var show = client != null && !client.PlayingRecording && client.Connection != ConnectionState.Online;
            UI.Show(banner, show);
            if (show) bannerText.text = Texts.Get(client.Connection == ConnectionState.Connecting && client.Room == null ? "connecting" : "reconnecting");
        }

        private void OnError(string code)
        {
            if (code == "old-app") return;   // UpdateRequired opens its own box
            // Still home: playing against bots, finding a match or joining failed, so no room is open.
            if (GameClient.Instance != null && GameClient.Instance.Step == Step.Home) AgainstBots = false;
            if (Current != null && Current.OnServerError(code)) return;
            Toast(Texts.ServerError(code), true);
        }

        private void OnUpdateRequired() => UI.Show(modal, true);

        private void OnQuickChat(ChatLine line)
        {
            Toast(Texts.Get("chatSays", ("name", Words.Player(line.From)), ("phrase", Texts.QuickChat(line.Phrase))));
            RefreshCurrent();
        }

        private void OnPlayerConnection(string playerId, bool connected) =>
            Toast(Texts.Get(connected ? "playerBack" : "playerLeft", ("name", Words.Player(playerId))));

        private void OnQuestionOpened()
        {
            LastQuestion = GameClient.Instance.Question;
            // The step is not yet updated when this event comes: the match's phase says it (a tie-break question
            // comes in the 'finished' phase).
            LastQuestionWasSplit = GameClient.Instance.View?.State?.Phase == "split";
            RefreshCurrent();
        }

        private void OnQuestionClosed()
        {
            var result = GameClient.Instance.LastAnswer;
            if (result != null && !LastQuestionWasSplit)   // the split shows it on its own screen
                Toast(Texts.Get("answerWas", ("answer", Words.Answer(LastQuestion, result.Answer))) + "\n" + Texts.Get("correctList", ("names", Words.Players(result.Correct))));
            RefreshCurrent();
        }

        private void OnRoundEnded(IReadOnlyList<MatchEvent> events)
        {
            foreach (var e in events ?? new List<MatchEvent>()) Toast(Words.Event(e));
            RefreshCurrent();
        }
    }
}
