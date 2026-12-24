// The split's picks and the capital, on the 3D map: the lands wear their owners' colours, the ones that may be picked glow, a
// tap chooses a land and shows its name, and a button confirms it. The lands that may be picked come from the server
// (View.Pickable). The screen's panels lie around the element "free"; the map is framed inside it.
using System.Linq;
using Game.Client;
using Game.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class PickScreen : GameScreen
    {
        private readonly VisualElement touch;
        private readonly VisualElement free;
        private readonly VisualElement players;
        private readonly Label tag;
        private readonly Label title;
        private readonly Label timer;
        private readonly Label result;
        private readonly Label status;
        private readonly Label landName;
        private readonly Label landInfo;
        private readonly Button choose;
        private string chosen;         // the land under the last tap
        private bool myTurn;
        private string capitalSent;
        private bool resendCapital;    // the connection dropped after it was sent: it may not have arrived
        private PlayerView viewAtDrop;

        public PickScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            touch = Q<VisualElement>("touch");
            free = Q<VisualElement>("free");
            players = Q<VisualElement>("players");
            tag = Q<Label>("tag");
            title = Q<Label>("title");
            timer = Q<Label>("timer");
            result = Q<Label>("result");
            status = Q<Label>("status");
            landName = Q<Label>("landName");
            landInfo = Q<Label>("landInfo");
            choose = Q<Button>("choose");
            choose.clicked += Choose;
            touch.RegisterCallback<PointerDownEvent>(e => Tap(e.position));
            free.RegisterCallback<GeometryChangedEvent>(_ => Frame());
        }

        public override bool Shows(Step step) => step == Step.SplitPick || step == Step.Capital;

        public override bool OnMap => true;

        public override void OnShow()
        {
            capitalSent = null;
            resendCapital = false;
            chosen = null;
            myTurn = false;
            Frame();
        }

        public override void OnConnectionChanged(ConnectionState state)
        {
            if (state == ConnectionState.Online || capitalSent == null || resendCapital) return;
            resendCapital = true;
            viewAtDrop = Client.View;
        }

        public override void Refresh()
        {
            var view = Client?.View;
            if (view?.State == null) return;
            var capital = Client.Step == Step.Capital;
            // Back after a dropped connection, once the server's new view is here and the capital is still being
            // chosen: the choice goes again in case it never arrived (choosing again only replaces it).
            if (resendCapital && capital && Online && !ReferenceEquals(view, viewAtDrop))
            {
                resendCapital = false;
                Client.ChooseCapital(capitalSent);
            }
            var pickable = capitalSent != null ? new string[0] : view.Pickable ?? new string[0];
            // A new turn starts with no land chosen, unless the one the player was looking at can be picked.
            if (pickable.Length > 0 && !myTurn && !pickable.Contains(chosen)) chosen = null;
            myTurn = pickable.Length > 0;

            var total = Mathf.Max(1, Client.Rules?.Start?.SplitQuestions ?? 1);
            title.text = capital ? Texts.Get("capitalTitle")
                : Texts.Get("splitTitle", ("n", Mathf.Min((view.State.Split?.QuestionIndex ?? 0) + 1, total)), ("total", total));
            ShowResult(capital);
            var picker = capital ? null : view.State.Split?.PickOrder?.FirstOrDefault();
            ShowPlayers(view.State, picker);
            status.text = Screens.Map.View == null ? Texts.Get("loadingMap") : Status(view.State, capital, picker);
            ShowMap(view.State, pickable);
            ShowLand(view.State, capital, pickable);
            Tick();
        }

        private void ShowResult(bool capital)
        {
            var answer = Client.LastAnswer;
            UI.Show(result, !capital && answer != null);
            if (capital || answer == null) return;
            var nobody = (answer.Correct == null || answer.Correct.Length == 0) && (answer.Ranking == null || answer.Ranking.Length == 0);
            result.text = nobody ? Texts.Get("nobodyRight")
                : Texts.Get("answerWas", ("answer", Words.Answer(Screens.LastQuestion, answer.Answer))) + "\n"
                  + Texts.Get("correctList", ("names", Words.Players(answer.Correct)));
        }

        private string Status(MatchStateView state, bool capital, string picker)
        {
            if (!capital) return myTurn ? Texts.Get("yourTurnPick") : picker != null ? Texts.Get("isPicking", ("name", Words.Player(picker))) : Texts.Get("nextQuestionSoon");
            if (capitalSent != null) return Texts.Get("capitalSent", ("at", Words.Land(capitalSent)));
            return state.Governorates?.Values.Any(g => g.Owner == Client.MyId) == true ? Texts.Get("capitalHint") : Texts.Get("noCapital");
        }

        private void ShowPlayers(MatchStateView state, string picker)
        {
            players.Clear();
            foreach (var player in state.Players ?? Enumerable.Empty<PlayerSummary>())
            {
                var row = UI.Box("map-player");
                row.EnableInClassList("picking", player.Id == picker);
                row.Add(UI.Dot(Words.Colour(player.Id)));
                row.Add(UI.Label(player.Id == Client.MyId ? Texts.Get("you") : Words.Player(player.Id), "map-player-name", "grow"));
                row.Add(UI.Label(Texts.Format(state.Governorates?.Values.Count(g => g.Owner == player.Id) ?? 0), "map-player-lands"));
                players.Add(row);
            }
        }

        private void ShowMap(MatchStateView state, string[] pickable)
        {
            var map = Screens.Map.View;
            if (map == null) return;
            foreach (var land in map.Lands)
                map.Own(land, state.Governorates != null && state.Governorates.TryGetValue(land, out var g) && g.Owner != null ? Words.Colour(g.Owner) : -1);
            map.Open(pickable);
            map.Chosen = capitalSent ?? chosen;
        }

        private void ShowLand(MatchStateView state, bool capital, string[] pickable)
        {
            var land = Screens.Map.View == null ? null : capitalSent ?? chosen;
            // The bottom panel says whose turn it is, and the chosen land in its place.
            UI.Show(status, land == null || capitalSent != null);
            UI.Show(landName, land != null && capitalSent == null);
            UI.Show(landInfo, land != null && capitalSent == null);
            UI.Show(tag, land != null);
            UI.Show(choose, chosen != null && myTurn);
            if (land == null) return;
            var owner = state.Governorates != null && state.Governorates.TryGetValue(land, out var g) ? g.Owner : null;
            tag.text = landName.text = Words.Land(land);
            landInfo.text = Words.LandInfo(land) + " · " + (owner == null ? Texts.Get("freeLand") : Texts.Get("ownedBy", ("name", owner == Client.MyId ? Texts.Get("you") : Words.Player(owner))));
            choose.text = Texts.Get(!pickable.Contains(land) ? "cantPickThis" : capital ? "makeCapital" : "takeLand");
            choose.SetEnabled(Online && pickable.Contains(land));
            PlaceTag();
        }

        public override void Tick()
        {
            var endsAt = Client?.View?.State?.PhaseEndsAt ?? 0;
            timer.text = endsAt > 0 ? Texts.Get("seconds", ("s", SecondsLeft(endsAt))) : "";
            PlaceTag();
        }

        // ------------------------------------------------------------ the map under the finger

        private void Tap(Vector2 place)
        {
            var map = Screens.Map.View;
            if (map == null || capitalSent != null) return;
            chosen = map.LandAt(MapStage.ToMap(touch, place));
            Refresh();
        }

        /// <summary>Puts the island in the part of the screen that the panels leave free.</summary>
        private void Frame()
        {
            var part = free.worldBound;
            if (Screens.Map.View == null || free.panel == null || !(part.width > 0) || !(part.height > 0)) return;
            Screens.Map.View.Frame(MapStage.ToMap(free, part));
            PlaceTag();
        }

        /// <summary>The name of the chosen land, on the land.</summary>
        private void PlaceTag()
        {
            var land = capitalSent ?? chosen;
            if (land == null || Screens.Map.View == null || tag.panel == null || !(tag.parent.worldBound.width > 0)) return;
            var place = tag.parent.WorldToLocal(MapStage.FromMap(tag, Screens.Map.View.PointOf(land)));
            tag.style.left = place.x;
            tag.style.top = place.y;
        }

        private void Choose()
        {
            if (!Online || chosen == null) return;
            if (Client.Step == Step.Capital)
            {
                Client.ChooseCapital(chosen);
                capitalSent = chosen;
                resendCapital = false;
                Refresh();
            }
            else
            {
                Client.Pick(chosen);
                choose.SetEnabled(false);   // one press, one pick: the server's next view decides what comes after
            }
        }

        public override void OnMapReady() => Frame();
    }
}
