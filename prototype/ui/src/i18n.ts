// Every player-facing text, in Arabic and English. Arabic is shown right to left.
import type { HeroId, OrderError, RegionId, Resource, Terrain, UnitType } from '@game/engine';

export type Lang = 'ar' | 'en';

let lang: Lang = (localStorage.getItem('lang') as Lang | null) ?? 'ar';

export function getLang(): Lang {
  return lang;
}

export function setLang(next: Lang): void {
  lang = next;
  localStorage.setItem('lang', next);
  document.documentElement.lang = next;
  document.documentElement.dir = next === 'ar' ? 'rtl' : 'ltr';
}
setLang(lang);

type Text = { ar: string; en: string };
const T = <K extends string>(table: Record<K, Text>) => table;

const STRINGS = T({
  title: { ar: 'حرب الولايات', en: 'War of the Governorates' },
  subtitle: { ar: 'نموذج أولي', en: 'Prototype' },
  language: { ar: 'English', en: 'العربية' },
  players: { ar: 'اللاعبون', en: 'Players' },
  addPlayer: { ar: 'إضافة لاعب', en: 'Add player' },
  remove: { ar: 'حذف', en: 'Remove' },
  name: { ar: 'الاسم', en: 'Name' },
  hero: { ar: 'البطل', en: 'Hero' },
  start: { ar: 'ابدأ المباراة', en: 'Start the match' },
  playerN: { ar: 'لاعب {n}', en: 'Player {n}' },
  passTo: { ar: 'مرّر الهاتف إلى {name}', en: 'Pass the phone to {name}' },
  passHint: { ar: 'لا ينظر أحد آخر إلى الشاشة.', en: 'Nobody else looks at the screen.' },
  ready: { ar: 'أنا جاهز', en: "I'm ready" },
  splitTitle: { ar: 'تقسيم الولايات: سؤال {n} من {total}', en: 'Splitting the governorates: question {n} of {total}' },
  roundQuestionTitle: { ar: 'سؤال الجولة {n}', en: 'Round {n} question' },
  timeLeft: { ar: 'الوقت المتبقي: {s} ث', en: 'Time left: {s} s' },
  yourAnswer: { ar: 'إجابتك', en: 'Your answer' },
  submit: { ar: 'تأكيد', en: 'Submit' },
  tooLate: { ar: 'انتهى الوقت: لا تُحتسب الإجابة.', en: 'Time is up: the answer does not count.' },
  answerWas: { ar: 'الإجابة الصحيحة: {answer}', en: 'Right answer: {answer}' },
  nobodyRight: { ar: 'لم يُجب أحد بشكل صحيح: سؤال جديد.', en: 'Nobody was right: a new question.' },
  winnerPicks: { ar: '{name}، اختر ولاية حرّة على الخريطة.', en: '{name}, pick a free governorate on the map.' },
  correctList: { ar: 'إجابات صحيحة: {names}', en: 'Correct: {names}' },
  nobody: { ar: 'لا أحد', en: 'nobody' },
  continue: { ar: 'متابعة', en: 'Continue' },
  capitalTitle: { ar: '{name}، اختر عاصمتك سرًّا.', en: '{name}, choose your capital in secret.' },
  capitalHint: { ar: 'العاصمة تحصل على حصن مجاني. إذا سقطت تخسر نصف مواردك.', en: 'Your capital gets a free fort. If it falls you lose half your resources.' },
  confirm: { ar: 'تأكيد', en: 'Confirm' },
  planningTitle: { ar: '{name}: التخطيط السري، الجولة {n}', en: '{name}: secret planning, round {n}' },
  planHint: { ar: 'اضغط على ولاية لك، ثم على ولاية مجاورة لتحريك جيش أو للهجوم.', en: 'Tap one of your governorates, then a neighbouring one to move an army or attack.' },
  from: { ar: 'من', en: 'from' },
  to: { ar: 'إلى', en: 'to' },
  armyIn: { ar: 'الجيش في: {name}', en: 'Army in: {name}' },
  via: { ar: 'عبر', en: 'via' },
  withHero: { ar: 'مع البطل', en: 'With the hero' },
  addOrder: { ar: 'إضافة الأمر', en: 'Add order' },
  cancel: { ar: 'إلغاء', en: 'Cancel' },
  orders: { ar: 'أوامرك', en: 'Your orders' },
  noOrders: { ar: 'لا أوامر: جيوشك تبقى في مكانها وتدافع.', en: 'No orders: your armies stay and defend.' },
  attack: { ar: 'هجوم', en: 'Attack' },
  move: { ar: 'تحريك', en: 'Move' },
  winChance: { ar: 'فرصة الفوز التقديرية: {p}%', en: 'Estimated win chance: {p}%' },
  winChanceNote: { ar: 'تقدير حسب الحجم الظاهر للجيش المدافع.', en: 'Estimated from the defending army’s visible size.' },
  done: { ar: 'انتهيت', en: "I'm done" },
  notYet: { ar: 'قريبًا', en: 'Coming soon' },
  notYetHint: { ar: 'التعاويذ والتحالفات وجيوش المتمردين تأتي مع المحرك (#6).', en: 'Spells, pacts and rebel armies come with the engine (#6).' },
  resources: { ar: 'هجوم {a} · دفاع {d}', en: 'Attack {a} · Defence {d}' },
  governoratesCount: { ar: '{n} ولايات', en: '{n} governorates' },
  points: { ar: '{n} نقاط', en: '{n} points' },
  resolutionTitle: { ar: 'نتائج الجولة {n}', en: 'Round {n} results' },
  noBattles: { ar: 'لا معارك هذه الجولة.', en: 'No battles this round.' },
  battleAssault: { ar: 'هجوم على {at}', en: 'Attack on {at}' },
  battleCrossed: { ar: 'جيشان تقاطعا بين {at} و{from}', en: 'Armies met between {at} and {from}' },
  battleAttackers: { ar: 'المهاجمون تقاتلوا أولًا عند {at}', en: 'Attackers fought each other first at {at}' },
  strength: { ar: 'قوة {s}', en: 'strength {s}' },
  wins: { ar: 'الفائز: {name}', en: 'Winner: {name}' },
  lost: { ar: 'خسر {name}: {units}', en: '{name} lost {units}' },
  evCaptured: { ar: '{by} استولى على {at}', en: '{by} captured {at}' },
  evCapitalFell: { ar: 'سقطت عاصمة {owner}! {by} أخذ {a} هجوم و{d} دفاع', en: "{owner}'s capital fell! {by} took {a} attack and {d} defence" },
  evHeroWounded: { ar: 'بطل {player} جُرح', en: "{player}'s hero was wounded" },
  evRebel: { ar: '{player} فقد كل ولاياته وأصبح متمرّدًا', en: '{player} lost every governorate and became a rebel' },
  greatWar: { ar: 'الحرب الكبرى: النقاط مضاعفة!', en: 'The Great War: double points!' },
  nextRound: { ar: 'الجولة التالية', en: 'Next round' },
  endMatch: { ar: 'إنهاء المباراة', en: 'End the match' },
  resultsTitle: { ar: 'النتائج', en: 'Results' },
  tiedNote: { ar: 'تعادل في المركز الأول: سؤال رقمي يحسم (لاحقًا).', en: 'Tied for first: a number question decides (later).' },
  newMatch: { ar: 'مباراة جديدة', en: 'New match' },
  neutral: { ar: 'محايدة', en: 'Neutral' },
  capital: { ar: 'عاصمة', en: 'Capital' },
  roundOf: { ar: 'الجولة {n}، حوالي {m} دقيقة متبقية', en: 'Round {n}, about {m} min left' },
  income: { ar: 'نهاية الجولة: دُفع الدخل والمجنَّدون أصبحوا جاهزين.', en: 'End of round: income paid, and recruits are now ready.' },
  mapAttribution: { ar: '© مساهمو OpenStreetMap', en: '© OpenStreetMap contributors' },
  greaterTunis: { ar: 'تونس الكبرى', en: 'Greater Tunis' },
  mapLegend: { ar: '① قيمة الولاية · ★ عاصمة · ⚑ بطل · ▲ حصن · ◆ مخزن · ◉ برج مراقبة · ص/م/ك جيش صغير/متوسط/كبير', en: '① governorate value · ★ capital · ⚑ hero · ▲ fort · ◆ depot · ◉ watchtower · S/M/L small/medium/large army' },
  resourcesLeft: { ar: 'متبقٍّ بعد أوامرك: هجوم {a} · دفاع {d}', en: 'Left after your orders: attack {a} · defence {d}' },
  bonusTo: { ar: 'المكافآت تذهب إلى:', en: 'Bonuses go to:' },
  recruitHere: { ar: 'تجنيد هنا (جاهزون الجولة القادمة)', en: 'Recruit here (ready next round)' },
  recruit: { ar: 'جنّد', en: 'Recruit' },
  buildHere: { ar: 'بناء هنا', en: 'Build here' },
  phantom: { ar: 'جيش وهمي بدل ذلك ({c} هجوم)', en: 'Send a phantom army instead ({c} attack)' },
  phantomOrder: { ar: 'جيش وهمي', en: 'Phantom army' },
  recruitOrder: { ar: 'تجنيد', en: 'Recruit' },
  buildOrder: { ar: 'بناء', en: 'Build' },
  bonusOrder: { ar: 'المكافآت إلى', en: 'Bonuses to' },
  cost: { ar: '{n} {r}', en: '{n} {r}' },
  evRegion: { ar: '{by} أكمل منطقة {region}', en: '{by} completed the {region} region' },
  bot: { ar: 'روبوت', en: 'Bot' },
  human: { ar: 'لاعب', en: 'Player' },
  botName: { ar: 'روبوت {n}', en: 'Bot {n}' },
  addBot: { ar: 'إضافة روبوت', en: 'Add a bot' },
  vsBots: { ar: 'العب ضد الروبوتات، أو أضف أصدقاء على نفس الهاتف.', en: 'Play against bots, or add friends on the same phone.' },
  heroTaken: { ar: 'كل بطل مرة واحدة في المباراة.', en: 'Each hero only once per match.' },
  true: { ar: 'صحيح', en: 'True' },
  false: { ar: 'خطأ', en: 'False' },
  troops: { ar: 'الجنود: {n}', en: 'Troops: {n}' },
  hudRound: { ar: 'الجولة {n}', en: 'Round {n}' },
  hudLeft: { ar: '{m} د متبقية', en: '{m} min left' },
  planningLeft: { ar: 'التخطيط: {s} ث', en: 'Planning: {s} s' },
  ranking: { ar: 'الترتيب', en: 'Ranking' },
  spellsLeft: { ar: 'تعويذات متبقية: {n}', en: 'Spells left: {n}' },
  castSpell: { ar: 'استعمل التعويذة', en: 'Cast the spell' },
  spellOrder: { ar: 'تعويذة', en: 'Spell' },
  spellPickOwn: { ar: 'اضغط على ولاية من ولاياتك.', en: 'Tap one of your governorates.' },
  spellPickTwo: { ar: 'اضغط على ولايتين للعدو ({n}/2).', en: 'Tap two enemy governorates ({n}/2).' },
  spellPickMove: { ar: 'اختر الهجوم الذي يهدم مستوى حصن:', en: 'Choose the attack that knocks down a fort level:' },
  spellNoMove: { ar: 'أضف هجومًا أولًا.', en: 'Add an attack first.' },
  spellLater: { ar: 'تعويذة دراكسن تأتي لاحقًا (بعد كشف الأوامر).', en: "Draxen's spell comes later (after the orders are revealed)." },
  dragHint: { ar: 'اسحب من ولايتك إلى الهدف. اضغط على ولايتك للتجنيد أو البناء.', en: 'Drag from your governorate to the target. Tap your governorate to recruit or build.' },
  notReachable: { ar: 'لا يمكن الوصول إلى هذه الولاية من هنا.', en: "You can't reach that governorate from here." },
  botsPicked: { ar: 'اختيارات الروبوتات', en: 'The bots picked' },
  picked: { ar: '{name} أخذ {at}', en: '{name} took {at}' },
  rotate: { ar: 'أدر الهاتف أفقيًا للعب.', en: 'Turn your phone sideways to play.' },
  watchBattles: { ar: 'المعارك…', en: 'Battles…' },
  rebelWait: { ar: 'أنت متمرّد: لا أوامر هذه الجولة.', en: 'You are a rebel: no orders this round.' },
  value: { ar: 'القيمة', en: 'value' },
  evSpell: { ar: '{player} استعمل تعويذة {hero}', en: '{player} cast {hero}\'s spell' },
  evTraitor: { ar: '{player} خان حليفه', en: '{player} betrayed an ally' },
  evPact: { ar: '{a} و{b} وقّعا تحالفًا حتى الجولة {r}', en: '{a} and {b} signed a pact until round {r}' },
  evRebelReturned: { ar: '{player} عاد من التمرد واستعاد {at}', en: '{player} is back from the rebels, with {at}' },
  evSpoils: { ar: '{player} دافع عن {at} وربح {attack} هجوم', en: '{player} defended {at} and gained {attack} attack' },
  help: { ar: '؟ مساعدة', en: '? Help' },
  gotIt: { ar: 'فهمت', en: 'Got it' },
  skip: { ar: 'تخطَّ', en: 'Skip' },
  howToTitle: { ar: 'كيف تعطي الأوامر', en: 'How to give orders' },
  howTo1: { ar: 'اسحب من إحدى ولاياتك إلى ولاية مجاورة: تهاجم إن كانت للعدو، وتنقل جيشك إن كانت لك.', en: 'Drag from one of your governorates to a neighbour: an attack if it belongs to someone else, a move if it is yours.' },
  howTo2: { ar: 'في اللوحة اختر عدد الجنود. فرصة الفوز تظهر بالأخضر (جيدة) أو البرتقالي (متعادلة) أو الأحمر (خطرة). ثم اضغط «إضافة الأمر».', en: 'In the panel, choose how many units go. The win chance is green (good), amber (even) or red (risky). Then press "Add order".' },
  howTo3: { ar: 'اضغط على ولاية لك للتجنيد (حتى رقمها الذهبي في كل جولة) أو لبناء حصن أو مخزن أو برج مراقبة.', en: 'Tap one of your governorates to recruit (up to its gold number each round) or to build a fort, depot or watchtower.' },
  howTo4: { ar: 'أسفل الشاشة: تعويذة بطلك، مرتين في المباراة.', en: "Bottom corner: your hero's spell, twice per match." },
  howTo5: { ar: 'اضغط «انتهيت» قبل نهاية الوقت. أوامر الجميع تُنفَّذ في نفس الوقت.', en: 'Press "I\'m done" before the timer ends. Everyone\'s orders happen at the same time.' },
  defendTitle: { ar: 'الدفاع', en: 'Defending' },
  defendDigIn: { ar: 'التحصّن: إذا لم يخرج أي جندي من ولايتك ولم تهاجم منها في جولة، يحصل المدافعون فيها على +8% في الجولة التالية.', en: 'Dig in: if no units leave your governorate and it does not attack for a round, its defenders get +8% next round.' },
  defendSpoils: { ar: 'غنائم الدفاع: إذا صددت هجومًا، تربح نصف ثمن الجنود الذين خسرهم المهاجم (موارد هجوم).', en: 'Spoils of defence: if you stop an attack, you gain half the cost of the units the attacker lost, in attack resources.' },
  legendTitle: { ar: 'ماذا تعني الخريطة', en: 'What the map shows' },
  legendValue: { ar: 'قيمة الولاية (1 إلى 3): دخل أكثر، وعدد الجنود الذين تجنّدهم كل جولة.', en: "The governorate's value (1 to 3): more income, and how many units it can recruit each round." },
  legendArmy: { ar: 'جيش تراه: عدد جنوده بالضبط.', en: 'An army you can see: its exact number of units.' },
  legendSize: { ar: 'جيش لا تراه بالضبط: صغير (1-3)، متوسط (4-6)، كبير (7 أو أكثر).', en: "An army you can't see exactly: small (1-3), medium (4-6), large (7 or more)." },
  legendRecruits: { ar: 'جنود يتدرّبون، جاهزون الجولة القادمة.', en: 'Recruits in training, ready next round.' },
  legendCapital: { ar: 'عاصمة: حصن مجاني، وإذا سقطت يخسر صاحبها نصف موارده.', en: 'A capital: a free fort, and its owner loses half their resources if it falls.' },
  legendHero: { ar: 'مكان البطل.', en: 'Where a hero is.' },
  legendBuildings: { ar: 'حصن (▲▲ مستوى 2)، مخزن، برج مراقبة.', en: 'Fort (▲▲ = level 2), depot, watchtower.' },
  legendColours: { ar: 'كل لون لاعب؛ البيج ولاية محايدة.', en: 'Each colour is a player; beige is neutral.' },
  evUpkeep: { ar: '{player} لم يستطع دفع صيانة الجيش وخسر {units}', en: "{player} couldn't pay army upkeep and lost {units}" },
});

