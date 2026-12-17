// Planning help for the Unity app (#97): costs, win chances, options and Draxen's choices.
import { describe, expect, it } from 'vitest';
import {
  ECONOMY, TIMING, assaultWinChance, checkOrders, checkRedirect, leaderOf, orderDetails, planningOptions, previewOrder,
  redirectOptions, rulesView,
} from '../src/index.ts';
import type { MatchState, Order } from '../src/index.ts';
import { map, move, ordersOf, u, warState } from './helpers.ts';

// a (Veyra): tunis 3 inf + 2 archers + 2 cavalry (capital, hero there) and ariana 1 inf.
// b (Korrik): ben-arous 4 inf (capital) and manouba 2 inf. c (Draxen): everything else, 2 inf each.
function scene(): MatchState {
  return warState({ tunis: ['a', u(3, 2, 2)], ariana: ['a', u(1)], 'ben-arous': ['b', u(4)], manouba: ['b', u(2)] });
}

describe('order costs (#97)', () => {
  it('each order costs what it spends, and an order with an error costs nothing', () => {
    const orders: Order[] = [
      { type: 'recruit', at: 'tunis', unit: 'archer', count: 2 },       // 4 attack
      { type: 'build', at: 'ariana', building: 'watchtower' },          // 3 defence
      { type: 'phantom', from: 'tunis', to: 'manouba' },                // 2 attack
      move(['tunis', 'ben-arous'], u(1)),                               // free
      { type: 'pact-offer', to: 'c', payment: { attack: 1, defence: 2 } },
      { type: 'recruit', at: 'tunis', unit: 'cavalry', count: 2 },      // over tunis's limit of 3 units a round
    ];
    const details = orderDetails(scene(), map, 'a', orders);
    expect(details.map((d) => d.cost)).toEqual([
      { attack: 4, defence: 0 }, { attack: 0, defence: 3 }, { attack: 2, defence: 0 }, { attack: 0, defence: 0 },
      { attack: 1, defence: 2 }, { attack: 0, defence: 0 },
    ]);
    expect(checkOrders(scene(), map, 'a', orders)[5]).not.toBeNull();
  });

  it("Tivor's discount is in the cost of a building where he stands", () => {
    const s = scene();
    s.players.find((p) => p.id === 'a')!.hero = 'tivor';
    const [here, away] = orderDetails(s, map, 'a', [
      { type: 'build', at: 'tunis', building: 'fort' }, { type: 'build', at: 'ariana', building: 'fort' },
    ]);
    expect([here!.cost.defence, away!.cost.defence]).toEqual([ECONOMY.buildingCost.fort - 1, ECONOMY.buildingCost.fort]);
  });
});

describe('win chance as the player sees it (#97)', () => {
  it('only for valid attacks; all attacks on one governorate count together', () => {
    const s = scene();
    const orders = [move(['tunis', 'ben-arous'], u(2)), move(['ariana', 'tunis'], u(1)), move(['tunis', 'ben-arous'], u(0, 2)), move(['tunis', 'nabeul'], u(9))];
    const details = orderDetails(s, map, 'a', orders);
    expect(details[1]!.winChance).toBeUndefined();          // into a's own governorate
    expect(details[3]!.winChance).toBeUndefined();          // not enough units
    expect(details[0]!.winChance).toBe(details[2]!.winChance);
    // b's army is hidden: 4 infantry show as 'medium', guessed as 5. ben-arous is b's capital: a level-1 fort is assumed.
    const expected = assaultWinChance({ player: 'a', units: u(2, 2) }, {
      at: 'ben-arous', terrain: 'coast', fort: 1, defender: { player: 'b', units: u(5) }, leader: leaderOf(s), dugIn: false,
    });
    expect(details[0]!.winChance).toBeCloseTo(expected, 10);
  });

  it('never gives away a hidden army: the same chance whatever its real size within its band', () => {
    const s = scene();
    const orders = [move(['tunis', 'ben-arous'], u(2, 1))];
    const before = orderDetails(s, map, 'a', orders)[0]!.winChance;
    s.governorates['ben-arous']!.units = u(6);               // still 'medium'
    s.governorates['ben-arous']!.fort = 2;                   // hidden
    expect(orderDetails(s, map, 'a', orders)[0]!.winChance).toBe(before);
  });

  it('uses the exact army and fort where a watchtower shows them', () => {
    const s = scene();
    s.governorates['tunis']!.watchtower = true;
    const orders = [move(['tunis', 'ben-arous'], u(2, 1))];
    const expected = assaultWinChance({ player: 'a', units: u(2, 1) }, {
      at: 'ben-arous', terrain: 'coast', fort: 0, defender: { player: 'b', units: u(4), hero: 'korrik' }, leader: leaderOf(s), dugIn: false,
    });
    expect(orderDetails(s, map, 'a', orders)[0]!.winChance).toBeCloseTo(expected, 10);
  });

  it('counts the hero going with the army', () => {
    const s = scene();
    const alone = orderDetails(s, map, 'a', [move(['tunis', 'manouba'], u(1))])[0]!.winChance!;
    const withHero = orderDetails(s, map, 'a', [move(['tunis', 'manouba'], u(1), true)])[0]!.winChance!;
    expect(withHero).toBeGreaterThanOrEqual(alone);
    expect(withHero).toBeCloseTo(assaultWinChance({ player: 'a', units: u(1), hero: 'veyra' }, {
      at: 'manouba', terrain: 'plains', fort: 0, defender: { player: 'b', units: u(2) }, leader: leaderOf(s), dugIn: false,
    }), 10);
  });
});

