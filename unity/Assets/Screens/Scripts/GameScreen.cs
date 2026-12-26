// The base of every 2D screen (#136), and small helpers to build their dynamic parts. A screen reads
// GameClient, shows it, and calls its methods; ScreensController picks which screen is shown.
using System;
using System.Collections.Generic;
using Game.Client;
using Game.Sound;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public abstract class GameScreen
    {
        protected readonly ScreensController Screens;
        public readonly VisualElement Root;

        protected static GameClient Client => GameClient.Instance;

        protected GameScreen(ScreensController screens, VisualElement root)
        {
            Screens = screens;
            Root = root;
        }

        /// <summary>True for the steps this screen shows (docs/game-client.md, "Steps").</summary>
        public abstract bool Shows(Step step);

        /// <summary>True for a screen that lies on the 3D map: the map is drawn under it (ScreensController.Map).</summary>
        public virtual bool OnMap => false;

        /// <summary>The map has just been loaded, while this screen is shown.</summary>
        public virtual void OnMapReady() { }

        /// <summary>Called when the screen appears.</summary>
        public virtual void OnShow() { }

        /// <summary>Shows the game client's state again: after any change, and when the language changes.</summary>
        public abstract void Refresh();

        /// <summary>About five times a second while shown: timers.</summary>
        public virtual void Tick() { }

        /// <summary>Every frame while shown: what follows the map as it moves.</summary>
        public virtual void EveryFrame() { }

        /// <summary>The connection changed. Every screen hears it, shown or not: a screen that sent something just
        /// before a drop sends it again when the server is back (the message may not have arrived).</summary>
        public virtual void OnConnectionChanged(ConnectionState state) { }

        /// <summary>A server error while this screen is shown. True if the screen handled it: no error toast.</summary>
        public virtual bool OnServerError(string code) => false;

        /// <summary>Messages reach the server only now: GameClient drops what is sent while offline, so a screen
        /// turns its buttons off.</summary>
        protected static bool Online => Client != null && Client.Connection == ConnectionState.Online;

        protected T Q<T>(string name) where T : VisualElement =>
            Root.Q<T>(name) ?? throw new InvalidOperationException($"{GetType().Name}: no element named '{name}' in its UXML");

        protected static long SecondsLeft(long endsAt) =>
            Client == null || endsAt <= 0 ? 0 : Math.Max(0, (long)Math.Ceiling((endsAt - Client.ServerNow) / 1000.0));
    }

    public static class UI
    {
        public static Label Label(string text, params string[] classes)
        {
            var label = new Label(text) { enableRichText = false };   // a player's name is shown as typed (#137)
            foreach (var c in classes) label.AddToClassList(c);
            return label;
        }

        public static Button Button(string text, Action onClick, params string[] classes)
        {
            var button = new Button { text = text, enableRichText = false };
            Listen(button);
            button.clicked += onClick;
            foreach (var c in classes) button.AddToClassList(c);
            return button;
        }

        /// <summary>From now on the button is heard when it is pressed. Before anything else is done with the press: that may take the button
        /// away.</summary>
        internal static void Listen(Button button) => button.clicked += () => ScreenSounds.Press(button);

        /// <summary>What is heard when it is pressed, in place of the soft click.</summary>
        internal static Button Heard(this Button button, Sfx sound)
        {
            button.userData = sound;
            return button;
        }

        public static VisualElement Box(params string[] classes)
        {
            var box = new VisualElement();
            foreach (var c in classes) box.AddToClassList(c);
            return box;
        }

        /// <summary>A coloured dot for a player: USS classes player-0 to player-5 (data-format.md, colours).</summary>
        public static VisualElement Dot(int colour) => Box("dot", colour >= 0 ? $"player-{colour % 6}" : "player-none");

        public static void Show(VisualElement element, bool show) => element.EnableInClassList("hidden", !show);

        /// <summary>A row of choices, one of them selected.</summary>
        public static void Chips(VisualElement container, IEnumerable<(string value, string text, bool enabled)> options, string selected, Action<string> onPick)
        {
            container.Clear();
            foreach (var (value, text, enabled) in options)
            {
                var chip = Button(text, () => onPick(value), "chip");
                chip.EnableInClassList("selected", value == selected);
                chip.SetEnabled(enabled);
                container.Add(chip);
            }
        }
    }
}