export type Key = keyof typeof STRINGS;

export function t(key: Key, vars: Record<string, string | number> = {}): string {
  return STRINGS[key][lang].replace(/\{(\w+)\}/g, (_, v: string) => String(vars[v] ?? `{${v}}`));
}

const UNITS: Record<UnitType, Text> = {
  infantry: { ar: 'مشاة', en: 'infantry' },
  archer: { ar: 'رماة', en: 'archers' },
  cavalry: { ar: 'فرسان', en: 'cavalry' },
};
export const unitName = (u: UnitType) => UNITS[u][lang];

const TERRAIN: Record<Terrain, Text> = {
  mountains: { ar: 'جبال', en: 'mountains' },
  desert: { ar: 'صحراء', en: 'desert' },
  plains: { ar: 'سهول', en: 'plains' },
  coast: { ar: 'ساحل', en: 'coast' },
};
export const terrainName = (x: Terrain) => TERRAIN[x][lang];

const HEROES: Record<HeroId, Text> = {
  veyra: { ar: 'فيرا، الكشّافة', en: 'Veyra, the Scout' },
  korrik: { ar: 'كوريك، القائد', en: 'Korrik, the Commander' },
  draxen: { ar: 'دراكسن، الاستراتيجي', en: 'Draxen, the Strategist' },
  brakka: { ar: 'براكا، الحارسة', en: 'Brakka, the Guardian' },
  tivor: { ar: 'تيفور، المهندس', en: 'Tivor, the Engineer' },
  mirell: { ar: 'ميريل، الوكيلة', en: 'Mirell, the Steward' },
};
export const heroName = (h: HeroId) => HEROES[h][lang];

