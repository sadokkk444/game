import { describe, expect, it } from 'vitest';
import { checkOrders, checkRedirect, resolveRound, resultViewFor, revealedFor } from '../src/index.ts';
import type { HeroId, MatchState, Order, PlayerOrders, Redirect } from '../src/index.ts';
import { map, move, noLuck, ordersOf, u, warState } from './helpers.ts';

/** Every governorate not listed goes to 'c' with no units, so it stays out of the way. */
function quiet(owners: Parameters<typeof warState>[0]): MatchState {
  const s = warState(owners);
  for (const [id, gov] of Object.entries(s.governorates)) if (!owners[id]) gov.units = u(0);
  return s;
}
const player = (s: MatchState, id: string) => s.players.find((p) => p.id === id)!;
const resolve = (s: MatchState, orders: PlayerOrders[], redirects: Redirect[] = []) => resolveRound(s, orders, redirects, noLuck, map);
const spell = (hero: HeroId, extra: Partial<Extract<Order, { type: 'spell' }>> = {}): Order => ({ type: 'spell', hero, ...extra });
const withHero = (s: MatchState, id: string, hero: HeroId) => { player(s, id).hero = hero; return s; };
/** The state of the next round's planning, after a resolution. */
function nextRound(s: MatchState): MatchState {
  return { ...s, round: s.round + 1, phase: 'planning', phaseEndsAt: s.phaseEndsAt + 80_000 };
}

describe('spells', () => {
  const base = () => withHero(quiet({ tunis: ['a', u(3)], ariana: ['b', u(3)] }), 'a', 'mirell');

  it('only with the player\'s own hero, once per round', () => {
    expect(checkOrders(base(), map, 'a', [spell('korrik', { target: 'tunis' }), spell('mirell'), spell('mirell')]))
      .toEqual(['wrong-hero', null, 'one-spell']);
  });

  it('twice per match, never two rounds in a row', () => {
    const s = base();
    player(s, 'a').lastSpellRound = 0;
    expect(checkOrders(s, map, 'a', [spell('mirell')])).toEqual(['spell-cooldown']);
    player(s, 'a').lastSpellRound = -1;
    player(s, 'a').spellsUsed = 2;
    expect(checkOrders(s, map, 'a', [spell('mirell')])).toEqual(['no-spells-left']);
  });

  it('not while the hero is wounded, nor as a rebel', () => {
    const s = base();
    player(s, 'a').heroWoundedUntilRound = 1;
    expect(checkOrders(s, map, 'a', [spell('mirell')])).toEqual(['hero-wounded']);
    player(s, 'a').rebel = true;
    expect(checkOrders(s, map, 'a', [spell('mirell')])).toEqual(['rebel']);
  });

  it('a spell is counted and announced when the round resolves', () => {
    const r = resolve(base(), [ordersOf('a', [spell('mirell')])]);
    expect([player(r.newState, 'a').spellsUsed, player(r.newState, 'a').lastSpellRound]).toEqual([1, 1]);
    expect(r.events).toContainEqual({ type: 'spell', player: 'a', hero: 'mirell' });
  });
});

