// Planning (#136), as a plain list for now so a whole match can be played in the app: recruits, moves and
// attacks with the free units, the orders with the server's checks and win chances, and "I'm Done". Yusf's
// map and HUD take planning over (Assets/Map), with buildings, spells, pacts and the rest.
using System.Linq;
using Game.Client;
using Game.Net;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class PlanningScreen : GameScreen
    {
        private static readonly string[] UnitIds = { "infantry", "archer", "cavalry" };

        private readonly Label title;
        private readonly Label timer;
        private readonly Label resources;
        private readonly Label rebelNote;
        private readonly VisualElement lands;
        private readonly VisualElement orders;
        private readonly Label status;
        private readonly Label donePlayers;
        private readonly Button done;
        private string open;   // the land whose moves are shown

        public PlanningScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            title = Q<Label>("title");
            timer = Q<Label>("timer");
            resources = Q<Label>("resources");
            rebelNote = Q<Label>("rebelNote");
            lands = Q<VisualElement>("lands");
            orders = Q<VisualElement>("orders");
            status = Q<Label>("status");
            donePlayers = Q<Label>("donePlayers");
            done = Q<Button>("done");
            done.clicked += () => Client.SetDone(!Client.Done);
        }

        public override bool Shows(Step step) => step == Step.Planning;

        public override void OnShow() => open = null;

        public override void Refresh()
        {
            var state = Client?.View?.State;
            if (state == null) return;
            var me = state.Players?.FirstOrDefault(p => p.Id == Client.MyId);
            var options = Client.Checked?.Options;
            var stale = Client.Checked == null || Client.Checked.Stale;

            title.text = Texts.Get("planningTitle", ("n", state.Round));
            var left = options?.Left;
            resources.text = Texts.Get("resourcesLeft", ("a", left?.Attack ?? me?.Attack ?? 0), ("d", left?.Defence ?? me?.Defence ?? 0));
            UI.Show(rebelNote, me?.Rebel == true);
            rebelNote.text = Texts.Get("rebelPlan");

            lands.Clear();
            var mine = state.Governorates?.Where(g => g.Value.Owner == Client.MyId).OrderBy(g => Words.Land(g.Key)).ToList();
            foreach (var (id, land) in mine?.Select(g => (g.Key, g.Value)) ?? Enumerable.Empty<(string, GovernorateView)>())
                lands.Add(LandCard(id, land, options?.Governorates != null && options.Governorates.TryGetValue(id, out var o) ? o : null, stale));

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
                row.Add(UI.Button(Texts.Get("remove"), () => Client.RemoveOrder(index), "btn-small", "btn-secondary"));
                orders.Add(row);
            }

            done.text = Texts.Get(Client.Done ? "changeOrders" : "done");
            done.EnableInClassList("btn-secondary", Client.Done);
            status.text = Client.Done ? Texts.Get("doneWaiting") : "";
            donePlayers.text = Texts.Get("donePlayers", ("n", Client.DonePlayers?.Count ?? 0), ("total", state.Players?.Count ?? 0));
            Tick();
        }

        public override void Tick()
        {
            var endsAt = Client?.View?.State?.PhaseEndsAt ?? 0;
            timer.text = endsAt > 0 ? Texts.Get("seconds", ("s", SecondsLeft(endsAt))) : "";
        }

        private VisualElement LandCard(string id, GovernorateView land, GovernorateOptions options, bool stale)
        {
            var card = UI.Box("land-row");
            var head = UI.Box("row");
            var words = UI.Box("grow");
            words.Add(UI.Label(Words.Land(id), "land-name"));
            var units = Words.Units(land.Units);
            if (land.Recruiting != null && land.Recruiting.Total > 0) units += " · " + Texts.Get("training", ("units", Words.Units(land.Recruiting)));
            words.Add(UI.Label(units, "muted"));
            head.Add(words);

            if (options != null)
            {
                foreach (var unit in UnitIds)
                {
                    var most = unit == "infantry" ? options.Recruit?.Infantry : unit == "archer" ? options.Recruit?.Archer : options.Recruit?.Cavalry;
                    if (!(most > 0)) continue;
                    var u = unit;
                    var recruit = UI.Button(Texts.Get("recruitUnit", ("unit", Texts.Unit(u))), () => Client.AddOrder(new RecruitOrder { At = id, Unit = u, Count = 1 }), "btn-small", "btn-secondary");
                    recruit.SetEnabled(!stale);
                    head.Add(recruit);
                }
                var free = options.Free ?? new Units();
                if (free.Total > 0 && options.Targets?.Count > 0)
                {
                    var moves = UI.Button(Texts.Get("moves"), () => { open = open == id ? null : id; Refresh(); }, "btn-small", "btn-secondary");
                    moves.EnableInClassList("selected", open == id);
                    head.Add(moves);
                }
            }
            card.Add(head);

            if (open == id && options?.Targets != null)
            {
                var targets = UI.Box("row", "wrap", "targets");
                var free = options.Free ?? new Units();
                foreach (var target in options.Targets)
                {
                    var army = target.CavalryOnly ? new Units(0, 0, free.Cavalry) : new Units(free.Infantry, free.Archer, free.Cavalry);
                    var t = target;
                    var button = UI.Button(Texts.Get(t.Attack ? "attackTo" : "moveTo", ("at", Words.Land(t.At))), () =>
                    {
                        open = null;
                        Client.AddOrder(new MoveOrder { Path = t.Path, Units = army });
                    }, "btn-small", t.Attack ? "btn-attack" : "btn-secondary");
                    button.SetEnabled(!stale && t.Error == null && army.Total > 0);
                    targets.Add(button);
                }
                card.Add(targets);
                // A land that can't be picked says why, in words (a phone has no tooltips): docs/game-client.md.
                foreach (var blocked in options.Targets.Where(t => t.Error != null).GroupBy(t => t.Error))
                    card.Add(UI.Label(Texts.Get("targetsBlocked", ("lands", Texts.List(blocked.Select(t => Words.Land(t.At)))), ("reason", Texts.OrderError(blocked.Key))), "error-text"));
            }
            return card;
        }
    }
}