const SPELLS: Record<HeroId, Text> = {
  veyra: { ar: 'تكشف أوامر ولايتين للعدو قبل المعارك.', en: 'Reveals the orders of two enemy governorates before the battles.' },
  korrik: { ar: 'تجنيد مجاني: 3 مشاة في ولاية من ولاياته.', en: 'Free recruits: 3 infantry in one of his governorates.' },
  draxen: { ar: 'يغيّر أمر جيش بعد كشف الأوامر.', en: "Changes one army's order after the orders are revealed." },
  brakka: { ar: 'درع: لا يمكن الاستيلاء على ولايتها هذه الجولة.', en: "Shield: her governorate can't be captured this round." },
  tivor: { ar: 'في هجوم، يهدم مستوى حصن قبل المعركة.', en: 'In an attack, knocks down one fort level before the battle.' },
  mirell: { ar: 'بعد المعركة، يعود نصف جنودها الذين سقطوا.', en: 'After a battle, half of her fallen units come back.' },
};
export const heroSpell = (h: HeroId) => SPELLS[h][lang];

const SIZES: Record<'small' | 'medium' | 'large', Text> = {
  small: { ar: 'صغير', en: 'small' },
  medium: { ar: 'متوسط', en: 'medium' },
  large: { ar: 'كبير', en: 'large' },
};
export const sizeName = (s: 'small' | 'medium' | 'large') => SIZES[s][lang];

