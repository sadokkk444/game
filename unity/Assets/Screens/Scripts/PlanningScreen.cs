// Planning, on the 3D map (#148): the camera is over the player's own lands, their towns and armies stand on them, and the small map in
// the corner goes from one town to another. The panel at the bottom is for the land the camera looks at: recruits, moves and attacks with
// the free units. A tap on another player's land shows what is known of it there. The orders are on the side, with the server's checks and
// win chances, and "I'm Done". Buildings, spells and pacts are still to come.
using System.Collections.Generic;
using System.Linq;
using Game.Client;
using Game.Map;
using Game.Net;
using Game.Sound;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class PlanningScreen : GameScreen
    {
        private static readonly string[] UnitIds = { "infantry", "archer", "cavalry" };
        private static bool shownHow;   // the hint goes with the first touch, until the app is opened again

        private readonly VisualElement free;
        private readonly Label title;
        private readonly Label timer;
        private readonly Label resources;
        private readonly Label rebelNote;
        private readonly Label hint;
        private readonly VisualElement panel;
        private readonly VisualElement orders;
        private readonly Label status;
        private readonly Label donePlayers;
        private readonly Button done;
        private readonly OwnLands towns;
        private readonly MapTouch touch;
        private string open;       // the land whose moves are shown
        private string tapped;     // another player's land under the last tap, or null
        private string inPanel;    // the land in the panel
        private string lookedAt;   // the land under the camera

        public PlanningScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            free = Q<VisualElement>("free");
            title = Q<Label>("title");
            timer = Q<Label>("timer");
            resources = Q<Label>("resources");
            rebelNote = Q<Label>("rebelNote");
            hint = Q<Label>("hint");
            panel = Q<VisualElement>("lands");
            orders = Q<VisualElement>("orders");
            status = Q<Label>("status");
            donePlayers = Q<Label>("donePlayers");
            done = Q<Button>("done");
            done.clicked += () => Client.SetDone(!Client.Done);
            towns = new OwnLands(Q<VisualElement>("signs"), Q<VisualElement>("small"), root.Query(className: "map-panel").ToList(), () => Screens.Map.View, land => { ScreenSounds.Play(Sfx.LandTap); GoTo(land); });
            touch = new MapTouch(Q<VisualElement>("touch"), () => Screens.Map.View, Touched, Tap);
            free.RegisterCallback<GeometryChangedEvent>(_ => ShowMap());
        }

        public override bool Shows(Step step) => step == Step.Planning;

        public override bool OnMap => true;

        public override void OnShow()
        {
            (open, tapped) = (null, null);
            touch.Forget();
        }

        public override void OnMapReady() => ShowMap();

        private static MatchStateView State => Client?.View?.State;

        public override void Refresh()
        {
            var state = State;
            if (state == null) return;
            var me = state.Players?.FirstOrDefault(p => p.Id == Client.MyId);
            var stale = Client.Checked == null || Client.Checked.Stale;

            title.text = Texts.Get("planningTitle", ("n", state.Round));
            var left = Client.Checked?.Options?.Left;
            resources.text = Texts.Get("resourcesLeft", ("a", left?.Attack ?? me?.Attack ?? 0), ("d", left?.Defence ?? me?.Defence ?? 0));
            UI.Show(rebelNote, me?.Rebel == true);
            rebelNote.text = Texts.Get("rebelPlan");
            hint.text = Texts.Get("ownLandsHint");
            ShowMap();
            ShowLand();

            orders.Clear();
            orders.EnableInClassList("stale", stale);
            var list = Client.Orders;
            if (list.Count == 0) orders.Add(UI.Label(Texts.Get("noOrders"), "muted"));
            for (var i = 0; i < list.Count; i++)
            {
                var index = i;
                var row = UI.Box("row", "order-row");
                var words = UI.Box("grow");
                words.Add(UI.Label(Words.Order(list[i]), "order-text"));
                var error = Client.Checked?.Results != null && i < Client.Checked.Results.Length ? Client.Checked.Results[i] : null;
                if (error != null) words.Add(UI.Label(Texts.OrderError(error), "error-text"));
                var chance = Client.Checked?.Details != null && i < Client.Checked.Details.Count ? Client.Checked.Details[i]?.WinChance : null;
                if (chance.HasValue) words.Add(UI.Label(Texts.Get("winChance", ("p", System.Math.Round(chance.Value * 100))), "muted"));
                row.Add(words);
                row.Add(UI.Button("×", () => Client.RemoveOrder(index), "btn-small", "order-remove").Heard(Sfx.UiBack));
                orders.Add(row);
            }

            done.text = Texts.Get(Client.Done ? "changeOrders" : "done");
            done.EnableInClassList("again", Client.Done);
            done.Heard(Client.Done ? Sfx.UiBack : Sfx.UiConfirm);
            status.text = Client.Done ? Texts.Get("doneWaiting") : "";
            UI.Show(status, Client.Done);
            donePlayers.text = Texts.Get("donePlayers", ("n", Client.DonePlayers?.Count ?? 0), ("total", state.Players?.Count ?? 0));
            Tick();
        }

        public override void Tick()
        {
            var endsAt = State?.PhaseEndsAt ?? 0;
            timer.text = endsAt > 0 ? Texts.Get("seconds", ("s", SecondsLeft(endsAt))) : "";
        }

        public override void EveryFrame()
        {
            towns.EveryFrame();
            if (Screens.Map.View is not { } map || map.Current == lookedAt) return;
            lookedAt = map.Current;       // the camera went to another land: the panel is for that one now
            Look(null);
        }

        // ------------------------------------------------------------ the map

        private static List<string> Mine() => State?.Governorates?.Where(g => g.Value.Owner == Client.MyId).Select(g => g.Key).OrderBy(id => id, System.StringComparer.Ordinal).ToList() ?? new List<string>();

        private void ShowMap()
        {
            var (map, state, part) = (Screens.Map.View, State, free.worldBound);
            UI.Show(hint, map != null && !shownHow && Mine().Count > 1);
            if (map == null || state == null || Screens.Current != this || free.panel == null || !(part.width > 0) || !(part.height > 0)) return;
            Screens.Map.ShowMatch(state, true);
            map.Chosen = tapped;
            map.Stay(Mine(), state.Players?.FirstOrDefault(p => p.Id == Client.MyId)?.Capital, MapStage.ToMap(free, part));
            towns.Show(state.Governorates.Where(g => MapStage.IsSeen(g.Value)).Select(g =>
                new TownSign(g.Key, Words.Land(g.Key), g.Value.Units.Total, MapStage.IsCapital(state, g.Key), g.Value.Owner == Client.MyId, MapStage.ColourOf(g.Value.Owner))));
        }

        private void Touched()
        {
            shownHow = true;
            UI.Show(hint, false);
        }

        // One of the player's own lands: down to it. Any other: what is known of it.
        private void Tap(Vector2 place)
        {
            var map = Screens.Map.View;
            var land = map == null ? null : map.LandAt(MapStage.ToMap(free, place));
            if (land == null) return;
            ScreenSounds.Play(Sfx.LandTap);
            lookedAt = map.Current;       // the finger may have stopped it on the way to another one
            if (Mine().Contains(land)) GoTo(land);
            else Look(land);
        }

        private void GoTo(string land)
        {
            Touched();
            Screens.Map.View.FlyTo(land);
            Look(null);
        }

        private void Look(string land)
        {
            tapped = land;
            Screens.Map.View.Chosen = land;
            ShowLand();
        }

        // ------------------------------------------------------------ the land in the panel

        private void ShowLand()
        {
            var state = State;
            var mine = Mine();
            // Before the map is there: the capital.
            inPanel = tapped ?? Screens.Map.View?.Current ?? mine.OrderByDescending(id => state != null && MapStage.IsCapital(state, id)).FirstOrDefault();
            panel.Clear();
            UI.Show(panel, inPanel != null);
            if (inPanel == null || state?.Governorates == null || !state.Governorates.TryGetValue(inPanel, out var land)) return;
            var options = Client.Checked?.Options;
            if (land.Owner == Client.MyId) OwnLand(inPanel, land, options?.Governorates != null && options.Governorates.TryGetValue(inPanel, out var o) ? o : null, Client.Checked == null || Client.Checked.Stale);
            else OtherLand(inPanel, land);
        }

        private void OtherLand(string id, GovernorateView land)
        {
            panel.Add(UI.Label(Words.Land(id), "map-land"));
            var known = Words.LandInfo(id) + " · " + (land.Owner == null ? Texts.Get("freeLand") : Texts.Get("ownedBy", ("name", Words.Player(land.Owner))));
            if (land.Units?.Total > 0) known += " · " + Words.Units(land.Units);
            else if (land.Size != null) known += " · " + Texts.Size(land.Size);
            panel.Add(UI.Label(known, "map-land-info"));
        }

        private void OwnLand(string id, GovernorateView land, GovernorateOptions options, bool stale)
        {
            var head = UI.Box("row", "wrap");
            var words = UI.Box("grow", "plan-land-words");
            words.Add(UI.Label(Words.Land(id), "map-land"));
            var units = Words.Units(land.Units);
            if (land.Recruiting != null && land.Recruiting.Total > 0) units += " · " + Texts.Get("training", ("units", Words.Units(land.Recruiting)));
            words.Add(UI.Label(units, "map-land-info"));
            head.Add(words);

            if (options != null)
            {
                foreach (var unit in UnitIds)
                {
                    var most = unit == "infantry" ? options.Recruit?.Infantry : unit == "archer" ? options.Recruit?.Archer : options.Recruit?.Cavalry;
                    if (!(most > 0)) continue;
                    var u = unit;
                    var recruit = UI.Button(Texts.Get("recruitUnit", ("unit", Texts.Unit(u))), () => Client.AddOrder(new RecruitOrder { At = id, Unit = u, Count = 1 }), "btn-small", "btn-secondary").Heard(Sfx.OrderRecruit);
                    recruit.SetEnabled(!stale);
                    head.Add(recruit);
                }
                var ready = options.Free ?? new Units();
                if (ready.Total > 0 && options.Targets?.Count > 0)
                {
                    var moves = UI.Button(Texts.Get("moves"), () => { open = open == id ? null : id; ShowLand(); }, "btn-small", "btn-secondary");
                    moves.EnableInClassList("selected", open == id);
                    head.Add(moves);
                }
            }
            panel.Add(head);
            if (open == id && options?.Targets != null) Targets(options, stale);
        }

        private void Targets(GovernorateOptions options, bool stale)
        {
            var targets = UI.Box("row", "wrap", "targets");
            var ready = options.Free ?? new Units();
            foreach (var target in options.Targets)
            {
                var army = target.CavalryOnly ? new Units(0, 0, ready.Cavalry) : new Units(ready.Infantry, ready.Archer, ready.Cavalry);
                var t = target;
                var button = UI.Button(Texts.Get(t.Attack ? "attackTo" : "moveTo", ("at", Words.Land(t.At))), () =>
                {
                    open = null;
                    Client.AddOrder(new MoveOrder { Path = t.Path, Units = army });
                }, "btn-small", t.Attack ? "btn-attack" : "btn-secondary").Heard(Sfx.OrderArmy);
                button.SetEnabled(!stale && t.Error == null && army.Total > 0);
                targets.Add(button);
            }
            panel.Add(targets);
            // A land that can't be picked says why, in words (a phone has no tooltips): docs/game-client.md.
            foreach (var blocked in options.Targets.Where(t => t.Error != null).GroupBy(t => t.Error))
                panel.Add(UI.Label(Texts.Get("targetsBlocked", ("lands", Texts.List(blocked.Select(t => Words.Land(t.At)))), ("reason", Texts.OrderError(blocked.Key))), "error-text"));
        }
    }
}
