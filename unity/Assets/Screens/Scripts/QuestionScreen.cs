// A question (#136): the split's questions, the round question and the tie-break. Choices, true or false, or
// a number typed on the screen's own keypad (the phone's keyboard would cover half the screen in landscape).
using System;
using System.Globalization;
using System.Linq;
using Game.Client;
using Game.Sound;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class QuestionScreen : GameScreen
    {
        private readonly Label title;
        private readonly Label timer;
        private readonly VisualElement timerFill;
        private readonly Label theme;
        private readonly Label text;
        private readonly Label note;
        private readonly Label status;
        private readonly VisualElement choices;
        private readonly VisualElement number;
        private readonly Label entry;
        private readonly Button submit;

        private string questionId;
        private string answered;      // the question whose answer was sent
        private bool resend;          // the connection dropped after it was sent: it may not have arrived
        private double? chosen;
        private string typed = "";
        private long openedAt;

        public QuestionScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            title = Q<Label>("title");
            timer = Q<Label>("timer");
            timerFill = Q<VisualElement>("timerFill");
            theme = Q<Label>("theme");
            text = Q<Label>("text");
            note = Q<Label>("note");
            status = Q<Label>("status");
            choices = Q<VisualElement>("choices");
            number = Q<VisualElement>("number");
            entry = Q<Label>("entry");
            submit = Q<Button>("submit").Heard(Sfx.AnswerLock);
            submit.clicked += () =>
            {
                if (double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) Answer(value);
            };
            var keypad = Q<VisualElement>("keypad");
            foreach (var row in new[] { "789", "456", "123", "-0." })
            {
                var line = UI.Box("keypad-row");
                foreach (var key in row)
                {
                    var k = key.ToString();
                    line.Add(UI.Button(k, () => Type(k), "key"));
                }
                keypad.Add(line);
            }
            Q<Button>("delete").Heard(Sfx.UiBack).clicked += () => { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); ShowTyped(); };
        }

        public override bool Shows(Step step) => step == Step.SplitQuestion || step == Step.RoundQuestion;

        private bool TimeUp => Client.Question != null && Client.ServerNow >= Client.QuestionEndsAt;
        private bool CanAnswer => Online && Waits && !TimeUp;

        /// <summary>The open question has no answer of this player yet, and waits for one.</summary>
        internal bool Waits => Client?.Question != null && !HasAnswered(Client.Question.Id) && MayAnswer;

        internal bool HasAnswered(string question) => question != null && answered == question;

        private bool IsTie => Client.Step == Step.RoundQuestion && Client.View?.State?.Phase == "finished";

        /// <summary>The tie-break is for the players tied for first place; the others watch. The tied players are
        /// worked out as the engine's standings() does (most governorates, then most control points), from the
        /// ranking in the view, which the server sorts that way.</summary>
        internal bool MayAnswer
        {
            get
            {
                if (!IsTie) return true;
                var ranking = Client.View?.Ranking;
                if (ranking == null || ranking.Count == 0) return true;   // nothing to go by: the server decides
                var first = ranking[0];
                return ranking.Any(s => s.Player == Client.MyId && s.Governorates == first.Governorates && s.ControlPoints == first.ControlPoints);
            }
        }

        public override void Refresh()
        {
            var q = Client?.Question;
            if (q == null) { choices.SetEnabled(false); number.SetEnabled(false); return; }
            if (q.Id != questionId)
            {
                questionId = q.Id;
                answered = null;
                resend = false;
                chosen = null;
                typed = "";
                openedAt = Client.ServerNow;
            }
            // Back after a dropped connection, the server sends the open question again: the answer goes again in
            // case it never arrived. The server keeps the first answer ('already-answered', see OnServerError).
            if (resend && Online && answered == q.Id && chosen.HasValue)
            {
                resend = false;
                Client.Answer(chosen.Value);
            }

            var state = Client.View?.State;
            var tie = IsTie;
            if (tie) title.text = Texts.Get("tieQuestion");
            else if (Client.Step == Step.SplitQuestion)
                title.text = Texts.Get("splitTitle", ("n", Math.Min((state?.Split?.QuestionIndex ?? 0) + 1, SplitTotal)), ("total", SplitTotal));
            else title.text = Texts.Get("roundQuestionTitle", ("n", state?.Round ?? 1));
            UI.Show(note, tie);
            note.text = Texts.Get("tieOthers");
            theme.text = Texts.Theme(q.Theme);
            text.text = Texts.Of(q.Text);

            choices.Clear();
            UI.Show(choices, q.Kind != "number");
            UI.Show(number, q.Kind == "number");
            if (q.Kind == "choice")
            {
                var options = Texts.Lang == Lang.Ar ? q.Options?.Ar : q.Options?.En;
                for (var i = 0; options != null && i < options.Length; i++) choices.Add(Choice(options[i], i));
            }
            else if (q.Kind == "true-false")
            {
                choices.Add(Choice(Texts.Get("true"), 1));
                choices.Add(Choice(Texts.Get("false"), 0));
            }
            ShowTyped();
            Tick();
        }

        public override void Tick()
        {
            if (Client?.Question == null) return;
            var left = SecondsLeft(Client.QuestionEndsAt);
            timer.text = Texts.Get("seconds", ("s", left));
            var total = Math.Max(1, Client.QuestionEndsAt - openedAt);
            var share = Math.Clamp((Client.QuestionEndsAt - Client.ServerNow) / (float)total, 0f, 1f);
            timerFill.style.width = Length.Percent(share * 100f);
            status.text = answered == Client.Question.Id ? Texts.Get("answerSent") : TimeUp ? Texts.Get("tooLate")
                : !MayAnswer ? Texts.Get("tieWatching") : "";
            choices.SetEnabled(CanAnswer);
            number.SetEnabled(CanAnswer);
        }

        public override void OnConnectionChanged(ConnectionState state)
        {
            if (state != ConnectionState.Online && answered != null && answered == questionId) resend = true;
        }

        public override bool OnServerError(string code)
        {
            // The answer sent again after a dropped connection had arrived the first time: it is the one that counts.
            if (code != "already-answered" || Client?.Question == null) return false;
            answered = Client.Question.Id;
            Refresh();
            return true;
        }

        private int SplitTotal => Math.Max(1, Client.Rules?.Start?.SplitQuestions ?? 1);

        private Button Choice(string label, double value)
        {
            var button = UI.Button(label, () => Answer(value), "choice").Heard(Sfx.AnswerLock);
            button.EnableInClassList("selected", chosen.HasValue && chosen.Value == value);
            return button;
        }

        private void Type(string key)
        {
            if (key == "-" ) { typed = typed.StartsWith("-") ? typed.Substring(1) : "-" + typed; }
            else if (key == "." ) { if (!typed.Contains(".")) typed = (typed.Length == 0 || typed == "-" ? typed + "0" : typed) + "."; }
            else if (typed.Length < 12) typed += key;
            ShowTyped();
        }

        private void ShowTyped()
        {
            entry.text = typed.Length == 0 ? "—" : typed;
            submit.SetEnabled(CanAnswer && double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out _));
        }

        private void Answer(double value)
        {
            if (!CanAnswer) return;
            Client.Answer(value);
            answered = Client.Question.Id;
            resend = false;
            chosen = value;
            Refresh();
        }
    }
}
