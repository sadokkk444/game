// The split's picks and the capital (#136), as plain lists for now: Yusf's 3D map takes these steps over
// (Assets/Map). The lands that may be picked come from the server (View.Pickable).
using System.Linq;
using Game.Client;
using Game.Net;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class PickScreen : GameScreen
    {
        private readonly Label title;
        private readonly Label timer;
        private readonly Label result;
        private readonly Label status;
        private readonly Label myLandsTitle;
        private readonly Label myLands;
        private readonly VisualElement lands;
        private string capitalSent;
        private bool resendCapital;    // the connection dropped after it was sent: it may not have arrived
        private PlayerView viewAtDrop;

        public PickScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            title = Q<Label>("title");
            timer = Q<Label>("timer");
            result = Q<Label>("result");
            status = Q<Label>("status");
            myLandsTitle = Q<Label>("myLandsTitle");
            myLands = Q<Label>("myLands");
            lands = Q<VisualElement>("lands");
        }

        public override bool Shows(Step step) => step == Step.SplitPick || step == Step.Capital;

        public override void OnShow()
        {
            capitalSent = null;
            resendCapital = false;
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
            var pickable = view.Pickable ?? new string[0];
            var mine = view.State.Governorates?.Where(g => g.Value.Owner == Client.MyId).Select(g => g.Key).OrderBy(Words.Land).ToList()
                       ?? new System.Collections.Generic.List<string>();

            var total = System.Math.Max(1, Client.Rules?.Start?.SplitQuestions ?? 1);
            title.text = capital ? Texts.Get("capitalTitle")
                : Texts.Get("splitTitle", ("n", System.Math.Min((view.State.Split?.QuestionIndex ?? 0) + 1, total)), ("total", total));

            var answer = Client.LastAnswer;
            UI.Show(result, !capital && answer != null);
            if (!capital && answer != null)
            {
                var nobody = (answer.Correct == null || answer.Correct.Length == 0) && (answer.Ranking == null || answer.Ranking.Length == 0);
                result.text = nobody ? Texts.Get("nobodyRight")
                    : Texts.Get("answerWas", ("answer", Words.Answer(Screens.LastQuestion, answer.Answer))) + "\n"
                      + Texts.Get("correctList", ("names", Words.Players(answer.Correct))) + "\n"
                      + Texts.Get("pickOrder", ("names", Words.Players(answer.Ranking)));
            }

            if (capital)
                status.text = capitalSent != null ? Texts.Get("capitalSent", ("at", Words.Land(capitalSent)))
                    : mine.Count == 0 ? Texts.Get("noCapital") : Texts.Get("capitalHint");
            else
            {
                var picker = view.State.Split?.PickOrder?.FirstOrDefault();
                status.text = pickable.Length > 0 ? Texts.Get("yourTurnPick")
                    : picker != null ? Texts.Get("isPicking", ("name", Words.Player(picker)))
                    : Texts.Get("nextQuestionSoon");
            }

            lands.Clear();
            foreach (var id in pickable.OrderBy(Words.Land))
            {
                var land = id;
                var card = UI.Button("", () => Choose(land, capital), "land-card");
                card.Add(UI.Label(Words.Land(land), "land-name"));
                card.Add(UI.Label(Words.LandInfo(land), "land-info"));
                card.EnableInClassList("selected", land == capitalSent);
                card.SetEnabled(Online && !(capital && capitalSent != null));
                lands.Add(card);
            }

            myLandsTitle.text = Texts.Get("yourLands", ("n", mine.Count));
            myLands.text = Texts.List(mine.Select(Words.Land));
            Tick();
        }

        public override void Tick()
        {
            var endsAt = Client?.View?.State?.PhaseEndsAt ?? 0;
            timer.text = endsAt > 0 ? Texts.Get("seconds", ("s", SecondsLeft(endsAt))) : "";
        }

        private void Choose(string land, bool capital)
        {
            if (!Online) return;
            if (capital)
            {
                Client.ChooseCapital(land);
                capitalSent = land;
                resendCapital = false;
                Refresh();
            }
            else Client.Pick(land);
        }
    }
}