const RESOURCES: Record<Resource, Text> = { attack: { ar: 'هجوم', en: 'attack' }, defence: { ar: 'دفاع', en: 'defence' } };
export const resourceName = (r: Resource) => RESOURCES[r][lang];

const BUILDINGS: Record<'fort' | 'depot' | 'watchtower', Text> = {
  fort: { ar: 'حصن', en: 'fort' },
  depot: { ar: 'مخزن', en: 'depot' },
  watchtower: { ar: 'برج مراقبة', en: 'watchtower' },
};
export const buildingName = (b: 'fort' | 'depot' | 'watchtower') => BUILDINGS[b][lang];

const REGIONS: Record<RegionId, Text> = {
  'greater-tunis': { ar: 'تونس الكبرى', en: 'Greater Tunis' },
  'north-east': { ar: 'الشمال الشرقي', en: 'North-East' },
  'north-west': { ar: 'الشمال الغربي', en: 'North-West' },
  'centre-east': { ar: 'الوسط الشرقي', en: 'Centre-East' },
  'centre-west': { ar: 'الوسط الغربي', en: 'Centre-West' },
  'south-east': { ar: 'الجنوب الشرقي', en: 'South-East' },
  'south-west': { ar: 'الجنوب الغربي', en: 'South-West' },
};
export const regionName = (r: RegionId) => REGIONS[r][lang];