describe('Veyra: reveals the orders of two enemy governorates', () => {
  const s = () => withHero(quiet({ tunis: ['a', u(3)], ariana: ['b', u(5)], manouba: ['b', u(4)], bizerte: ['b', u(2)] }), 'a', 'veyra');
  const veyra = spell('veyra', { targets: ['ariana', 'manouba'] });
  const bOrders = ordersOf('b', [
    move(['ariana', 'tunis'], u(5)),
    { type: 'phantom', from: 'manouba', to: 'tunis' },
    move(['bizerte', 'manouba'], u(2)),
  ]);

  it('two different enemy governorates', () => {
    expect(checkOrders(s(), map, 'a', [spell('veyra', { targets: ['ariana'] })])).toEqual(['bad-target']);
    expect(checkOrders(s(), map, 'a', [spell('veyra', { targets: ['ariana', 'ariana'] })])).toEqual(['bad-target']);
    expect(checkOrders(s(), map, 'a', [spell('veyra', { targets: ['ariana', 'tunis'] })])).toEqual(['bad-target']);
  });

  it('before resolution, with exact units and phantoms marked; nothing from elsewhere', () => {
    expect(revealedFor(s(), [ordersOf('a', [veyra]), bOrders], 'a', map)).toEqual([
      { at: 'ariana', orders: [{ type: 'move', path: ['ariana', 'tunis'], size: 'medium', units: u(5) }] },
      { at: 'manouba', orders: [{ type: 'move', path: ['manouba', 'tunis'], size: 'large', phantom: true }] },
    ]);
    expect(revealedFor(s(), [ordersOf('a', []), bOrders], 'a', map)).toEqual([]);
  });

  it('her targets count as visible at the reveal', () => {
    const before = s();
    const r = resolve(before, [ordersOf('a', [veyra]), bOrders]);
    const seen = resultViewFor(r, before, 'a', map).revealedOrders.find((o) => o.playerId === 'b')!.orders;
    expect(seen).toContainEqual({ type: 'move', path: ['manouba', 'tunis'], size: 'large', phantom: true });
    expect(seen).toContainEqual({ type: 'move', path: ['bizerte', 'manouba'], size: 'small' });   // bizerte stays hidden
  });
});

describe('Korrik: 3 free infantry', () => {
  it('in one of his governorates, ready next round, at no cost', () => {
    const s = withHero(quiet({ tunis: ['a', u(3)] }), 'a', 'korrik');
    const r = resolve(s, [ordersOf('a', [spell('korrik', { target: 'tunis' })])]);
    expect(r.newState.governorates['tunis']!.recruiting).toEqual(u(3));
    expect(player(r.newState, 'a').attack).toBe(10);
  });

  it('only where he owns and where they fit', () => {
    const s = withHero(quiet({ tunis: ['a', u(8)], ariana: ['b', u(1)] }), 'a', 'korrik');
    expect(checkOrders(s, map, 'a', [spell('korrik', { target: 'ariana' })])).toEqual(['not-owned']);
    expect(checkOrders(s, map, 'a', [spell('korrik', { target: 'tunis' })])).toEqual(['governorate-full']);
  });
});

describe('Draxen: changes one army\'s order after the reveal', () => {
  const s = () => withHero(quiet({ tunis: ['a', u(6)], ariana: ['b', u(3)], manouba: ['b', u(1)] }), 'a', 'draxen');
  const orders = ordersOf('a', [spell('draxen'), move(['tunis', 'ariana'], u(6))]);
  const redirect: Redirect = { playerId: 'a', round: 1, move: 1, path: ['tunis', 'manouba'] };

  it('the army goes to the new target', () => {
    const r = resolve(s(), [orders], [redirect]);
    expect(r.newState.governorates['manouba']!.owner).toBe('a');
    expect(r.newState.governorates['ariana']!.owner).toBe('b');
    expect(r.redirects).toEqual([redirect]);
  });

  it('only with a Draxen spell this round, from the same start', () => {
    expect(checkRedirect(s(), map, orders, redirect)).toBeNull();
    expect(checkRedirect(s(), map, ordersOf('a', [move(['tunis', 'ariana'], u(6))]), { ...redirect, move: 0 })).toBe('no-spell');
    expect(checkRedirect(s(), map, orders, { ...redirect, path: ['ariana', 'manouba'] })).toBe('bad-target');
    expect(checkRedirect(s(), map, orders, { ...redirect, path: ['tunis', 'sfax'] })).toBe('not-neighbour');
    const r = resolve(s(), [orders], [{ ...redirect, path: ['tunis', 'sfax'] }]);
    expect(r.redirects).toEqual([]);
    expect(r.newState.governorates['ariana']!.owner).toBe('a');
  });
});

describe('Brakka: shield', () => {
  const s = () => withHero(quiet({ tunis: ['a', u(8)], ariana: ['b', u(1)] }), 'b', 'brakka');

  it('the governorate where she stands cannot be captured this round: attacks on it stay home', () => {
    const r = resolve(s(), [
      ordersOf('a', [move(['tunis', 'ariana'], u(8))]),
      ordersOf('b', [spell('brakka', { target: 'ariana' })]),
    ]);
    expect(r.newState.governorates['ariana']!.owner).toBe('b');
    expect(r.newState.governorates['ariana']!.shieldedRound).toBe(1);
    expect(r.newState.governorates['tunis']!.units).toEqual(u(8));
    expect(r.battles).toEqual([]);
  });

  it('only where she stands', () => {
    const t = s();
    t.governorates['bizerte']!.owner = 'b';
    expect(checkOrders(t, map, 'b', [spell('brakka', { target: 'bizerte' })])).toEqual(['bad-target']);
  });
});

