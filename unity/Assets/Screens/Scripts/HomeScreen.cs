// Home (#136): the player's name and language, then play against bots, find a match, create a room, or join
// one with its code.
using System.Linq;
using Game.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class HomeScreen : GameScreen
    {
        private const string NameKey = "game.name";
        private const int MaxName = 16;

        private readonly TextField name;
        private readonly TextField code;
        private readonly VisualElement seatsChips;
        private readonly VisualElement modeChips;
        private readonly Button[] actions;
        private int seats = 4;
        private string mode = "solo";

        public HomeScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            name = Q<TextField>("name");
            name.maxLength = MaxName;
            name.value = PlayerPrefs.GetString(NameKey, "");
            code = Q<TextField>("code");
            code.maxLength = 8;
            seatsChips = Q<VisualElement>("seats");
            modeChips = Q<VisualElement>("mode");
            Q<Button>("language").clicked += () => Texts.Set(Texts.Lang == Lang.Ar ? Lang.En : Lang.Ar);
            var vsBots = Q<Button>("vsBots");
            var findMatch = Q<Button>("findMatch");
            var create = Q<Button>("createRoom");
            var join = Q<Button>("join");
            actions = new[] { vsBots, findMatch, create, join };
            vsBots.clicked += () => { if (TryName(out var n)) { Screens.AgainstBots = true; Client.PlayAgainstBots(n, seats); } };
            findMatch.clicked += () => { if (TryName(out var n)) { Screens.AgainstBots = false; Client.FindMatch(n); } };
            create.clicked += () => { if (TryName(out var n)) { Screens.AgainstBots = false; Client.CreateRoom(n, mode, seats); } };
            join.clicked += () =>
            {
                var c = code.value.Trim().ToUpperInvariant();
                if (c.Length == 0) { Screens.Toast(Texts.ServerError("room-not-found"), true); return; }
                if (TryName(out var n)) { Screens.AgainstBots = false; Client.JoinRoom(c, n); }
            };
        }

        public override bool Shows(Step step) => step == Step.Home;

        public override void Refresh()
        {
            UI.Chips(seatsChips, Enumerable.Range(2, 5).Select(n => (n.ToString(), n.ToString(), mode != "teams" || TeamSeats(n))), seats.ToString(), v => { seats = int.Parse(v); Refresh(); });
            UI.Chips(modeChips, new[] { ("solo", Texts.Get("modeSolo"), true), ("teams", Texts.Get("modeTeams"), true) }, mode, v =>
            {
                mode = v;
                if (mode == "teams" && !TeamSeats(seats)) seats = 4;
                Refresh();
            });
            var online = Client != null && Client.Connection == ConnectionState.Online;
            foreach (var button in actions) button.SetEnabled(online);
        }

        /// <summary>Teams are 2 vs 2, 3 vs 3 or 2 vs 2 vs 2 (design-v0.5.md, "Open points"): 4 or 6 seats.</summary>
        private static bool TeamSeats(int n) => n == 4 || n == 6;

        private bool TryName(out string value)
        {
            value = name.value.Trim();
            if (value.Length == 0 || value.Length > MaxName)
            {
                Screens.Toast(Texts.ServerError("bad-name"), true);
                return false;
            }
            PlayerPrefs.SetString(NameKey, value);
            PlayerPrefs.Save();
            return true;
        }
    }
}
