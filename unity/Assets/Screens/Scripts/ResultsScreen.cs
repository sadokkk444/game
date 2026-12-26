// The reveal and the round's results (#136): what Veyra saw, Draxen's change of order, then the battles and
// events of the round, and the ranking. The battle close-up and the map's animations are Yusf's (Assets/Battle,
// Assets/Map); this screen lists what happened.
using System.Linq;
using Game.Client;
using Game.Sound;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class ResultsScreen : GameScreen
    {
        private readonly Label title;
        private readonly Label timer;
        private readonly VisualElement items;
        private readonly VisualElement ranking;
        private readonly Label status;
        private int redirectSentRound = -1;
        private int sentMove;
        private string[] sentPath;
        private bool resendRedirect;   // the connection dropped after it was sent: it may not have arrived
        private RevealView revealAtDrop;

        public ResultsScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            title = Q<Label>("title");
            timer = Q<Label>("timer");
            items = Q<VisualElement>("items");
            ranking = Q<VisualElement>("ranking");
            status = Q<Label>("status");
        }

        public override bool Shows(Step step) => step == Step.Reveal || step == Step.Resolution || step == Step.RoundEnd;

        public override void Refresh()
        {
            if (Client?.View == null) return;
            items.Clear();
            if (Client.Step == Step.Reveal) ShowReveal();
            else ShowRound();

            ranking.Clear();
            var standings = Client.View.Ranking ?? new System.Collections.Generic.List<Game.Net.Standing>();
            for (var i = 0; i < standings.Count; i++)
            {
                var s = standings[i];
                var row = UI.Box("row", "player-row");
                row.Add(UI.Dot(Words.Colour(s.Player)));
                var words = UI.Box("grow");
                words.Add(UI.Label($"{i + 1}. {Words.Player(s.Player)}", "player-name"));
                words.Add(UI.Label(Texts.Get("landsCount", ("n", s.Governorates)) + " · " + Texts.Get("pointsCount", ("n", s.ControlPoints)), "muted"));
                row.Add(words);
                ranking.Add(row);
            }
            status.text = Client.Step == Step.Reveal ? "" : Texts.Get("waitingNextRound");
            Tick();
        }

        public override void OnConnectionChanged(ConnectionState state)
        {
            if (state == ConnectionState.Online || redirectSentRound < 0 || resendRedirect) return;
            resendRedirect = true;
            revealAtDrop = Client.Reveal;
        }

        public override void Tick()
        {
            var endsAt = Client?.Step == Step.Reveal ? Client.Reveal?.EndsAt ?? 0 : Client?.View?.State?.PhaseEndsAt ?? 0;
            timer.text = endsAt > 0 && SecondsLeft(endsAt) > 0 ? Texts.Get("seconds", ("s", SecondsLeft(endsAt))) : "";
        }

        private void ShowReveal()
        {
            var reveal = Client.Reveal;
            title.text = Texts.Get("revealTitle");
            items.Add(UI.Label(Texts.Get("revealNothing"), "muted"));

            foreach (var land in Client.View.Revealed ?? new System.Collections.Generic.List<Game.Net.RevealedLand>())
            {
                items.Add(UI.Label(Texts.Get("veyraSaw", ("at", Words.Land(land.At))), "item-title"));
                if (land.Orders == null || land.Orders.Count == 0) items.Add(UI.Label(Texts.Get("noOrdersThere"), "muted"));
                else foreach (var order in land.Orders) items.Add(UI.Label(Words.Order(order), "item"));
            }

            // With Draxen in the match, everyone's orders are shown (as each player may see them) before the battles.
            var mine = reveal?.Orders?.FirstOrDefault(o => o.PlayerId == Client.MyId)?.Orders;
            foreach (var seen in reveal?.Orders ?? new System.Collections.Generic.List<Game.Net.SeenOrders>())
            {
                if (seen.Orders == null || seen.Orders.Count == 0) continue;
                var head = UI.Box("row", "player-row");
                head.Add(UI.Dot(Words.Colour(seen.PlayerId)));
                head.Add(UI.Label(Words.Player(seen.PlayerId), "item-title", "grow"));
                items.Add(head);
                foreach (var order in seen.Orders) items.Add(UI.Label(Words.Order(order), "item"));
            }

            var redirects = reveal?.Redirects;
            if (redirects == null || redirects.Count == 0) return;
            // Back after a dropped connection, the server sends the reveal again: the change of order goes again in
            // case it never arrived (sending it again only replaces it).
            if (resendRedirect && Online && reveal.Round == redirectSentRound && !ReferenceEquals(reveal, revealAtDrop))
            {
                resendRedirect = false;
                Client.Redirect(sentMove, sentPath);
            }
            if (redirectSentRound == reveal.Round) { items.Add(UI.Label(Texts.Get("redirectSent"), "status")); return; }
            items.Add(UI.Label(Texts.Get("redirectHint"), "status"));
            foreach (var option in redirects)
            {
                var order = option.Move >= 0 && option.Move < Client.Orders.Count ? Words.Order(Client.Orders[option.Move])
                    : mine != null && option.Move >= 0 && option.Move < mine.Count ? Words.Order(mine[option.Move]) : "#" + (option.Move + 1);
                items.Add(UI.Label(order, "item"));
                var targets = UI.Box("row", "wrap", "targets");
                foreach (var target in option.Targets ?? new System.Collections.Generic.List<Game.Net.Target>())
                {
                    var move = option.Move;
                    var path = target.Path;
                    var button = UI.Button(Texts.Get("redirectTo", ("at", Words.Land(target.At))), () =>
                    {
                        if (!Online) return;
                        Client.Redirect(move, path);
                        redirectSentRound = reveal.Round;
                        sentMove = move;
                        sentPath = path;
                        resendRedirect = false;
                        Refresh();
                    }, "btn-small", target.Attack ? "btn-attack" : "btn-secondary").Heard(Sfx.OrderArmy);
                    button.SetEnabled(Online && target.Error == null);
                    targets.Add(button);
                }
                items.Add(targets);
            }
        }

        private void ShowRound()
        {
            var round = Client.LastRound;
            title.text = Texts.Get("resolutionTitle", ("n", round?.Round ?? Client.View.State?.Round ?? 0));
            if (round == null) return;

            if (round.Battles == null || round.Battles.Count == 0) items.Add(UI.Label(Texts.Get("noBattles"), "muted"));
            foreach (var battle in round.Battles ?? new System.Collections.Generic.List<Game.Net.Battle>())
            {
                items.Add(UI.Label(Words.Battle(battle), "item-title"));
                var sides = (battle.Sides ?? new System.Collections.Generic.List<Game.Net.BattleSide>())
                    .Select(s => Texts.Get("sideStrength", ("name", Words.Player(s.Player)), ("s", System.Math.Round(s.Strength, 1))));
                items.Add(UI.Label(string.Join(" · ", sides), "item"));
                items.Add(UI.Label(Texts.Get("wins", ("name", Words.Player(battle.Winner))), "item"));
                foreach (var loss in battle.Losses ?? new System.Collections.Generic.Dictionary<string, Game.Net.Units>())
                    if (loss.Value != null && loss.Value.Total > 0) items.Add(UI.Label(Texts.Get("lost", ("name", Words.Player(loss.Key)), ("units", Words.Units(loss.Value))), "muted"));
            }
            foreach (var e in round.Events ?? new System.Collections.Generic.List<Game.Net.MatchEvent>())
                items.Add(UI.Label(Words.Event(e), "item-event"));
            if (Client.Step == Step.RoundEnd) items.Add(UI.Label(Texts.Get("income"), "muted"));
        }
    }
}