describe('preview (#97)', () => {
  it('checks one more order as checkOrders would, without changing the list', () => {
    const s = scene();
    const orders: Order[] = [{ type: 'recruit', at: 'tunis', unit: 'cavalry', count: 3 }];   // 9 of 10 attack
    const ok = previewOrder(s, map, 'a', orders, { type: 'recruit', at: 'ariana', unit: 'infantry', count: 1 });
    expect(ok).toEqual({ result: null, detail: { cost: { attack: 1, defence: 0 } } });
    const short = previewOrder(s, map, 'a', orders, { type: 'recruit', at: 'ariana', unit: 'archer', count: 1 });
    expect(short.result).toBe('not-enough-attack');
    expect(short.detail.cost).toEqual({ attack: 0, defence: 0 });
    expect(orders).toHaveLength(1);
  });

  it("an attack's preview counts the attacks already in the list", () => {
    const s = scene();
    const orders = [move(['tunis', 'manouba'], u(2))];
    const preview = previewOrder(s, map, 'a', orders, move(['ariana', 'manouba'], u(1)));
    expect(preview.detail.winChance).toBe(orderDetails(s, map, 'a', [...orders, move(['ariana', 'manouba'], u(1))])[1]!.winChance);
  });
});

describe('planning options (#97)', () => {
  it('resources left, free units and the hero after the orders so far', () => {
    const o = planningOptions(scene(), map, 'a', [
      move(['tunis', 'ben-arous'], u(1, 0, 1), true), { type: 'build', at: 'tunis', building: 'fort' },
    ]);
    expect(o.left).toEqual({ attack: 10, defence: 6 });
    expect(o.governorates['tunis']!.free).toEqual(u(2, 2, 1));
    expect(o.governorates['tunis']!.hero).toBe(false);
    expect(Object.keys(o.governorates)).toEqual(['tunis', 'ariana']);
    expect(planningOptions(scene(), map, 'a', []).governorates['tunis']!.hero).toBe(true);
  });

  it('recruits: the most one more order may add, by unit type', () => {
    const s = scene();
    expect(planningOptions(s, map, 'a', []).governorates['tunis']!.recruit).toEqual(u(3, 3, 3));   // tunis is worth 3
    s.players.find((p) => p.id === 'a')!.attack = 5;
    expect(planningOptions(s, map, 'a', []).governorates['tunis']!.recruit).toEqual(u(3, 2, 1));
    const after = planningOptions(s, map, 'a', [{ type: 'recruit', at: 'tunis', unit: 'infantry', count: 2 }]);
    expect(after.governorates['tunis']!.recruit).toEqual(u(1, 1, 1));
  });

  it('buildings: cost and whether each is allowed', () => {
    const s = scene();
    s.governorates['ariana']!.watchtower = true;
    const o = planningOptions(s, map, 'a', [{ type: 'build', at: 'ariana', building: 'fort' }, { type: 'build', at: 'ariana', building: 'fort' }]);
    expect(o.governorates['ariana']!.build).toEqual({
      fort: { cost: 4, error: 'fort-max' }, depot: { cost: 4, error: 'not-enough-defence' }, watchtower: { cost: 3, error: 'building-exists' },
    });
  });

  it('targets: neighbours, and two steps through own land for cavalry', () => {
    const o = planningOptions(scene(), map, 'a', []);
    const targets = o.governorates['tunis']!.targets;
    expect(targets.map((t) => t.at).sort()).toEqual(['ariana', 'ben-arous', 'bizerte', 'manouba']);
    expect(targets.find((t) => t.at === 'ariana')).toEqual({ at: 'ariana', path: ['tunis', 'ariana'], attack: false, cavalryOnly: false, error: null });
    expect(targets.find((t) => t.at === 'bizerte')).toEqual({ at: 'bizerte', path: ['tunis', 'ariana', 'bizerte'], attack: true, cavalryOnly: true, error: null });
  });

  it('targets say why no army may go there', () => {
    const s = scene();
    s.governorates['manouba']!.protectedUntilRound = 1;
    const tunis = planningOptions(s, map, 'a', [move(['tunis', 'ben-arous'], u(3, 2, 2))]).governorates['tunis']!.targets;
    expect(tunis.find((t) => t.at === 'manouba')!.error).toBe('protected');
    // Every unit is already sent: only the hero could still go.
    expect(tunis.find((t) => t.at === 'ariana')!.error).toBeNull();
    const t2 = warState({ 'ben-arous': ['a', u(0, 0, 3)], zaghouan: ['a', u(1)] });
    const kairouan = planningOptions(t2, map, 'a', []).governorates['ben-arous']!.targets.find((t) => t.at === 'kairouan')!;
    expect(kairouan).toMatchObject({ path: ['ben-arous', 'zaghouan', 'kairouan'], cavalryOnly: true, error: 'cavalry-terrain' });
  });

  it('a target that already gets 10 attacking units is full', () => {
    const s = scene();
    s.governorates['tunis']!.units = u(10);
    s.governorates['ariana']!.units = u(2);
    const o = planningOptions(s, map, 'a', [move(['tunis', 'manouba'], u(10))]);
    expect(o.governorates['ariana']!.targets.find((t) => t.at === 'manouba')!.error).toBe('over-10-units');
  });

  it('phantom armies: neighbours, while attack lasts', () => {
    const s = scene();
    expect(planningOptions(s, map, 'a', []).governorates['tunis']!.phantom).toEqual(['ariana', 'ben-arous', 'manouba']);
    s.players.find((p) => p.id === 'a')!.attack = 1;
    expect(planningOptions(s, map, 'a', []).governorates['tunis']!.phantom).toEqual([]);
  });

  it('every option listed is allowed by checkOrders, and one more is not', () => {
    const s = scene();
    const base: Order[] = [move(['tunis', 'manouba'], u(1)), { type: 'recruit', at: 'ariana', unit: 'archer', count: 1 }];
    const o = planningOptions(s, map, 'a', base);
    const last = (order: Order) => checkOrders(s, map, 'a', [...base, order])[base.length];
    for (const [at, g] of Object.entries(o.governorates)) {
      for (const unit of ['infantry', 'archer', 'cavalry'] as const) {
        if (g.recruit[unit] > 0) expect(last({ type: 'recruit', at, unit, count: g.recruit[unit] })).toBeNull();
        expect(last({ type: 'recruit', at, unit, count: g.recruit[unit] + 1 })).not.toBeNull();
      }
      for (const [building, b] of Object.entries(g.build)) {
        expect(last({ type: 'build', at, building: building as 'fort' })).toBe(b.error);
      }
      for (const to of g.phantom) expect(last({ type: 'phantom', from: at, to })).toBeNull();
      for (const t of g.targets.filter((x) => x.error === null)) {
        expect(last(move(t.path, t.cavalryOnly ? u(0, 0, 1) : u(1)))).toBeNull();
      }
    }
  });

  it("spells: Veyra's targets, and why no spell may be added", () => {
    const s = scene();
    const o = planningOptions(s, map, 'a', []);
    expect(o.spell.error).toBeNull();
    expect(o.spell.targets).toHaveLength(22);
    expect(o.spell.targets).not.toContain('tunis');
    expect(planningOptions(s, map, 'a', [{ type: 'spell', hero: 'veyra', targets: ['sfax', 'gabes'] }]).spell).toEqual({ error: 'one-spell' });
    s.players.find((p) => p.id === 'a')!.spellsUsed = 2;
    expect(planningOptions(s, map, 'a', []).spell).toEqual({ error: 'no-spells-left' });
  });

  it("spells: Korrik where 3 more units fit, Brakka where she stands, Tivor's valid attacks", () => {
    const s = scene();
    s.governorates['manouba']!.units = u(8);
    expect(planningOptions(s, map, 'b', []).spell).toEqual({ error: null, targets: ['ben-arous'] });
    const b = s.players.find((p) => p.id === 'b')!;
    b.hero = 'brakka';
    expect(planningOptions(s, map, 'b', []).spell).toEqual({ error: null, targets: ['ben-arous'] });
    b.hero = 'tivor';
    const orders = [move(['ben-arous', 'tunis'], u(1)), move(['manouba', 'ben-arous'], u(1)), move(['ben-arous', 'nabeul'], u(1))];
    expect(planningOptions(s, map, 'b', orders).spell).toEqual({ error: null, moves: [0, 2] });
  });

  it('a new capital only in solo mode, after losing it', () => {
    const s = scene();
    expect(planningOptions(s, map, 'a', []).capital).toEqual([]);
    delete s.players.find((p) => p.id === 'a')!.capital;
    expect(planningOptions(s, map, 'a', []).capital).toEqual(['tunis', 'ariana']);
  });

  it('pacts: offers to each player once, and acceptance of offers received', () => {
    const s = scene();
    expect(planningOptions(s, map, 'a', []).pactOffer).toEqual(['b', 'c']);
    expect(planningOptions(s, map, 'a', [{ type: 'pact-offer', to: 'b' }]).pactOffer).toEqual(['c']);
    expect(planningOptions(s, map, 'a', []).pactAccept).toEqual([]);
    s.pactOffers = [{ from: 'c', to: 'a', round: 0 }];
    expect(planningOptions(s, map, 'a', []).pactAccept).toEqual(['c']);
    s.warEndsAt = s.phaseEndsAt + TIMING.greatWarMs - 1;     // planning ends in the Great War: no new pacts
    expect(planningOptions(s, map, 'a', []).pactOffer).toEqual([]);
  });

  it('rebels: gifts, and the former governorates where a rebel army may appear', () => {
    const s = warState({ tunis: ['b', u(2)], ariana: ['b'] });
    const a = s.players.find((p) => p.id === 'a')!;
    Object.assign(a, { rebel: true, attack: 2, defence: 0, formerGovernorates: ['tunis', 'ariana'] });
    delete a.capital;
    delete a.heroAt;
    s.governorates['ariana']!.protectedUntilRound = 1;
    const o = planningOptions(s, map, 'a', []);
    expect(o).toMatchObject({ governorates: {}, gift: ['b', 'c'], rebelArmy: ['tunis'], capital: [], spell: { error: 'rebel' } });
    expect(planningOptions(s, map, 'b', []).gift).toEqual([]);
  });
});