describe('Tivor: destroys one fort level before his attack', () => {
  const s = () => {
    const t = withHero(quiet({ tunis: ['a', u(1)], ariana: ['b', u(5)] }), 'a', 'tivor');
    t.governorates['ariana']!.fort = 2;
    return t;
  };

  it('even when the attack fails', () => {
    const r = resolve(s(), [ordersOf('a', [move(['tunis', 'ariana'], u(1)), spell('tivor', { move: 0 })])]);
    expect(r.newState.governorates['ariana']!.owner).toBe('b');
    expect(r.newState.governorates['ariana']!.fort).toBe(1);
  });

  it('names one of the player\'s own attacks', () => {
    expect(checkOrders(s(), map, 'a', [spell('tivor', { move: 1 }), { type: 'bonus', to: 'attack' }]))
      .toEqual(['bad-target', null]);
    expect(checkOrders(s(), map, 'a', [spell('tivor', { move: 1 }), move(['tunis', 'ariana'], u(1))]))
      .toEqual([null, null]);
  });
});

describe('Mirell: half of her fallen units come back', () => {
  it('at her capital, after the battles', () => {
    const s = withHero(quiet({ tunis: ['a', u(2)], manouba: ['a', u(4)], ariana: ['b', u(10)] }), 'a', 'mirell');
    const r = resolve(s, [ordersOf('a', [move(['manouba', 'ariana'], u(4)), spell('mirell')])]);
    expect(r.battles[0]!.losses['a']).toEqual(u(4));
    expect(r.newState.governorates['tunis']!.units).toEqual(u(4));
  });
});

describe('pacts', () => {
  const s = () => quiet({ tunis: ['a', u(3)], ariana: ['b', u(3)] });

  it('an offer accepted the next round starts a 3-round pact, with its payment', () => {
    const r1 = resolve(s(), [ordersOf('a', [{ type: 'pact-offer', to: 'b', payment: { attack: 2 } }])]);
    expect(r1.newState.pactOffers).toEqual([{ from: 'a', to: 'b', round: 1, payment: { attack: 2 } }]);
    expect(r1.newState.pacts).toEqual([]);
    const r2 = resolve(nextRound(r1.newState), [ordersOf('b', [{ type: 'pact-accept', from: 'a' }], 2)]);
    expect(r2.newState.pacts).toEqual([{ a: 'a', b: 'b', untilRound: 5 }]);
    expect(r2.events).toContainEqual({ type: 'pact-signed', a: 'a', b: 'b', untilRound: 5 });
    expect([player(r2.newState, 'a').attack, player(r2.newState, 'b').attack]).toEqual([8, 12]);
    expect(r2.newState.pactOffers).toEqual([]);
  });

  it('two players offering each other a pact in the same round sign at once', () => {
    const r = resolve(s(), [
      ordersOf('a', [{ type: 'pact-offer', to: 'b' }]),
      ordersOf('b', [{ type: 'pact-offer', to: 'a' }]),
    ]);
    expect(r.newState.pacts).toEqual([{ a: 'a', b: 'b', untilRound: 4 }]);
  });

  it('accepting needs an offer from last round', () => {
    expect(checkOrders(s(), map, 'b', [{ type: 'pact-accept', from: 'a' }])).toEqual(['no-offer']);
  });

  it('no new pacts in the Great War', () => {
    const t = s();
    t.phaseEndsAt = t.warEndsAt! - 60_000;
    expect(checkOrders(t, map, 'a', [{ type: 'pact-offer', to: 'b' }])).toEqual(['great-war']);
  });

  it('a payment must be affordable', () => {
    expect(checkOrders(s(), map, 'a', [{ type: 'pact-offer', to: 'b', payment: { defence: 11 } }])).toEqual(['not-enough-defence']);
  });

  it('a pact ends after its last round', () => {
    const t = s();
    t.pacts = [{ a: 'a', b: 'b', untilRound: 1 }];
    expect(resolve(t, []).newState.pacts).toEqual([]);
  });

  it('attacking a pact partner: Traitor for 3 rounds, -10% for 2, the pact ends, no new pacts', () => {
    const t = s();
    t.pacts = [{ a: 'a', b: 'b', untilRound: 3 }];
    const r = resolve(t, [ordersOf('a', [move(['tunis', 'ariana'], u(1))])]);
    const a = player(r.newState, 'a');
    expect([a.traitorUntilRound, a.weakenedUntilRound]).toEqual([4, 3]);
    expect(r.events).toContainEqual({ type: 'traitor', player: 'a', untilRound: 4 });
    expect(r.newState.pacts).toEqual([]);
    expect(checkOrders(nextRound(r.newState), map, 'a', [{ type: 'pact-offer', to: 'c' }])).toEqual(['traitor']);
  });

  it('the -10% does not apply to the betraying attack itself', () => {
    const t = s();
    const plain = resolve(t, [ordersOf('a', [move(['tunis', 'ariana'], u(3))])]).battles[0]!.sides[0]!.strength;
    t.pacts = [{ a: 'a', b: 'b', untilRound: 3 }];
    expect(resolve(t, [ordersOf('a', [move(['tunis', 'ariana'], u(3))])]).battles[0]!.sides[0]!.strength).toBe(plain);
  });
});

