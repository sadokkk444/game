// The waiting room (#136): the code to share, the players, heroes, teams, the bot level, quick chat, and the
// start. A matchmaking room starts by itself; a room against bots has no code to share.
using System.Linq;
using Game.Client;
using Game.Sound;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class RoomScreen : GameScreen
    {
        private static readonly string[] HeroIds = { "veyra", "korrik", "draxen", "brakka", "tivor", "mirell" };
        private static readonly string[] Phrases = { "good-luck", "ready", "lets-go" };

        private readonly Label title;
        private readonly VisualElement codeBox;
        private readonly Label code;
        private readonly Label playersTitle;
        private readonly VisualElement players;
        private readonly VisualElement heroes;
        private readonly VisualElement teamsBox;
        private readonly VisualElement teams;
        private readonly VisualElement botLevelChips;
        private readonly Label botLevelText;
        private readonly Label status;
        private readonly Button start;
        private readonly VisualElement chatButtons;
        private readonly Label chatLines;

        public RoomScreen(ScreensController screens, VisualElement root) : base(screens, root)
        {
            title = Q<Label>("title");
            codeBox = Q<VisualElement>("codeBox");
            code = Q<Label>("code");
            playersTitle = Q<Label>("playersTitle");
            players = Q<VisualElement>("players");
            heroes = Q<VisualElement>("heroes");
            teamsBox = Q<VisualElement>("teamsBox");
            teams = Q<VisualElement>("teams");
            botLevelChips = Q<VisualElement>("botLevel");
            botLevelText = Q<Label>("botLevelText");
            status = Q<Label>("status");
            start = Q<Button>("start").Heard(Sfx.UiConfirm);
            chatButtons = Q<VisualElement>("chatButtons");
            chatLines = Q<Label>("chatLines");
            start.clicked += () => Client.StartMatch();
            Q<Button>("leave").Heard(Sfx.UiBack).clicked += () => { Screens.AgainstBots = false; Client.LeaveRoom(); };
        }

        public override bool Shows(Step step) => step == Step.Room;

        public override void Refresh()
        {
            var room = Client?.Room;
            if (room == null) return;
            var me = room.Players?.FirstOrDefault(p => p.Id == Client.MyId);

            title.text = Texts.Get(room.Matchmaking ? "findingMatch" : Screens.AgainstBots ? "vsBotsTitle" : "waitingRoom");
            UI.Show(codeBox, !room.Matchmaking && !Screens.AgainstBots);
            code.text = room.Code;

            var list = room.Players ?? new System.Collections.Generic.List<Game.Net.RoomPlayer>();
            playersTitle.text = Texts.Get("playersCount", ("n", list.Count), ("seats", room.Seats));
            players.Clear();
            for (var i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var tags = new System.Collections.Generic.List<string>();
                if (p.Id == Client.MyId) tags.Add(Texts.Get("you"));
                if (p.Id == room.Host && !room.Matchmaking) tags.Add(Texts.Get("host"));
                if (p.Bot) tags.Add(Texts.Get("bot"));
                if (!p.Bot && !p.Connected) tags.Add(Texts.Get("disconnected"));
                if (room.Mode == "teams" && p.Team != null) tags.Add(Texts.Get("teamN", ("team", p.Team)));
                var row = UI.Box("row", "player-row");
                row.Add(UI.Dot(i));
                var who = UI.Box("grow");
                who.Add(UI.Label(p.Name + (tags.Count > 0 ? "  (" + string.Join(" · ", tags) + ")" : ""), "player-name"));
                who.Add(UI.Label(p.Hero != null ? Texts.Hero(p.Hero) : Texts.Get("noHeroYet"), "muted"));
                row.Add(who);
                players.Add(row);
            }
            for (var i = list.Count; i < room.Seats; i++) players.Add(UI.Label(Texts.Get("emptySeat"), "muted", "player-row"));

            heroes.Clear();
            for (var i = 0; i < HeroIds.Length; i++)
            {
                if (i % 2 == 0) heroes.Add(UI.Box("hero-row"));   // rows of two: wrapped cards of different heights get a box too small for them
                var id = HeroIds[i];
                var takenBy = list.FirstOrDefault(p => p.Hero == id && p.Id != Client.MyId);
                var card = UI.Button("", () => Client.PickHero(id), "hero-card");
                card.Add(UI.Label(Texts.Hero(id), "hero-name"));
                card.Add(UI.Label(takenBy != null ? Texts.Get("heroTakenBy", ("name", takenBy.Name)) : Texts.Spell(id), "hero-spell"));
                card.EnableInClassList("selected", me?.Hero == id);
                card.SetEnabled(takenBy == null);
                heroes.ElementAt(i / 2).Add(card);
            }

            UI.Show(teamsBox, room.Mode == "teams");
            if (room.Mode == "teams")
            {
                var ids = room.Seats == 6 ? new[] { "A", "B", "C" } : new[] { "A", "B" };
                UI.Chips(teams, ids.Select(t => (t, Texts.Get("teamN", ("team", t)), true)), me?.Team, t => Client.PickTeam(t));
            }

            var canSetLevel = Client.IsHost && !room.Matchmaking;
            UI.Show(botLevelChips, canSetLevel);
            UI.Show(botLevelText, !canSetLevel);
            if (canSetLevel) UI.Chips(botLevelChips, new[] { "easy", "normal", "hard" }.Select(l => (l, Texts.BotLevel(l), true)), room.BotLevel, l => Client.SetBotLevel(l));
            botLevelText.text = Texts.Get("botLevelIs", ("level", Texts.BotLevel(room.BotLevel ?? "normal")));

            UI.Show(start, Client.IsHost);
            start.SetEnabled(me?.Hero != null);

            chatButtons.Clear();
            foreach (var phrase in Phrases) chatButtons.Add(UI.Button(Texts.QuickChat(phrase), () => { if (Client.SendQuickChat(phrase)) Tick(); }, "chip", "chat-button"));
            chatLines.text = string.Join("\n", (Client.Chat ?? new System.Collections.Generic.List<ChatLine>()).Take(3)
                .Select(c => Texts.Get("chatSays", ("name", Words.Player(c.From)), ("phrase", Texts.QuickChat(c.Phrase)))));
            Tick();
        }

        public override void Tick()
        {
            var room = Client?.Room;
            if (room == null) return;
            if (room.Matchmaking)
                status.text = (room.StartsAt > 0 ? Texts.Get("startsIn", ("s", SecondsLeft(room.StartsAt))) + "\n" : "") + Texts.Get("matchStartsWhen", ("n", room.Seats));
            else
                status.text = Texts.Get(Client.IsHost ? (Screens.AgainstBots ? "vsBotsStartHint" : "hostStartHint") : "waitingForHost");
            var canChat = Client.ServerNow >= Client.QuickChatReadyAt;
            foreach (var button in chatButtons.Children()) button.SetEnabled(canChat);
        }
    }
}