describe("Draxen's choices at the reveal (#97)", () => {
  // c (Draxen) owns everything but tunis and ariana (a) and ben-arous (b); its capital and hero are at manouba.
  const s = () => warState({ tunis: ['a', u(2)], ariana: ['a'], 'ben-arous': ['b', u(3)], manouba: ['c', u(4)] });

  it('each valid move, and every other place it may go from the same start', () => {
    const state = s();
    const orders = ordersOf('c', [{ type: 'spell', hero: 'draxen' }, move(['manouba', 'tunis'], u(2)), move(['manouba', 'sfax'], u(1))]);
    const options = redirectOptions(state, map, orders);
    expect(options.map((o) => o.move)).toEqual([1]);         // the move to sfax is not a valid move
    const targets = options[0]!.targets;
    expect(targets.map((t) => t.at)).not.toContain('tunis');
    expect(targets.find((t) => t.at === 'ariana')).toEqual({ at: 'ariana', path: ['manouba', 'ariana'], attack: true, cavalryOnly: false, error: null });
    for (const t of targets) {
      expect(checkRedirect(state, map, orders, { playerId: 'c', round: 1, move: 1, path: t.path })).toBe(t.error);
    }
  });

  it('nothing without a valid Draxen spell', () => {
    expect(redirectOptions(s(), map, ordersOf('c', [move(['manouba', 'tunis'], u(2))]))).toEqual([]);
  });
});

describe('rules for the app (#97)', () => {
  it('the engine constants, as plain numbers', () => {
    const rules = rulesView();
    expect(rules.timing.planningMs).toBe(TIMING.planningMs);
    expect(rules.economy.unitCost).toEqual(ECONOMY.unitCost);
    expect(rules.economy.regionBonus).toEqual({ 3: 2, 4: 3, 5: 4 });
    expect(JSON.parse(JSON.stringify(rules))).toEqual(rules);
  });
});
