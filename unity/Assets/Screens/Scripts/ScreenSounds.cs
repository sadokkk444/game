// What the player hears (#106): the music of each step, and a sound for what happens on the screens and in the match. The sounds and their
// player are in Assets/UI/Sound; which one plays when is in art/sound/README.md. A sound never gives away a secret: before the round's
// results a player hears only their own orders.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.Client;
using Game.Net;
using Game.Sound;
using UnityEngine;
using UnityEngine.UIElements;

[assembly: InternalsVisibleTo("Game.Screens.Tests")]

namespace Game.Screens
{
    public sealed class ScreenSounds
    {
        private const float Share = 0.8f;             // of a sound's length: then the next one in the line starts, under its echo
        private const int LastSeconds = 5;            // of a question, of planning and of the countdown to a match: they tick

        private readonly QuestionScreen question;
        private readonly Queue<(Sfx sound, float volume)> line = new();
        private GameClient client;
        private float free;                           // when the next one in the line may start
        private Track? music;
        private Step step;
        private bool online, dropped;                 // it has been online; and then the connection was lost
        private (long ends, int second) ticked;

        // The room, and the match in it.
        private string room, hero;
        private HashSet<string> people = new();
        private bool inMatch, myTurn;
        private string phase;
        private Dictionary<string, string> owners = new();
        private bool? greatWar;
        private string asked, late;                   // the questions heard to open, and to end without the player's answer
        private int revealed, resolved, refused;      // rounds; and how many of the orders the server refuses
        private bool changed;                         // the player changed the orders: the server hasn't checked them yet

        /// <summary>The time, in seconds. The tests have their own.</summary>
        internal Func<float> Clock = () => Time.unscaledTime;

        /// <summary>All that is played, by its name, with its volume: the tests listen here.</summary>
        internal static event Action<string, float> Heard;

        internal ScreenSounds(QuestionScreen question) => this.question = question;

        // ------------------------------------------------------------ what the screens play

        public static void Play(Sfx sound, float volume = 1)
        {
            Heard?.Invoke(sound.ToString(), volume);
            GameSound.Play(sound, volume);
        }

        /// <summary>A button is pressed: a soft click, or its own sound (UI.Heard).</summary>
        internal static void Press(Button button) => Play(button.userData is Sfx own ? own : Sfx.UiTap);

        // ------------------------------------------------------------ the line: what comes at the same moment is heard one after another

        private void Say(Sfx sound, float volume = 1)
        {
            line.Enqueue((sound, volume));
            Go();
        }

        private void Go()
        {
            while (line.Count > 0 && Clock() is var now && now >= free)
            {
                var (sound, volume) = line.Dequeue();
                Play(sound, volume);
                free = now + Share * Length(sound);
            }
        }

        private static SoundSet files;

        private static float Length(Sfx sound)
        {
            if (files == null) files = UnityEngine.Resources.Load<SoundSet>("Sounds");
            var clip = files == null ? null : files.Of(sound);
            return clip == null ? 0 : clip.length;
        }

        // ------------------------------------------------------------ every frame

        internal void EveryFrame()
        {
            if (client == null) return;
            Go();
            var state = client.View?.State;
            var now = client.ServerNow;
            if (client.Question != null && question.Waits && now >= client.QuestionEndsAt) Late(client.Question.Id);
            Tick(client.Question != null ? client.QuestionEndsAt
                : client.Step == Step.Planning ? state?.PhaseEndsAt ?? 0
                : client.Step == Step.Room && client.Room?.Matchmaking == true ? client.Room.StartsAt : 0, now);

            var last = state != null && state.GreatWarAt > 0 && now >= state.GreatWarAt;
            if (last && greatWar == false && client.Step != Step.MatchOver) Play(Sfx.GreatWar);   // not when the app comes back in the middle of it
            greatWar = state == null ? null : last;

            var track = MusicOf(client.Step, last);
            if (track == music) return;
            music = track;
            Heard?.Invoke("Music" + track, 1);
            GameSound.Music(track);
        }

        // Each of the last seconds, once.
        private void Tick(long ends, long now)
        {
            var second = (int)Math.Ceiling((ends - now) / 1000.0);
            if (ends <= 0 || second < 1 || second > LastSeconds || (ends == ticked.ends && second >= ticked.second)) return;
            ticked = (ends, second);
            Play(Sfx.TimerTick);
        }

