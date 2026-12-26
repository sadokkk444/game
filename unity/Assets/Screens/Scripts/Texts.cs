// Every text the screens show, in Arabic and English (#136). Arabic is shown right to left. Most come from the
// browser page (prototype/ui/src/i18n.ts), so both versions of the game say the same thing.
// A text is a key with {name} placeholders: Texts.Get("playersCount", ("n", 3), ("seats", 4)).
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Game.Screens
{
    public enum Lang { Ar, En }

    public static class Texts
    {
        private const string LangKey = "game.lang";

        private static Lang? lang;
        public static Lang Lang => lang ??= LoadLang();   // read on first use: PlayerPrefs can't be read while Unity loads
        public static bool Rtl => Lang == Lang.Ar;
        public static event Action Changed;

        public static void Set(Lang next)
        {
            if (next == Lang) return;
            lang = next;
            PlayerPrefs.SetString(LangKey, next == Lang.Ar ? "ar" : "en");
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static Lang LoadLang() => PlayerPrefs.GetString(LangKey, "ar") == "en" ? Lang.En : Lang.Ar;

        public static string Get(string key, params (string name, object value)[] vars)
        {
            if (!Table.TryGetValue(key, out var pair)) return key;
            var text = Lang == Lang.Ar ? pair[0] : pair[1];
            foreach (var (name, value) in vars) text = text.Replace("{" + name + "}", Format(value));
            return text;
        }

        public static string Of(Game.Net.Text text) => text == null ? "" : (Lang == Lang.Ar ? text.Ar : text.En) ?? "";

        public static string Format(object value) => value switch
        {
            null => "",
            double d => d.ToString("0.###", CultureInfo.InvariantCulture),
            float f => f.ToString("0.###", CultureInfo.InvariantCulture),
            IFormattable n => n.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };

        public static string List(IEnumerable<string> items) => string.Join(Lang == Lang.Ar ? "، " : ", ", items);

        private static string Pick(Dictionary<string, string[]> table, string code) =>
            code != null && table.TryGetValue(code, out var pair) ? (Lang == Lang.Ar ? pair[0] : pair[1]) : code ?? "";

        public static string Hero(string id) => Pick(Heroes, id);
        public static string HeroShort(string id) => Pick(HeroShortNames, id);
        public static string Spell(string id) => Pick(Spells, id);
        public static string Unit(string id) => Pick(UnitNames, id);
        public static string Terrain(string id) => Pick(Terrains, id);
        public static string Region(string id) => Pick(Regions, id);
        public static string Building(string id) => Pick(Buildings, id);
        public static string Size(string id) => Pick(Sizes, id);
        public static string Resource(string id) => Pick(Resources, id);
        public static string Theme(string id) => Pick(Themes, id);
        public static string QuickChat(string phrase) => Pick(QuickChats, phrase);
        public static string BotLevel(string level) => Pick(BotLevels, level);
        public static string ServerError(string code) => ServerErrors.ContainsKey(code ?? "") ? Pick(ServerErrors, code) : Pick(ServerErrors, "bad-message");
        public static string OrderError(string code) => Pick(OrderErrors, code);

        // ------------------------------------------------------------ the tables: key -> { Arabic, English }

        public static readonly Dictionary<string, string[]> Table = new()
        {
            // The home screen
            ["title"] = new[] { "ورثة الحبر", "Heirs of Ink" },
            ["language"] = new[] { "English", "العربية" },
            ["yourName"] = new[] { "اسمك", "Your name" },
            ["seats"] = new[] { "عدد المقاعد", "Seats" },
            ["mode"] = new[] { "النمط", "Mode" },
            ["modeSolo"] = new[] { "فردي", "Solo" },
            ["modeTeams"] = new[] { "فرق", "Teams" },
            ["vsBots"] = new[] { "العب ضد الروبوتات", "Play against bots" },
            ["vsBotsHint"] = new[] { "أنت والروبوتات فقط، بعدد المقاعد الذي تختاره.", "Just you and bots, with the seats you choose." },
            ["findMatch"] = new[] { "ابحث عن مباراة", "Find a match" },
            ["findMatchHint"] = new[] { "«ابحث عن مباراة» يجمعك مع لاعبين آخرين، والروبوتات تكمل المقاعد الفارغة.", "\"Find a match\" puts you with other players; bots fill the empty seats." },
            ["createRoom"] = new[] { "إنشاء غرفة", "Create a room" },
            ["createHint"] = new[] { "المقاعد التي لا يأخذها أصدقاؤك يملؤها روبوت عند البداية.", "Seats your friends don't take get a bot at the start." },
            ["roomCode"] = new[] { "رمز الغرفة", "Room code" },
            ["join"] = new[] { "انضم", "Join" },

            // The connection
            ["connecting"] = new[] { "جارٍ الاتصال… قد يستغرق الخادم حوالي دقيقة ليستيقظ.", "Connecting… the server can take about a minute to wake up." },
            ["reconnecting"] = new[] { "انقطع الاتصال. جارٍ إعادة الاتصال…", "Connection lost. Reconnecting…" },
            ["updateTitle"] = new[] { "تحديث مطلوب", "Update needed" },
            ["updateText"] = new[] { "هذه النسخة من اللعبة قديمة. حدّثها من Google Play لتواصل اللعب.", "This version of the game is too old. Update it from Google Play to keep playing." },
            ["ok"] = new[] { "حسنًا", "OK" },
            ["playerLeft"] = new[] { "انقطع اتصال {name}", "{name} lost connection" },
            ["playerBack"] = new[] { "عاد {name}", "{name} is back" },

            // The switches: music and sounds
            ["musicOn"] = new[] { "الموسيقى تعمل", "Music on" },
            ["musicOff"] = new[] { "الموسيقى متوقفة", "Music off" },
            ["soundsOn"] = new[] { "الأصوات تعمل", "Sounds on" },
            ["soundsOff"] = new[] { "الأصوات متوقفة", "Sounds off" },

            // The room
            ["waitingRoom"] = new[] { "غرفة الانتظار", "Waiting room" },
            ["vsBotsTitle"] = new[] { "مباراة ضد الروبوتات", "Match against bots" },
            ["findingMatch"] = new[] { "البحث عن لاعبين…", "Finding players…" },
            ["shareCode"] = new[] { "أرسل هذا الرمز إلى أصدقائك:", "Send this code to your friends:" },
            ["playersCount"] = new[] { "اللاعبون ({n} من {seats})", "Players ({n} of {seats})" },
            ["you"] = new[] { "أنت", "you" },
            ["host"] = new[] { "المضيف", "host" },
            ["bot"] = new[] { "روبوت", "bot" },
            ["botName"] = new[] { "روبوت {n}", "Bot {n}" },
            ["teamN"] = new[] { "الفريق {team}", "Team {team}" },
            ["noHeroYet"] = new[] { "لم يختر بطلًا بعد", "no hero yet" },
            ["disconnected"] = new[] { "غير متصل", "disconnected" },
            ["emptySeat"] = new[] { "مقعد فارغ (روبوت عند البداية)", "Empty seat (a bot at the start)" },
            ["matchStartsWhen"] = new[] { "تبدأ المباراة عندما يصبح عدد اللاعبين {n}، أو عند انتهاء العد مع روبوتات في المقاعد الفارغة.", "The match starts when {n} players are in, or when the countdown ends, with bots in the empty seats." },
            ["startsIn"] = new[] { "تبدأ خلال {s} ث", "Starts in {s} s" },
            ["pickHero"] = new[] { "اختر بطلك", "Pick your hero" },
            ["heroTakenBy"] = new[] { "اختاره {name}", "Taken by {name}" },
            ["pickTeam"] = new[] { "اختر فريقك", "Pick your team" },
            ["botLevel"] = new[] { "مستوى الروبوتات", "Bot level" },
            ["botLevelIs"] = new[] { "مستوى الروبوتات: {level}", "Bot level: {level}" },
            ["hostStartHint"] = new[] { "أنت المضيف: ابدأ عندما يختار الجميع أبطالهم.", "You are the host: start when everyone has picked a hero." },
            ["vsBotsStartHint"] = new[] { "اختر بطلك، ثم ابدأ المباراة.", "Pick your hero, then start the match." },
            ["waitingForHost"] = new[] { "في انتظار أن يبدأ المضيف المباراة…", "Waiting for the host to start the match…" },
            ["startMatch"] = new[] { "ابدأ المباراة", "Start the match" },
            ["leaveRoom"] = new[] { "غادر الغرفة", "Leave the room" },
            ["quickChat"] = new[] { "دردشة سريعة", "Quick chat" },
            ["chatSays"] = new[] { "{name}: {phrase}", "{name}: {phrase}" },

            // Questions
            ["splitTitle"] = new[] { "تقسيم الأراضي: سؤال {n} من {total}", "Splitting the lands: question {n} of {total}" },
            ["roundQuestionTitle"] = new[] { "سؤال الجولة {n}", "Round {n} question" },
            ["tieQuestion"] = new[] { "سؤال كسر التعادل", "Tie-break question" },
            ["tieOthers"] = new[] { "للاعبين المتعادلين في المركز الأول فقط.", "For the players tied for first place only." },
            ["tieWatching"] = new[] { "لست من المتعادلين: شاهد من يفوز.", "You aren't tied: watch who wins." },
            ["seconds"] = new[] { "{s} ث", "{s} s" },
            ["answerSent"] = new[] { "أُرسلت إجابتك. في انتظار الآخرين…", "Answer sent. Waiting for the others…" },
            ["tooLate"] = new[] { "انتهى الوقت: لا تُحتسب الإجابة.", "Time is up: the answer does not count." },
            ["submit"] = new[] { "تأكيد", "Submit" },
            ["true"] = new[] { "صحيح", "True" },
            ["false"] = new[] { "خطأ", "False" },
            ["delete"] = new[] { "حذف", "Delete" },
            ["answerWas"] = new[] { "الإجابة الصحيحة: {answer}", "Right answer: {answer}" },
            ["correctList"] = new[] { "أجاب بشكل صحيح: {names}", "Right: {names}" },
            ["nobody"] = new[] { "لا أحد", "nobody" },
            ["nobodyRight"] = new[] { "لم يُجب أحد بشكل صحيح: سؤال جديد.", "Nobody was right: a new question." },

            // The split and the capital
            ["yourTurnPick"] = new[] { "دورك: المس أرضًا مضيئة.", "Your turn: tap a glowing land." },
            ["isPicking"] = new[] { "{name} يختار أرضًا…", "{name} is picking a land…" },
            ["nextQuestionSoon"] = new[] { "السؤال التالي قريبًا…", "The next question is coming…" },
            ["capitalTitle"] = new[] { "اختر عاصمتك سرًّا", "Choose your capital in secret" },
            ["capitalHint"] = new[] { "المس إحدى أراضيك المضيئة لتجعلها عاصمتك. تحصل على حصن مجاني، وإذا سقطت تخسر نصف مواردك.", "Tap one of your glowing lands to make it your capital. It gets a free fort, and if it falls you lose half your resources." },
            ["capitalSent"] = new[] { "اخترت عاصمتك: {at}. في انتظار الآخرين…", "Your capital: {at}. Waiting for the others…" },
            ["noCapital"] = new[] { "ليست لديك أراضٍ: في انتظار الآخرين…", "You have no lands: waiting for the others…" },
            ["loadingMap"] = new[] { "تُحمَّل الخريطة…", "Loading the map…" },
            ["takeLand"] = new[] { "خذ هذه الأرض", "Take this land" },
            ["makeCapital"] = new[] { "اجعلها عاصمتي", "Make it my capital" },
            ["cantPickThis"] = new[] { "اختر أرضًا مضيئة", "Pick a glowing land" },
            ["freeLand"] = new[] { "حرّة", "free" },
            ["ownedBy"] = new[] { "صاحبها: {name}", "owner: {name}" },
            ["landInfo"] = new[] { "{terrain} · القيمة {value} · {region}", "{terrain} · value {value} · {region}" },

            // Planning
            ["planningTitle"] = new[] { "التخطيط السري، الجولة {n}", "Secret planning, round {n}" },
            ["ownLandsHint"] = new[] { "المس مدينة في الخريطة الصغيرة لتنزل إليها. اسحب لتتحرّك، وقرّب بإصبعين.", "Tap a town on the small map to go down to it. Drag to move, and pinch to zoom." },
            ["resourcesLeft"] = new[] { "متبقٍّ: هجوم {a} · دفاع {d}", "Left: attack {a} · defence {d}" },
            ["recruitUnit"] = new[] { "+ {unit}", "+ {unit}" },
            ["moves"] = new[] { "التحركات", "Moves" },
            ["attackTo"] = new[] { "هجوم على {at}", "Attack {at}" },
            ["moveTo"] = new[] { "تحريك إلى {at}", "Move to {at}" },
            ["targetsBlocked"] = new[] { "{lands}: {reason}", "{lands}: {reason}" },
            ["training"] = new[] { "يتدرّب: {units}", "Training: {units}" },
            ["orders"] = new[] { "أوامرك", "Your orders" },
            ["noOrders"] = new[] { "لا أوامر: جيوشك تبقى في مكانها وتدافع.", "No orders: your armies stay and defend." },
            ["winChance"] = new[] { "فرصة الفوز: {p}%", "Win chance: {p}%" },
            ["done"] = new[] { "انتهيت", "I'm done" },
            ["changeOrders"] = new[] { "تعديل أوامري", "Change my orders" },
            ["doneWaiting"] = new[] { "أنت جاهز. ينتهي التخطيط عندما يضغط الجميع «انتهيت»، أو عند انتهاء الوقت.", "You're done. Planning ends when everyone has pressed \"I'm done\", or when the time runs out." },
            ["donePlayers"] = new[] { "انتهى {n} من {total}", "{n} of {total} done" },
            ["rebelPlan"] = new[] { "أنت متمرّد: لا أرض لك. يمكنك أن تهب مواردك للاعب، أو أن تجنّد جيشًا متمرّدًا في أرض كانت لك.", "You are a rebel: you have no land. You can give your resources to a player, or raise a rebel army in a land you used to own." },

            // Orders, as the screens list them
            ["orderRecruit"] = new[] { "تجنيد {units} في {at}", "Recruit {units} in {at}" },
            ["orderAttack"] = new[] { "هجوم على {to} من {from}: {units}", "Attack {to} from {from}: {units}" },
            ["orderMove"] = new[] { "تحريك {units} من {from} إلى {to}", "Move {units} from {from} to {to}" },
            ["withHero"] = new[] { "مع البطل", "with the hero" },
            ["orderBuild"] = new[] { "بناء {building} في {at}", "Build: {building} in {at}" },
            ["orderPhantom"] = new[] { "جيش وهمي من {from} إلى {to}", "Phantom army from {from} to {to}" },
            ["orderSpell"] = new[] { "تعويذة {hero}", "{hero}'s spell" },
            ["orderPactOffer"] = new[] { "عرض تحالف على {name}", "Pact offer to {name}" },
            ["orderPactAccept"] = new[] { "قبول تحالف {name}", "Accept {name}'s pact" },
            ["orderCapital"] = new[] { "عاصمة جديدة: {at}", "New capital: {at}" },
            ["orderBonus"] = new[] { "المكافآت إلى: {resource}", "Bonuses to: {resource}" },
            ["orderGift"] = new[] { "هبة إلى {name}: هجوم {a} · دفاع {d}", "Gift to {name}: attack {a} · defence {d}" },
            ["orderRebelArmy"] = new[] { "جيش متمرّد في {at}: {units}", "Rebel army in {at}: {units}" },
            ["seenMove"] = new[] { "جيش من {from} إلى {to}: {units}", "Army from {from} to {to}: {units}" },
            ["orderUnknown"] = new[] { "أمر: {type}", "Order: {type}" },

            // The reveal
            ["revealTitle"] = new[] { "كشف الأوامر", "Orders revealed" },
            ["revealNothing"] = new[] { "تعويذة كُشفت هذه الجولة. المعارك بعد لحظات…", "A spell was cast this round. The battles start in a moment…" },
            ["redirectHint"] = new[] { "دراكسن: اختر هدفًا جديدًا لإحدى حركاتك.", "Draxen: choose a new target for one of your moves." },
            ["redirectTo"] = new[] { "إلى {at}", "To {at}" },
            ["redirectSent"] = new[] { "أُرسل تغيير الأمر.", "Change of order sent." },
            ["veyraSaw"] = new[] { "رأت فيرا الأوامر في {at}:", "Veyra saw the orders in {at}:" },
            ["noOrdersThere"] = new[] { "لا أوامر هناك.", "No orders there." },

            // The round's results
            ["resolutionTitle"] = new[] { "نتائج الجولة {n}", "Round {n} results" },
            ["noBattles"] = new[] { "لا معارك هذه الجولة.", "No battles this round." },
            ["battleAssault"] = new[] { "هجوم على {at}", "Attack on {at}" },
            ["battleCrossed"] = new[] { "جيشان تقاطعا بين {at} و{from}", "Armies met between {at} and {from}" },
            ["battleAttackers"] = new[] { "المهاجمون تقاتلوا أولًا عند {at}", "Attackers fought each other first at {at}" },
            ["sideStrength"] = new[] { "{name}: قوة {s}", "{name}: strength {s}" },
            ["neutralGarrison"] = new[] { "الحامية المحايدة", "the neutral garrison" },
            ["wins"] = new[] { "الفائز: {name}", "Winner: {name}" },
            ["lost"] = new[] { "خسر {name}: {units}", "{name} lost {units}" },
            ["evCaptured"] = new[] { "{by} استولى على {at}", "{by} captured {at}" },
            ["evCapitalFell"] = new[] { "سقطت عاصمة {owner}! {by} أخذ {a} هجوم و{d} دفاع", "{owner}'s capital fell! {by} took {a} attack and {d} defence" },
            ["evHeroWounded"] = new[] { "بطل {player} جُرح", "{player}'s hero was wounded" },
            ["evRebel"] = new[] { "{player} فقد كل أراضيه وأصبح متمرّدًا", "{player} lost every land and became a rebel" },
            ["evRegion"] = new[] { "{by} أكمل منطقة {region}", "{by} completed the {region} region" },
            ["evUpkeep"] = new[] { "{player} لم يستطع دفع صيانة الجيش وخسر {units}", "{player} couldn't pay army upkeep and lost {units}" },
            ["evSpell"] = new[] { "{player} استعمل تعويذة {hero}", "{player} cast {hero}'s spell" },
            ["evTraitor"] = new[] { "{player} خان حليفه", "{player} betrayed an ally" },
            ["evPact"] = new[] { "{a} و{b} وقّعا تحالفًا حتى الجولة {r}", "{a} and {b} signed a pact until round {r}" },
            ["evRebelReturned"] = new[] { "{player} عاد من التمرد واستعاد {at}", "{player} is back from the rebels, with {at}" },
            ["evSpoils"] = new[] { "{player} دافع عن {at} وربح {attack} هجوم", "{player} defended {at} and gained {attack} attack" },
            ["income"] = new[] { "نهاية الجولة: دُفع الدخل والمجنَّدون أصبحوا جاهزين.", "End of round: income paid, and recruits are now ready." },
            ["waitingNextRound"] = new[] { "الجولة التالية قريبًا…", "The next round is coming…" },
            ["ranking"] = new[] { "الترتيب", "Ranking" },
            ["landsCount"] = new[] { "أراضٍ: {n}", "lands: {n}" },
            ["pointsCount"] = new[] { "نقاط: {n}", "points: {n}" },

            // The end of the match
            ["resultsTitle"] = new[] { "النتائج", "Results" },
            ["winnerIs"] = new[] { "الفائز: {name}", "{name} wins!" },
            ["winnerTieBreak"] = new[] { "الفائز بعد سؤال كسر التعادل: {name}", "{name} wins after the tie-break question." },
            ["youWon"] = new[] { "فزت!", "You won!" },
            ["backHome"] = new[] { "العودة إلى الشاشة الرئيسية", "Back to the home screen" },
        };

        public static readonly Dictionary<string, string[]> Heroes = new()
        {
            ["veyra"] = new[] { "فيرا، الكشّافة", "Veyra, the Scout" },
            ["korrik"] = new[] { "كوريك، القائد", "Korrik, the Commander" },
            ["draxen"] = new[] { "دراكسن، الاستراتيجي", "Draxen, the Strategist" },
            ["brakka"] = new[] { "براكا، الحارسة", "Brakka, the Guardian" },
            ["tivor"] = new[] { "تيفور، المهندس", "Tivor, the Engineer" },
            ["mirell"] = new[] { "ميريل، الوكيلة", "Mirell, the Steward" },
        };

        public static readonly Dictionary<string, string[]> HeroShortNames = new()
        {
            ["veyra"] = new[] { "فيرا", "Veyra" },
            ["korrik"] = new[] { "كوريك", "Korrik" },
            ["draxen"] = new[] { "دراكسن", "Draxen" },
            ["brakka"] = new[] { "براكا", "Brakka" },
            ["tivor"] = new[] { "تيفور", "Tivor" },
            ["mirell"] = new[] { "ميريل", "Mirell" },
        };

        public static readonly Dictionary<string, string[]> Spells = new()
        {
            ["veyra"] = new[] { "تكشف أوامر العدو في أرضَيْن قبل المعارك.", "Reveals the orders of two enemy lands before the battles." },
            ["korrik"] = new[] { "تجنيد مجاني: 3 مشاة في إحدى أراضيه.", "Free recruits: 3 infantry in one of his lands." },
            ["draxen"] = new[] { "يغيّر أمر جيش بعد كشف الأوامر.", "Changes one army's order after the orders are revealed." },
            ["brakka"] = new[] { "درع: لا يمكن أخذ الأرض التي هي فيها هذه الجولة.", "Shield: the land she is in can't be captured this round." },
            ["tivor"] = new[] { "في هجوم، يهدم مستوى حصن قبل المعركة.", "In an attack, knocks down one fort level before the battle." },
            ["mirell"] = new[] { "بعد المعركة، يعود نصف جنودها الذين سقطوا.", "After a battle, half of her fallen units come back." },
        };

        public static readonly Dictionary<string, string[]> UnitNames = new()
        {
            ["infantry"] = new[] { "مشاة", "infantry" },
            ["archer"] = new[] { "رماة", "archers" },
            ["cavalry"] = new[] { "فرسان", "cavalry" },
        };

        public static readonly Dictionary<string, string[]> Terrains = new()
        {
            ["mountains"] = new[] { "جبال", "mountains" },
            ["desert"] = new[] { "صحراء", "desert" },
            ["plains"] = new[] { "سهول", "plains" },
            ["coast"] = new[] { "ساحل", "coast" },
            ["forest"] = new[] { "غابة", "forest" },
            ["swamp"] = new[] { "مستنقع", "swamp" },
            ["snow"] = new[] { "ثلج", "snow" },
        };

        public static readonly Dictionary<string, string[]> Regions = new()
        {
            ["the-heartlands"] = new[] { "أرض القلب", "The Heartlands" },
            ["greenwood"] = new[] { "الغابة الخضراء", "Greenwood" },
            ["sapphire-coast"] = new[] { "الساحل الياقوتي", "Sapphire Coast" },
            ["frostpeaks"] = new[] { "قمم الصقيع", "Frostpeaks" },
            ["southern-sands"] = new[] { "الرمال الجنوبية", "Southern Sands" },
            ["northmarch"] = new[] { "الثغور الشمالية", "Northmarch" },
            ["golden-fields"] = new[] { "الحقول الذهبية", "Golden Fields" },
            ["shadow-hills"] = new[] { "التلال المظلمة", "Shadow Hills" },
        };

        public static readonly Dictionary<string, string[]> Buildings = new()
        {
            ["fort"] = new[] { "حصن", "fort" },
            ["depot"] = new[] { "مخزن", "depot" },
            ["watchtower"] = new[] { "برج مراقبة", "watchtower" },
        };

        public static readonly Dictionary<string, string[]> Sizes = new()
        {
            ["small"] = new[] { "جيش صغير", "a small army" },
            ["medium"] = new[] { "جيش متوسط", "a medium army" },
            ["large"] = new[] { "جيش كبير", "a large army" },
        };

        public static readonly Dictionary<string, string[]> Resources = new()
        {
            ["attack"] = new[] { "هجوم", "attack" },
            ["defence"] = new[] { "دفاع", "defence" },
        };

        public static readonly Dictionary<string, string[]> Themes = new()
        {
            ["cooking"] = new[] { "الطبخ", "Cooking" },
            ["culture"] = new[] { "الثقافة", "Culture" },
            ["geography"] = new[] { "الجغرافيا", "Geography" },
            ["history"] = new[] { "التاريخ", "History" },
            ["science"] = new[] { "العلوم", "Science" },
            ["sport"] = new[] { "الرياضة", "Sport" },
        };

        public static readonly Dictionary<string, string[]> QuickChats = new()
        {
            ["good-luck"] = new[] { "بالتوفيق!", "Good luck!" },
            ["ready"] = new[] { "جاهز!", "Ready!" },
            ["lets-go"] = new[] { "هيا بنا!", "Let's go!" },
        };

        public static readonly Dictionary<string, string[]> BotLevels = new()
        {
            ["easy"] = new[] { "سهل", "Easy" },
            ["normal"] = new[] { "عادي", "Normal" },
            ["hard"] = new[] { "صعب", "Hard" },
        };

        // docs/data-format.md, ServerError. 'old-app' also opens the "update the app" box.
        public static readonly Dictionary<string, string[]> ServerErrors = new()
        {
            ["bad-message"] = new[] { "حدث خطأ. حاول مرة أخرى.", "Something went wrong. Please try again." },
            ["bad-name"] = new[] { "الاسم يجب أن يكون من 1 إلى 16 حرفًا.", "The name must be 1 to 16 characters." },
            ["bad-seats"] = new[] { "عدد المقاعد يجب أن يكون من 2 إلى 6.", "Seats must be 2 to 6." },
            ["room-not-found"] = new[] { "لا توجد غرفة بهذا الرمز.", "No room has this code." },
            ["room-full"] = new[] { "هذه الغرفة ممتلئة.", "This room is full." },
            ["match-started"] = new[] { "بدأت المباراة في هذه الغرفة.", "The match in this room has already started." },
            ["hero-taken"] = new[] { "هذا البطل اختاره لاعب آخر.", "Another player took this hero." },
            ["team-mode-only"] = new[] { "الفرق موجودة في نمط الفرق فقط.", "Teams exist only in team mode." },
            ["bad-team"] = new[] { "هذا الفريق غير موجود في هذه الغرفة.", "This team doesn't exist in this room." },
            ["not-host"] = new[] { "المضيف وحده يمكنه فعل هذا.", "Only the host can do this." },
            ["heroes-missing"] = new[] { "يجب أن يختار كل لاعب بطلًا قبل البداية.", "Every player must pick a hero before the start." },
            ["not-in-room"] = new[] { "أنت لست في غرفة.", "You are not in a room." },
            ["wrong-phase"] = new[] { "لا يمكن فعل هذا الآن.", "You can't do that now." },
            ["not-your-turn"] = new[] { "ليس دورك.", "It's not your turn." },
            ["not-pickable"] = new[] { "لا يمكنك اختيار هذه الأرض.", "You can't pick this land." },
            ["already-answered"] = new[] { "لقد أجبت بالفعل.", "You already answered." },
            ["bad-redirect"] = new[] { "لا يمكن تغيير هذا الأمر.", "This order can't be changed." },
            ["bad-token"] = new[] { "لم نجد مقعدك؛ ربما أُغلقت الغرفة.", "Your seat wasn't found; the room may have closed." },
            ["server-full"] = new[] { "الخادم ممتلئ، حاول مرة أخرى بعد بضع دقائق.", "The server is full. Try again in a few minutes." },
            ["old-app"] = new[] { "هذه النسخة من اللعبة قديمة: حدّثها.", "This version of the game is too old: update it." },
        };

        // docs/data-format.md, OrderError. The app says "land" where the ids and the browser page say "governorate" (#106).
        public static readonly Dictionary<string, string[]> OrderErrors = new()
        {
            ["unknown-player"] = new[] { "لاعب غير معروف.", "Unknown player." },
            ["unknown-governorate"] = new[] { "أرض غير معروفة.", "Unknown land." },
            ["path-length"] = new[] { "الجيش يتحرك أرضًا أو أرضَيْن فقط.", "An army moves 1 or 2 lands." },
            ["not-neighbour"] = new[] { "هاتان الأرضان غير متجاورتين.", "These lands are not neighbours." },
            ["not-your-governorate"] = new[] { "يجب أن يبدأ الجيش من أرض تملكها.", "The army must start in one of your lands." },
            ["not-whole-units"] = new[] { "عدد الوحدات يجب أن يكون عددًا صحيحًا.", "Units must be whole numbers." },
            ["no-units"] = new[] { "اختر وحدة واحدة على الأقل أو البطل.", "Choose at least one unit or the hero." },
            ["not-enough-units"] = new[] { "لا توجد وحدات جاهزة كافية هناك.", "Not enough ready units there." },
            ["hero-not-there"] = new[] { "بطلك ليس في هذه الأرض.", "Your hero is not there." },
            ["hero-wounded"] = new[] { "بطلك جريح هذه الجولة.", "Your hero is wounded this round." },
            ["hero-already-moving"] = new[] { "البطل يرافق جيشًا واحدًا فقط.", "The hero goes with one army only." },
            ["cavalry-only"] = new[] { "الفرسان وحدهم يتحركون أرضَيْن.", "Only cavalry move 2 lands." },
            ["path-not-own"] = new[] { "حركة الأرضَيْن تمر عبر أرض تملكها.", "A 2-land move passes through your own land." },
            ["cavalry-terrain"] = new[] { "في الجبال والصحراء يتحرك الفرسان أرضًا واحدة.", "In mountains or desert, cavalry move 1 land." },
            ["team-mate"] = new[] { "التحرك إلى أرض زميل غير متاح بعد.", "Moving into a team mate's land is not available yet." },
            ["protected"] = new[] { "هذه الأرض احتُلّت للتو ولا يمكن مهاجمتها هذه الجولة.", "This land was just captured and cannot be attacked this round." },
            ["over-10-units"] = new[] { "لا يمكن الهجوم على أرض بأكثر من 10 وحدات.", "At most 10 units can attack one land." },
            ["not-owned"] = new[] { "هذه الأرض ليست لك.", "This land is not yours." },
            ["rebel"] = new[] { "المتمردون لا يستطيعون ذلك.", "Rebels cannot do this." },
            ["invalid-count"] = new[] { "العدد يجب أن يكون 1 أو أكثر.", "The number must be 1 or more." },
            ["governorate-full"] = new[] { "الأرض ممتلئة: 10 وحدات كحد أقصى مع المجنَّدين.", "The land is full: 10 units at most, recruits included." },
            ["not-enough-attack"] = new[] { "موارد الهجوم غير كافية.", "Not enough attack resources." },
            ["not-enough-defence"] = new[] { "موارد الدفاع غير كافية.", "Not enough defence resources." },
            ["building-exists"] = new[] { "هذا المبنى موجود هنا مسبقًا.", "This building is already here." },
            ["fort-max"] = new[] { "الحصن في أقصى مستوى (2).", "The fort is at its maximum level (2)." },
            ["not-rebel"] = new[] { "هذا متاح للمتمردين فقط.", "Only rebels can do this." },
            ["self"] = new[] { "لا يمكنك فعل ذلك مع نفسك.", "You can't do this with yourself." },
            ["wrong-hero"] = new[] { "هذه التعويذة لبطل آخر.", "This spell belongs to another hero." },
            ["no-spells-left"] = new[] { "استعملت تعويذتيك في هذه المباراة.", "You have used both your spells this match." },
            ["spell-cooldown"] = new[] { "لا يمكن استعمال التعويذة في جولتين متتاليتين.", "You can't cast a spell two rounds in a row." },
            ["one-spell"] = new[] { "تعويذة واحدة فقط في كل جولة.", "Only one spell per round." },
            ["no-spell"] = new[] { "لتغيير أمر بعد الكشف، يجب أن يستعمل دراكسن تعويذته هذه الجولة.", "To change an order after the reveal, Draxen must cast his spell this round." },
            ["bad-target"] = new[] { "لا يمكن استهداف هذه الأرض.", "You can't target this land." },
            ["traitor"] = new[] { "لا يمكنك عقد تحالف جديد وأنت تحمل علامة الخائن.", "You can't make a new pact while you carry the Traitor mark." },
            ["great-war"] = new[] { "لا تحالفات جديدة في الحرب الكبرى.", "No new pacts during the Great War." },
            ["already-in-pact"] = new[] { "بينكما تحالف بالفعل.", "You already have a pact with this player." },
            ["no-offer"] = new[] { "لا يوجد عرض من هذا اللاعب لقبوله.", "There is no offer from this player to accept." },
            ["not-former"] = new[] { "جيش المتمردين يظهر فقط في أرض كانت لك.", "A rebel army can only appear in a land you used to own." },
            ["rebel-army-max"] = new[] { "جيش متمرد واحد في كل جولة، 5 وحدات كحد أقصى.", "One rebel army per round, 5 units at most." },
            ["recruit-limit"] = new[] { "لا تجنّد هذه الأرض في كل جولة أكثر من قيمتها (من 1 إلى 3).", "This land can recruit only its value in units each round (1 to 3)." },
        };
    }
}
