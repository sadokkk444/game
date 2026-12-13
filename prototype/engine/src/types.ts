// Types shared with the UI and data, as in docs/data-format.md.
// Only the types the engine uses so far; more are added with each rule.

export type Terrain = 'mountains' | 'desert' | 'plains' | 'coast';
export type UnitType = 'infantry' | 'archer' | 'cavalry';
export type HeroId = 'veyra' | 'korrik' | 'draxen' | 'brakka' | 'tivor' | 'mirell';

export type Units = Record<UnitType, number>;

export interface BattleSide {
  player: string | null;      // null for a neutral garrison
  strength: number;
}

export interface Battle {
  kind: 'assault' | 'crossed' | 'attackers';
  at: string;                 // governorate id; for 'crossed', one end of the border
  from?: string;              // 'crossed' only: the other end of the border
  sides: BattleSide[];
  winner: string | null;
  losses: Record<string, Units>;  // player id -> units lost (a neutral garrison is not listed)
  captured: boolean;
}