        private void Late(string id)
        {
            if (id == late) return;
            late = id;
            Play(Sfx.TimeUp);
        }

        private Track MusicOf(Step now, bool last) => now switch
        {
            Step.Home or Step.Room => Track.Home,
            Step.SplitQuestion or Step.RoundQuestion => Track.Question,
            Step.MatchOver => client.Result?.Winner == client.MyId ? Track.Victory : Track.Defeat,
            _ when last => Track.GreatWar,
            Step.Resolution when client.LastRound?.Battles?.Count > 0 => Track.Battle,   // a round without battles stays calm
            _ => Track.Planning,
        };

        // ------------------------------------------------------------ the game client's events

        internal void Follow(GameClient next)
        {
            if (client != null)
            {
                client.ConnectionChanged -= OnConnection;
                client.PlayerConnection -= OnPlayerConnection;
                client.RoomChanged -= OnRoom;
                client.QuickChat -= OnQuickChat;
                client.ViewChanged -= OnView;
                client.QuestionOpened -= OnQuestionOpened;
                client.QuestionClosed -= OnQuestionClosed;
                client.PlanningChanged -= OnPlanning;
                client.RevealOpened -= OnReveal;
                client.RoundResolved -= OnRound;
                client.RoundEnded -= OnRoundEnded;
                client.StepChanged -= OnStep;
            }
            client = next;
            if (next == null) return;
            (online, dropped, step) = (next.Connection == ConnectionState.Online, false, next.Step);
            Forget();
            next.ConnectionChanged += OnConnection;
            next.PlayerConnection += OnPlayerConnection;
            next.RoomChanged += OnRoom;
            next.QuickChat += OnQuickChat;
            next.ViewChanged += OnView;
            next.QuestionOpened += OnQuestionOpened;
            next.QuestionClosed += OnQuestionClosed;
            next.PlanningChanged += OnPlanning;
            next.RevealOpened += OnReveal;
            next.RoundResolved += OnRound;
            next.RoundEnded += OnRoundEnded;
            next.StepChanged += OnStep;
        }

        // The room is left: the next one starts from nothing.
        private void Forget()
        {
            line.Clear();
            (room, hero, inMatch, myTurn, phase, greatWar, asked, late) = (null, null, false, false, null, null, null, null);
            (revealed, resolved, refused, changed) = (0, 0, 0, false);
            people.Clear();
            owners.Clear();
        }

        // The first connection is silent; after it, each time it is lost and each time it is back.
        private void OnConnection(ConnectionState state)
        {
            var now = state == ConnectionState.Online;
            if (now ? dropped : online && !dropped) Play(Sfx.UiNotice);
            dropped = !now && online;
            online |= now;
        }

        private void OnPlayerConnection(string player, bool connected) => Play(Sfx.UiNotice);

        private void OnQuickChat(ChatLine said) => Play(Sfx.Chat);

        private void OnRoom()
        {
            if (client.Room == null) { Forget(); return; }
            var others = new HashSet<string>((client.Room.Players ?? new List<RoomPlayer>()).Where(p => !p.Bot && p.Id != client.MyId).Select(p => p.Id));
            var mine = client.Room.Players?.FirstOrDefault(p => p.Id == client.MyId)?.Hero;
            if (room == client.Room.Code)
            {
                if (!others.IsSubsetOf(people)) Play(Sfx.RoomJoin);
                if (mine != null && mine != hero)
                {
                    Play(Sfx.HeroPick);
                    GameSound.PlayHero(mine, Texts.Lang == Lang.Ar ? "ar" : "en");
                }
            }
            (room, people, hero) = (client.Room.Code, others, mine);
        }

        // The split and the capitals. Coming back to a match, the first view is silent.
        private void OnView()
        {
            var state = client.View?.State;
            if (state == null) return;
            var now = (state.Governorates ?? new Dictionary<string, GovernorateView>()).Where(g => g.Value.Owner != null).ToDictionary(g => g.Key, g => g.Value.Owner);
            var split = state.Phase == "split";
            if (!inMatch && split && now.Count == 0 && (state.Split?.QuestionIndex ?? 0) == 0) Play(Sfx.MatchStart);
            if (inMatch && phase == "split")
            {
                var taken = now.Where(land => !owners.ContainsKey(land.Key)).ToList();
                if (taken.Count > 0) Say(Sfx.LandTaken, taken.Any(land => land.Value == client.MyId) ? 1 : GameSound.Others);
            }
            if (inMatch && phase == "capital" && state.Phase != "capital") Play(Sfx.CapitalReveal);
            var turn = (split || state.Phase == "capital") && client.View.Pickable?.Length > 0;
            if (turn && !myTurn) Say(Sfx.YourTurn);
            (inMatch, phase, owners, myTurn) = (true, state.Phase, now, turn);
        }