// The engine returns codes (docs/data-format.md, OrderError); the UI shows them as text.
const ORDER_ERRORS: Record<OrderError, Text> = {
  'unknown-player': { ar: 'لاعب غير معروف.', en: 'Unknown player.' },
  'unknown-governorate': { ar: 'ولاية غير معروفة.', en: 'Unknown governorate.' },
  'path-length': { ar: 'الجيش يتحرك ولاية أو ولايتين فقط.', en: 'An army moves 1 or 2 governorates.' },
  'not-neighbour': { ar: 'هاتان الولايتان غير متجاورتين.', en: 'These governorates are not neighbours.' },
  'not-your-governorate': { ar: 'يجب أن يبدأ الجيش من ولاية تملكها.', en: 'The army must start in one of your governorates.' },
  'not-whole-units': { ar: 'عدد الوحدات يجب أن يكون عددًا صحيحًا.', en: 'Units must be whole numbers.' },
  'no-units': { ar: 'اختر وحدة واحدة على الأقل أو البطل.', en: 'Choose at least one unit or the hero.' },
  'not-enough-units': { ar: 'لا توجد وحدات جاهزة كافية هناك.', en: 'Not enough ready units there.' },
  'hero-not-there': { ar: 'بطلك ليس في هذه الولاية.', en: 'Your hero is not there.' },
  'hero-wounded': { ar: 'بطلك جريح هذه الجولة.', en: 'Your hero is wounded this round.' },
  'hero-already-moving': { ar: 'البطل يرافق جيشًا واحدًا فقط.', en: 'The hero goes with one army only.' },
  'cavalry-only': { ar: 'الفرسان وحدهم يتحركون ولايتين.', en: 'Only cavalry move 2 governorates.' },
  'path-not-own': { ar: 'حركة الولايتين تمر عبر ولاية تملكها.', en: 'A 2-governorate move passes through your own governorate.' },
  'cavalry-terrain': { ar: 'في الجبال والصحراء يتحرك الفرسان ولاية واحدة.', en: 'In mountains or desert, cavalry move 1 governorate.' },
  'team-mate': { ar: 'التحرك إلى ولاية زميل غير متاح بعد.', en: "Moving into a team mate's governorate is not available yet." },
  'protected': { ar: 'هذه الولاية احتُلّت للتو ولا يمكن مهاجمتها هذه الجولة.', en: 'This governorate was just captured and cannot be attacked this round.' },
  'over-10-units': { ar: 'لا يمكن الهجوم على ولاية بأكثر من 10 وحدات.', en: 'At most 10 units can attack one governorate.' },
  'not-owned': { ar: 'هذه الولاية ليست لك.', en: 'This governorate is not yours.' },
  'rebel': { ar: 'المتمردون لا يستطيعون ذلك.', en: 'Rebels cannot do this.' },
  'invalid-count': { ar: 'العدد يجب أن يكون 1 أو أكثر.', en: 'The number must be 1 or more.' },
  'governorate-full': { ar: 'الولاية ممتلئة: 10 وحدات كحد أقصى مع المجنَّدين.', en: 'The governorate is full: 10 units at most, recruits included.' },
  'not-enough-attack': { ar: 'موارد الهجوم غير كافية.', en: 'Not enough attack resources.' },
  'not-enough-defence': { ar: 'موارد الدفاع غير كافية.', en: 'Not enough defence resources.' },
  'building-exists': { ar: 'هذا المبنى موجود هنا مسبقًا.', en: 'This building is already here.' },
  'fort-max': { ar: 'الحصن في أقصى مستوى (2).', en: 'The fort is at its maximum level (2).' },
  'not-rebel': { ar: 'هذا متاح للمتمردين فقط.', en: 'Only rebels can do this.' },
  'self': { ar: 'لا يمكنك فعل ذلك مع نفسك.', en: "You can't do this with yourself." },
  'wrong-hero': { ar: 'هذه التعويذة لبطل آخر.', en: 'This spell belongs to another hero.' },
  'no-spells-left': { ar: 'استعملت تعويذتيك في هذه المباراة.', en: 'You have used both your spells this match.' },
  'spell-cooldown': { ar: 'لا يمكن استعمال التعويذة في جولتين متتاليتين.', en: "You can't cast a spell two rounds in a row." },
  'one-spell': { ar: 'تعويذة واحدة فقط في كل جولة.', en: 'Only one spell per round.' },
  'no-spell': { ar: 'لتغيير أمر بعد الكشف، يجب أن يستعمل دراكسن تعويذته هذه الجولة.', en: 'To change an order after the reveal, Draxen must cast his spell this round.' },
  'bad-target': { ar: 'لا يمكن استهداف هذه الولاية.', en: "You can't target this governorate." },
  'traitor': { ar: 'لا يمكنك عقد معاهدة جديدة وأنت تحمل علامة الخائن.', en: "You can't make a new pact while you carry the Traitor mark." },
  'great-war': { ar: 'لا معاهدات جديدة في الحرب الكبرى.', en: 'No new pacts during the Great War.' },
  'already-in-pact': { ar: 'لديكما معاهدة بالفعل.', en: 'You already have a pact with this player.' },
  'no-offer': { ar: 'لا يوجد عرض من هذا اللاعب لقبوله.', en: 'There is no offer from this player to accept.' },
  'not-former': { ar: 'جيش المتمردين يظهر فقط في ولاية كانت لك.', en: 'A rebel army can only appear in a governorate you used to own.' },
  'rebel-army-max': { ar: 'جيش متمرد واحد في كل جولة، 5 وحدات كحد أقصى.', en: 'One rebel army per round, 5 units at most.' },
  'recruit-limit': { ar: 'لا تجنّد هذه الولاية في كل جولة أكثر من قيمتها (من 1 إلى 3).', en: 'This governorate can recruit only its value in units each round (1 to 3).' },
};
export const orderErrorText = (code: OrderError) => ORDER_ERRORS[code]?.[lang] ?? code;
