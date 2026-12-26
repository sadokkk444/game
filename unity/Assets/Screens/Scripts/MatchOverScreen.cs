// The end of the match (#136): the winner and the final ranking, then back home.
using Game.Client;
using Game.Sound;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class MatchOverScreen : GameScreen
    {
        private readonly Label winner;
        private readonly Label you;
        private readonly VisualElement ranking;

        public MatchOverScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            winner = Q<Label>("winner");
            you = Q<Label>("youWon");
            ranking = Q<VisualElement>("ranking");
            Q<Button>("home").Heard(Sfx.UiBack).clicked += () => { Screens.AgainstBots = false; Client.LeaveRoom(); };
        }

        public override bool Shows(Step step) => step == Step.MatchOver;

        public override void Refresh()
        {
            var result = Client?.Result;
            if (result == null) return;
            winner.text = Texts.Get(result.TieBreak ? "winnerTieBreak" : "winnerIs", ("name", Words.Player(result.Winner)));
            UI.Show(you, result.Winner == Client.MyId);
            you.text = Texts.Get("youWon");

            ranking.Clear();
            var standings = result.Ranking ?? new System.Collections.Generic.List<Game.Net.Standing>();
            for (var i = 0; i < standings.Count; i++)
            {
                var s = standings[i];
                var row = UI.Box("row", "player-row");
                row.EnableInClassList("me", s.Player == Client.MyId);
                row.Add(UI.Dot(Words.Colour(s.Player)));
                var words = UI.Box("grow");
                words.Add(UI.Label($"{i + 1}. {Words.Player(s.Player)}", "player-name"));
                words.Add(UI.Label(Texts.Get("landsCount", ("n", s.Governorates)) + " · " + Texts.Get("pointsCount", ("n", s.ControlPoints)), "muted"));
                row.Add(words);
                ranking.Add(row);
            }
        }
    }
}