        private void OnQuestionOpened()
        {
            if (client.Question.Id == asked) return;       // the same one again, after a dropped connection
            asked = client.Question.Id;
            Play(Sfx.QuestionShow);
        }

        private void OnQuestionClosed()
        {
            var result = client.LastAnswer;
            if (result?.Correct?.Contains(client.MyId) == true) Say(Sfx.AnswerRight);
            else if (question.HasAnswered(result?.QuestionId)) Say(Sfx.AnswerWrong);
            else if (question.MayAnswer && client.ServerNow >= client.QuestionEndsAt) Late(result?.QuestionId);
        }

        // An order the player just gave is refused.
        private void OnPlanning()
        {
            if (client.Checked == null) return;
            if (client.Checked.Stale) { changed = true; return; }
            var now = client.Checked.Results?.Count(error => error != null) ?? 0;
            if (changed && now > refused) Play(Sfx.UiError);
            (changed, refused) = (false, now);
        }

        private void OnReveal()
        {
            if (client.Reveal.Round == revealed) return;
            revealed = client.Reveal.Round;
            Say(Sfx.OrdersReveal);
        }

        private void OnRound()
        {
            var round = client.LastRound;
            if (round == null || round.Round == resolved) return;
            resolved = round.Round;
            if (revealed != round.Round) Say(Sfx.OrdersReveal);
            foreach (var (sound, volume) in SoundsOf(round, client.MyId)) Say(sound, volume);
        }

        // The income. What was still to be heard of the round is over.
        private void OnRoundEnded(IReadOnlyList<MatchEvent> events)
        {
            line.Clear();
            Say(Sfx.Coins);
        }

        private void OnStep(Step now)
        {
            if (step == Step.Resolution && now != Step.RoundEnd) line.Clear();
            step = now;
            if (now == Step.Planning) Say(Sfx.PlanningStart);
        }

        // ------------------------------------------------------------ a round's results

        /// <summary>What is heard of a round, one after another, each sound once: the spells, the battles, then what they brought. What happened
        /// to the player is louder than what happened to others, but everyone hears a capital fall, a traitor and a rebel.</summary>
        internal static List<(Sfx sound, float volume)> SoundsOf(RoundResultView round, string me)
        {
            var heard = new Dictionary<Sfx, float>();
            void Add(Sfx sound, bool mine) => heard[sound] = mine || heard.TryGetValue(sound, out var before) && before == 1 ? 1 : GameSound.Others;
            foreach (var battle in round.Battles ?? new List<Battle>())
            {
                var mine = battle.Sides?.Any(side => side.Player == me) == true;
                Add(Sfx.Battle, mine);
                if (mine) Add(battle.Winner == me ? Sfx.BattleWon : Sfx.BattleLost, true);
            }
            foreach (var e in round.Events ?? new List<MatchEvent>())
                switch (e.Type)
                {
                    case "spell": if (Enum.TryParse("Spell" + e.Hero, true, out Sfx spell)) Add(spell, e.Player == me); break;
                    case "captured": Add(Sfx.LandCaptured, e.By == me || e.From == me); break;
                    case "rebel-returned": Add(Sfx.LandCaptured, e.Player == me); break;
                    case "capital-fell": Add(Sfx.CapitalFell, true); break;
                    case "region-completed": Add(Sfx.RegionDone, e.By == me); break;
                    case "hero-wounded": Add(Sfx.HeroWounded, e.Player == me); break;
                    case "traitor": Add(Sfx.Traitor, true); break;
                    case "pact-signed": Add(Sfx.PactSigned, e.A == me || e.B == me); break;
                    case "became-rebel": Add(Sfx.Rebel, true); break;
                    case "spoils": if (e.Player == me) Add(Sfx.Coins, true); break;
                }
            return heard.Select(h => (h.Key, h.Value)).OrderBy(h => h.Key >= Sfx.SpellVeyra ? -1 : (int)h.Key).ToList();   // the spells, then Sfx's own order
        }
    }
}
