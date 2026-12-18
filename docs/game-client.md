# The game client (Unity)

The **game client** is the Unity app's link to the server: one C# object, with no visuals, that the screens use. Sadok writes it; Yusf's screens (the 3D map, planning, the battle close-up, the HUD) only read it and call it. It is the Unity side of [`data-format.md`](data-format.md): every name below comes from there, and the rules are in [`design-v0.5.md`](design-v0.5.md).

A change to this file needs its own PR, approved by both of us, like `data-format.md` (decided on #96, #127).

## Who does what

- **The game client** (`unity/Assets/Scripts/Net` and `Game`, Sadok):
  - It holds the WebSocket and the C# classes for every message.
  - It handles `hello`, `ping`, coming back after a dropped connection, and the server clock.
  - It keeps the room, the match and the player's orders, sends what the screens ask for, and raises an event when something changes.
- **The screens** (Yusf):
  - They read the game client's state, listen to its events, and call its methods.
  - They never open a connection, never build a message, and never decide a rule: what is allowed, what it costs and the win chance all come from the server, through the game client.
  - They turn every code (`OrderError`, `ServerError`, event types, hero, unit, building, terrain and region ids) into Arabic or English text.

## The rules for both sides

- **One object:** `GameClient.Instance`. It lives in the first scene and is kept across scenes.
- **The main thread:** every event comes on Unity's main thread, in the order the server's messages came. A screen may change the scene from inside an event.
- **Reading is safe; writing is not:** the state the game client exposes is read-only for the screens. To change anything, call a method.
- **Methods don't wait:** a method sends and returns at once. The answer comes as an event, or as an `Error`.
- **Names:**
  - C# classes have the names of `data-format.md` (`PlayerView`, `PlanningOptions`, `Target`…), with PascalCase fields (`phaseEndsAt` becomes `PhaseEndsAt`).
  - Ids and codes are `string`. Times are `long` server ms. The numbers that aren't whole (`WinChance`, `Strength`) are `double`.
  - An optional field that is missing is `null` (or `0`, `false` for a missing number or flag).
- **Orders:** `Order` is a base class with one subclass per type: `RecruitOrder`, `MoveOrder`, `BuildOrder`, `PhantomOrder`, `SpellOrder`, `PactOfferOrder`, `PactAcceptOrder`, `CapitalOrder`, `BonusOrder`, `GiftOrder`, `RebelRecruitOrder`.

## The state

```csharp
public sealed class GameClient : MonoBehaviour
{
    public static GameClient Instance { get; }

    // ---- The connection
    public ConnectionState Connection { get; }   // Offline, Connecting, Online, Reconnecting
    public long ServerNow { get; }               // server time now, in ms: use it with every PhaseEndsAt and EndsAt
    public RulesView Rules { get; }              // from 'welcome': for labels and help texts only, never to decide what is allowed
    public IReadOnlyDictionary<string, Governorate> Lands { get; }   // from 'welcome': the 30 lands by id (names, neighbours, terrain, region, value)

    // ---- The room (null before joining one)
    public RoomView Room { get; }
    public string MyId { get; }                  // this player's id in the room and the match
    public bool IsHost { get; }                  // Room.Host == MyId, and not a matchmaking room
    public IReadOnlyList<ChatLine> Chat { get; } // the last quick-chat messages, newest first: (From, Phrase, At)
    public long QuickChatReadyAt { get; }        // server time when the next quick chat may be sent

    // ---- The match (null before it starts)
    public Step Step { get; }                    // which screen to show: see "Steps"
    public PlayerView View { get; }              // the latest view: the map, the players, the ranking, what may be picked
    public QuestionView Question { get; }        // the open question, or null
    public long QuestionEndsAt { get; }
    public QuestionResult LastAnswer { get; }    // the last 'question-result': the right answer, who was right, who picks

    // ---- Planning (this round)
    public IReadOnlyList<Order> Orders { get; }  // the player's orders, as the game client keeps them
    public OrdersChecked Checked { get; }        // the server's answer for that list: Results, Details, Options
    public bool Done { get; }                    // this player pressed "I'm Done"
    public IReadOnlyCollection<string> DonePlayers { get; }   // who is done, bots included ('ready-players')

    // ---- The reveal and the results
    public RevealView Reveal { get; }            // during the reveal: SeenOrders, EndsAt, and Redirects for the Draxen player
    public RoundResultView LastRound { get; }    // the last 'round-result'
    public MatchOverView Result { get; }         // 'match-over': Ranking, Winner, TieBreak
}
```

- **`Checked` belongs to `Orders`:** `Checked.Results[i]` and `Checked.Details[i]` are for `Orders[i]`. Until the server has answered a change, `Checked` is the answer for the previous list, and `Checked.Stale` is `true`. A screen may grey out the buttons while it is.
- **`Checked.Options`** says what the player may add next: free units, recruits, buildings and their cost, where an army can go (`Targets`), phantoms, the spell, pacts, gifts and rebel armies. A screen shows only these, and shows each `Target.Error` as the reason a land can't be picked.
- **Colours:** a player's colour is their index in `View.State.Players` (0 to 5), as in `data-format.md`.
- **Fog of war:** `View` already has it. A land with `Units == null` is hidden: show its `Size`, never a number.

## Steps

`Step` tells the screens which screen to show. It changes with `StepChanged`.

| Step | When | What the screen does |
| --- | --- | --- |
| `Home` | not in a room | create a room, join with a code, find a match, play against bots |
| `Room` | in the waiting room | heroes, teams, the bot level (host), the start (host), quick chat |
| `SplitQuestion` | a split question is open | answer it |
| `SplitPick` | between split questions | `View.Pickable` is set on the player's turn: pick a land |
| `Capital` | the capital choice | pick one of `View.Pickable` |
| `RoundQuestion` | the round question is open | answer it |
| `Planning` | planning | orders on the map, "I'm Done" |
| `Reveal` | a Draxen or Veyra spell was declared | show `Reveal`; the Draxen player may redirect a move |
| `Resolution` | `round-result` came | play `LastRound`: battles, then events, in order |
| `RoundEnd` | `round-end` came | income and upkeep, then the next question |
| `MatchOver` | `match-over` came | the ranking and the winner |

The battle close-up and the round's animations take their time on the screen side. The game client keeps the newer state in `View` meanwhile; the screen shows it when it's ready.

## Events

```csharp
public event Action<ConnectionState> ConnectionChanged;
public event Action UpdateRequired;              // 'old-app': ask the player to update the app
public event Action<string> Error;               // a ServerError code, e.g. "room-full", "not-your-turn"
public event Action<Step> StepChanged;
public event Action RoomChanged;                 // Room changed (players, heroes, teams, bot level, host)
public event Action<ChatLine> QuickChat;         // someone sent a quick chat (the player too)
public event Action<string, bool> PlayerConnection;   // (playerId, connected) during the match
public event Action ViewChanged;                 // View changed
public event Action QuestionOpened;              // Question and QuestionEndsAt are set
public event Action QuestionClosed;              // LastAnswer is set
public event Action PlanningChanged;             // Orders, Checked or Done changed
public event Action DonePlayersChanged;
public event Action<PreviewResult> PreviewChecked;   // the answer to the latest Preview
public event Action RevealOpened;
public event Action RoundResolved;               // LastRound is set
public event Action<IReadOnlyList<MatchEvent>> RoundEnded;   // income and upkeep
public event Action MatchOver;                   // Result is set
```

## Methods

```csharp
// The room
void CreateRoom(string name, string mode, int seats);    // mode "solo" or "teams"; seats 2 to 6
void PlayAgainstBots(string name, int seats);            // a private room with nobody else: the player then picks a hero and starts
void JoinRoom(string code, string name);
void FindMatch(string name);
void PickHero(string hero);
void PickTeam(string team);                              // "A", "B", or "C" in a 6-seat room
void SetBotLevel(string level);                          // host only: "easy", "normal", "hard"
void StartMatch();                                       // host only
void LeaveRoom();
bool SendQuickChat(string phrase);                       // "good-luck", "ready", "lets-go"; false if too soon (QuickChatReadyAt)

// The match
void Answer(int value);          // 'choice': the option index; 'number': the number; 'true-false': 1 or 0
void Pick(string landId);        // the split
void ChooseCapital(string landId);

// Planning
void AddOrder(Order order);
void ReplaceOrder(int index, Order order);
void RemoveOrder(int index);
void ClearOrders();
void Preview(Order order);       // check one more order without adding it: the answer comes as PreviewChecked
void SetDone(bool done);         // "I'm Done", or not any more

// The reveal (the Draxen player)
void Redirect(int move, string[] path);   // must be one of Reveal.Redirects
```

What the game client does for the screens:
- **Orders:** every change to the list sends the whole list (`orders`). The server's answer comes as `PlanningChanged`.
- **Index fixes:** when an order is removed, Tivor's spell keeps pointing at the same attack (`SpellOrder.Move`). If that attack is removed, the spell is removed too.
- **"I'm Done":** `SetDone(true)` sends the orders first, then `ready`, because sending orders takes "done" back. A change to the orders after "I'm Done" takes it back too, as on the server.
- **Previews:** a `Preview` waits until the player has stopped changing it for 150 ms, sends at most 10 a second, and drops answers to older previews. The screen calls it on every change.
- **Quick chat:** `SendQuickChat` refuses a message sent within 2.2 s of the last one, so the server never drops one without the player knowing.
- **Coming back:** the game client saves the room code, player id and token, and comes back by itself after a dropped connection: `hello`, then `reconnect`. The screens see `Connection` go to `Reconnecting` and back to `Online`, then the state as the server has it. If the seat is gone (`bad-token`), `Step` goes back to `Home` with that `Error`.
- **Ping:** after 10 s with no message it sends `ping`. With no answer within 5 s it treats the connection as dropped.

## Classes that aren't in `data-format.md`

The game client groups some messages into classes of its own:

```csharp
class ChatLine       { string From; string Phrase; long At; }                       // 'quick-chat'
class QuestionResult { string QuestionId; int Answer; string[] Correct; string[] Ranking; }   // 'question-result'
class OrdersChecked  { string[] Results; OrderDetail[] Details; PlanningOptions Options; bool Stale; }   // 'orders-checked'; Results[i] is null or an OrderError
class PreviewResult  { Order Order; string Result; OrderDetail Detail; }            // 'preview-checked', with the order it checked
class RevealView     { SeenOrders[] Orders; long EndsAt; RedirectOption[] Redirects; }   // 'reveal'; Redirects only for the Draxen player
class MatchOverView  { Standing[] Ranking; string Winner; bool TieBreak; }          // 'match-over'
```

## Testing screens without a server

- **Recorded matches:** the game client can play back a file of server messages, recorded from a real match on the local server, at real speed or step by step. Screens can be built and tested with no server and no network.
- **The local server:** `npm run server` on the same computer runs the real one, on port 8080 or the port in `PORT` (Windows reserves 8080 on some PCs; then use another, such as `PORT=8787`).
- **The server address is a setting:** a field `Server Url` on `GameClient`, set in the Unity editor, so nobody changes code to test locally. In the editor it is `ws://localhost:8080` by default; each of us sets our own port there. A build always connects to the online server.
- **No offline match:** the app runs no rules (`decisions.md`, 2026-12-14), so a match against bots also goes through the server, with bots in the empty seats.
