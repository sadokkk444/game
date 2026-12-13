// Every player-facing text, in Arabic and English. Arabic is shown right to left.
import type { HeroId, MoveError, Terrain, UnitType } from '@game/engine';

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
  subtitle: { ar: 'نموذج أولي، هاتف واحد يُمرَّر بين اللاعبين', en: 'Prototype, one phone passed between players' },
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
  notYetHint: { ar: 'التجنيد والمباني (#5)، والتعاويذ والتحالفات (#6) تأتي مع المحرك.', en: 'Recruiting and buildings (#5), spells and pacts (#6) come with the engine.' },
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
  mapAttribution: { ar: '© مساهمو OpenStreetMap', en: '© OpenStreetMap contributors' },
  greaterTunis: { ar: 'تونس الكبرى', en: 'Greater Tunis' },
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

const SIZES: Record<'small' | 'medium' | 'large', Text> = {
  small: { ar: 'صغير', en: 'small' },
  medium: { ar: 'متوسط', en: 'medium' },
  large: { ar: 'كبير', en: 'large' },
};
export const sizeName = (s: 'small' | 'medium' | 'large') => SIZES[s][lang];

// The engine returns codes (docs/data-format.md, MoveError); the UI shows them as text.
const MOVE_ERRORS: Record<MoveError, Text> = {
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
};
export const moveErrorText = (code: MoveError) => MOVE_ERRORS[code]?.[lang] ?? code;