describe('rebels', () => {
  /** 'a' has lost everything; tunis was theirs. */
  function rebelState(): MatchState {
    const s = quiet({ ariana: ['b', u(2)], tunis: ['b', u(0)] });   // b's capital is ariana
    const a = player(s, 'a');
    a.rebel = true;
    a.formerGovernorates = ['tunis'];
    delete a.capital;
    delete a.heroAt;
    return s;
  }

  it('can give resources to any player', () => {
    const r = resolve(rebelState(), [ordersOf('a', [{ type: 'gift', to: 'b', attack: 3, defence: 1 }])]);
    expect([player(r.newState, 'a').attack, player(r.newState, 'b').attack, player(r.newState, 'b').defence]).toEqual([7, 13, 11]);
    expect(checkOrders(rebelState(), map, 'b', [{ type: 'gift', to: 'a', attack: 1 }])).toEqual(['not-rebel']);
  });

  it('a rebel army of up to 5 units appears in a former governorate and attacks it', () => {
    const s = rebelState();
    expect(checkOrders(s, map, 'a', [{ type: 'rebel-recruit', at: 'tunis', units: u(6) }])).toEqual(['rebel-army-max']);
    expect(checkOrders(s, map, 'a', [{ type: 'rebel-recruit', at: 'ariana', units: u(2) }])).toEqual(['not-former']);
    expect(checkOrders(s, map, 'a', [{ type: 'rebel-recruit', at: 'tunis', units: u(2) }, { type: 'rebel-recruit', at: 'tunis', units: u(1) }]))
      .toEqual([null, 'rebel-army-max']);
  });

  it('retaking a governorate makes the rebel a normal player, with it as capital', () => {
    const r = resolve(rebelState(), [ordersOf('a', [{ type: 'rebel-recruit', at: 'tunis', units: u(2) }])]);
    const a = player(r.newState, 'a');
    expect(r.newState.governorates['tunis']!.owner).toBe('a');
    expect([a.rebel, a.capital, a.attack]).toEqual([false, 'tunis', 8]);
    expect(r.events).toContainEqual({ type: 'rebel-returned', player: 'a', at: 'tunis' });
  });

  it('a player who becomes a rebel loses their pacts', () => {
    const s = quiet({ tunis: ['b', u(6)], ariana: ['a', u(0)] });
    s.pacts = [{ a: 'a', b: 'c', untilRound: 3 }];
    const r = resolve(s, [ordersOf('b', [move(['tunis', 'ariana'], u(6))])]);
    expect(player(r.newState, 'a').rebel).toBe(true);
    expect(r.newState.pacts).toEqual([]);
  });

});
