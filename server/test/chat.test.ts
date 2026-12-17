// Quick chat (#106): docs/data-format.md, "Quick chat".
import { describe, expect, it } from 'vitest';
import { parseClientMessage } from '../src/protocol.ts';
import { ROOMS } from '../src/rooms.ts';
import { setup } from './helpers.ts';

/** A private room with two people in it, and a third phone in another room. */
function twoInARoom() {
  const s = setup();
  const [a, b, other] = [s.phone(), s.phone(), s.phone()];
  a.say({ type: 'create-room', name: 'A', mode: 'solo', seats: 3 });
  b.say({ type: 'join-room', code: a.last('joined')!.code, name: 'B' });
  other.say({ type: 'create-room', name: 'C', mode: 'solo', seats: 2 });
  const joinedA = a.last('joined')!;
  for (const p of [a, b, other]) p.clear();
  return { ...s, a, b, other, joinedA };
}

describe('quick chat', () => {
  it('goes to every person in the room, the sender too, with who sent it', () => {
    const { a, b, other } = twoInARoom();
    b.say({ type: 'quick-chat', phrase: 'good-luck' });
    for (const p of [a, b]) expect(p.all('quick-chat')).toMatchObject([{ type: 'quick-chat', from: 'p2', phrase: 'good-luck' }]);
    expect(other.inbox).toEqual([]);                          // another room hears nothing
    expect([...a.errors(), ...b.errors()]).toEqual([]);
  });

  it('works during the match too', () => {
    const { a, b } = twoInARoom();
    a.say({ type: 'pick-hero', hero: 'veyra' });
    b.say({ type: 'pick-hero', hero: 'korrik' });
    a.say({ type: 'start-match' });
    expect(a.last('match-started')).toBeDefined();
    a.say({ type: 'quick-chat', phrase: 'lets-go' });
    expect(b.last('quick-chat')).toMatchObject({ from: 'p1', phrase: 'lets-go' });
    expect(b.all('quick-chat').every((m) => m.from === 'p1')).toBe(true);   // bots don't chat
  });

  it('one every 2 seconds per person: a faster one is dropped without an error', () => {
    const { a, b, clock } = twoInARoom();
    a.say({ type: 'quick-chat', phrase: 'ready' });
    clock.advance(ROOMS.quickChatMs - 1);
    a.say({ type: 'quick-chat', phrase: 'lets-go' });         // too soon: dropped
    b.say({ type: 'quick-chat', phrase: 'ready' });           // the limit is per person
    clock.advance(1);
    a.say({ type: 'quick-chat', phrase: 'good-luck' });
    expect(b.all('quick-chat').map((m) => [m.from, m.phrase])).toEqual([['p1', 'ready'], ['p2', 'ready'], ['p1', 'good-luck']]);
    expect([...a.errors(), ...b.errors()]).toEqual([]);
  });

  it('the limit stays after coming back', () => {
    const { a, b, lobby, phone, clock, joinedA: { code, playerId, token } } = twoInARoom();
    a.say({ type: 'quick-chat', phrase: 'ready' });
    lobby.disconnect(a);
    const back = phone();
    back.say({ type: 'reconnect', code, playerId, token });
    back.say({ type: 'quick-chat', phrase: 'lets-go' });     // still within 2 s of the last one
    clock.advance(ROOMS.quickChatMs);
    back.say({ type: 'quick-chat', phrase: 'good-luck' });
    expect(b.all('quick-chat').map((m) => m.phrase)).toEqual(['ready', 'good-luck']);
  });

  it('from a phone in no room, it is dropped without an error', () => {
    const { phone } = setup();
    const p = phone();
    p.say({ type: 'quick-chat', phrase: 'good-luck' });
    expect(p.inbox).toEqual([]);
  });

  it('only the three phrases are read: no free text', () => {
    for (const phrase of ['good-luck', 'ready', 'lets-go']) {
      expect(parseClientMessage(JSON.stringify({ type: 'quick-chat', phrase }))).toEqual({ type: 'quick-chat', phrase });
    }
    expect(parseClientMessage(JSON.stringify({ type: 'quick-chat', phrase: 'hello there' }))).toBeNull();
    expect(parseClientMessage(JSON.stringify({ type: 'quick-chat', text: 'good-luck' }))).toBeNull();
    expect(parseClientMessage(JSON.stringify({ type: 'quick-chat' }))).toBeNull();
  });
});
