import { describe, expect, it } from 'vitest';
import { TIMING, armySize, pickableGovernorates, resolveRound, resultViewFor, standings, viewFor } from '../src/index.ts';
import type { MatchState } from '../src/index.ts';
import { map, move, newMatch, noLuck, ordersOf, u, warState } from './helpers.ts';

function scene(): MatchState {
  const s = warState({ tunis: ['a', u(3)], sfax: ['b', u(2)], ariana: ['b', u(5, 1)], gabes: ['b', u(8)] });
  s.governorates['ariana']!.fort = 1;
  s.governorates['ariana']!.depot = true;
  s.governorates['gabes']!.recruiting = u(2);
  s.governorates['tunis']!.recruiting = u(1);
  return s;
}

describe('army size estimates', () => {
  it('small 1-3, medium 4-6, large 7-10', () => {
    expect([1, 3, 4, 6, 7, 10].map(armySize)).toEqual(['small', 'small', 'medium', 'medium', 'large', 'large']);
  });
});

describe('what a phone receives', () => {
  it('own governorates exactly, with recruits', () => {
    const g = viewFor(scene(), 'a', map).state.governorates['tunis']!;
    expect(g.units).toEqual(u(3));
    expect(g.recruiting).toEqual(u(1));
    expect(g.size).toBeUndefined();
  });

  it('enemy armies only as a size, with buildings and recruits hidden', () => {
    const v = viewFor(scene(), 'a', map).state.governorates;
    expect(v['ariana']).toEqual({ owner: 'b', size: 'medium' });
    expect(v['gabes']).toEqual({ owner: 'b', size: 'large' });
  });

  it('a watchtower reveals the neighbouring governorates exactly, buildings included', () => {
    const s = scene();
    s.governorates['tunis']!.watchtower = true;
    const g = viewFor(s, 'a', map).state.governorates['ariana']!;
    expect(g.units).toEqual(u(5, 1));
    expect([g.fort, g.depot]).toEqual([1, true]);
    expect(g.recruiting).toBeUndefined();          // recruits stay secret
    expect(viewFor(s, 'a', map).state.governorates['gabes']!.units).toBeUndefined();   // not a neighbour
  });

  it('never contains the seed secret', () => {
    expect(JSON.stringify(viewFor(scene(), 'a', map))).not.toContain('secret');
  });

  it('hides enemy resources and choices, but shows the player\'s own', () => {
    const players = viewFor(scene(), 'a', map).state.players;
    const a = players.find((p) => p.id === 'a')!;
    const b = players.find((p) => p.id === 'b')!;
    expect([a.attack, a.defence, a.bonusTo]).toEqual([10, 10, 'attack']);
    expect([b.attack, b.defence, b.bonusTo]).toEqual([undefined, undefined, undefined]);
  });

  it('shows an enemy hero only where its governorate is visible', () => {
    const s = scene();
    s.players.find((p) => p.id === 'b')!.heroAt = 'ariana';
    expect(viewFor(s, 'a', map).state.players.find((p) => p.id === 'b')!.heroAt).toBeUndefined();
    s.governorates['tunis']!.watchtower = true;
    expect(viewFor(s, 'a', map).state.players.find((p) => p.id === 'b')!.heroAt).toBe('ariana');
  });
});

describe('the reveal as each phone sees it', () => {
  function round(s: MatchState) {
    const orders = [
      ordersOf('a', [move(['tunis', 'ariana'], u(2)), { type: 'bonus', to: 'defence' }]),
      ordersOf('b', [
        { type: 'phantom', from: 'ariana', to: 'tunis' },
        move(['ariana', 'manouba'], u(1)),
        { type: 'recruit', at: 'gabes', unit: 'infantry', count: 1 },
        { type: 'bonus', to: 'defence' },
      ]),
    ];
    return resolveRound(s, orders, [], noLuck, map);
  }

  it('enemy moves and phantoms look the same: a path and a size', () => {
    const s = scene();
    const seen = resultViewFor(round(s), s, 'a', map).revealedOrders.find((o) => o.playerId === 'b')!.orders;
    expect(seen).toEqual([
      { type: 'move', path: ['ariana', 'tunis'], size: 'large' },
      { type: 'move', path: ['ariana', 'manouba'], size: 'small' },
    ]);
  });

  it('a watchtower shows exact units and marks phantoms', () => {
    const s = scene();
    s.governorates['tunis']!.watchtower = true;
    const seen = resultViewFor(round(s), s, 'a', map).revealedOrders.find((o) => o.playerId === 'b')!.orders;
    expect(seen).toEqual([
      { type: 'move', path: ['ariana', 'tunis'], size: 'large', phantom: true },
      { type: 'move', path: ['ariana', 'manouba'], size: 'small', units: u(1) },
    ]);
  });

  it('never shows other players\' bonus orders, and recruits only where visible', () => {
    const s = scene();
    const seen = resultViewFor(round(s), s, 'a', map).revealedOrders.find((o) => o.playerId === 'b')!.orders;
    expect(JSON.stringify(seen)).not.toMatch(/bonus|recruit/);
  });

  it('battles and events are shown to everyone', () => {
    const s = scene();
    const r = round(s);
    const v = resultViewFor(r, s, 'b', map);
    expect(v.battles).toEqual(r.battles);
    expect(v.events).toEqual(r.events);
    expect(v.view.playerId).toBe('b');
  });
});

describe('ranking, picks and the Great War in the view (#97)', () => {
  it('every view has the current ranking, first place first', () => {
    const s = scene();
    const v = viewFor(s, 'a', map);
    expect(v.ranking).toEqual(standings(s).ranking);
    expect(v.ranking[0]!.player).toBe('c');
  });

  it('greatWarAt is 3 minutes before the end of the war, and absent before the war', () => {
    const s = scene();
    expect(viewFor(s, 'a', map).state.greatWarAt).toBe(s.warEndsAt! - TIMING.greatWarMs);
    delete s.warEndsAt;
    expect(viewFor(s, 'a', map).state.greatWarAt).toBeUndefined();
  });

  it('in the split, only the player whose turn it is gets the governorates they may pick', () => {
    const s = newMatch();
    s.phase = 'split';
    s.governorates['tunis']!.owner = 'a';
    s.split = { questionIndex: 1, pickOrder: ['a', 'b'] };
    expect(viewFor(s, 'a', map).pickable).toEqual(pickableGovernorates(s, 'a', map));
    expect(viewFor(s, 'a', map).pickable).toEqual(['ariana', 'ben-arous', 'manouba']);
    expect(viewFor(s, 'b', map).pickable).toBeUndefined();
  });

  it('during the capital choice, a player may pick any of their governorates', () => {
    const s = scene();
    s.phase = 'capital';
    expect(viewFor(s, 'b', map).pickable).toEqual(['ariana', 'sfax', 'gabes']);
    s.phase = 'planning';
    expect(viewFor(s, 'b', map).pickable).toBeUndefined();
  });
});
