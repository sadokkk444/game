// Static data from data/: the governorates and the question bank.
import type { Governorate, Question, Rng } from '@game/engine';
import { buildMap } from '@game/engine';
import governorates from '../../../data/fantasy/governorates.json';   // the fantasy continent (#106)

const questionFiles = import.meta.glob<{ default: Question[] }>('../../../data/questions/*.json', { eager: true });

export const GOVERNORATE_LIST = governorates as Governorate[];
export const GOVERNORATES = buildMap(GOVERNORATE_LIST);
export const QUESTIONS: Question[] = Object.values(questionFiles).flatMap((m) => m.default);

/** Questions in a seeded random order; never the same question twice in a match. */
export class QuestionDeck {
  private readonly order: Question[];
  private next = 0;

  constructor(rng: Rng) {
    this.order = [...QUESTIONS];
    for (let i = this.order.length - 1; i > 0; i--) {
      const j = Math.floor(rng() * (i + 1));
      [this.order[i], this.order[j]] = [this.order[j]!, this.order[i]!];
    }
  }

  draw(): Question {
    const q = this.order[this.next % this.order.length]!;
    this.next += 1;
    return q;
  }
}
