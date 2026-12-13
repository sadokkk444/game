import type { UnitType, Units } from './types.ts';

/** Cheapest first: used whenever units are removed in order. */
export const UNIT_TYPES: readonly UnitType[] = ['infantry', 'archer', 'cavalry'];

export function emptyUnits(): Units {
  return { infantry: 0, archer: 0, cavalry: 0 };
}

export function totalUnits(units: Units): number {
  return units.infantry + units.archer + units.cavalry;
}

export function subtractUnits(a: Units, b: Units): Units {
  return {
    infantry: Math.max(0, a.infantry - b.infantry),
    archer: Math.max(0, a.archer - b.archer),
    cavalry: Math.max(0, a.cavalry - b.cavalry),
  };
}
