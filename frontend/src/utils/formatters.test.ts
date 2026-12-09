import { describe, expect, it } from 'vitest';
import { dhakaInputToIso, nowInDhakaInput, todayInDhaka, formatDhakaDateTime } from './formatters';
import { newIdempotencyKey } from './idempotency';

describe('Dhaka time', () => {
  it('converts Bangladesh input to UTC', () => {
    expect(dhakaInputToIso('2026-12-09T10:30')).toBe('2026-12-09T04:30:00.000Z');
    expect(dhakaInputToIso('2026-12-09T02:00')).toBe('2026-12-08T20:00:00.000Z');
    expect(dhakaInputToIso('garbage')).toBeNull();
  });
  it('rolls the Dhaka day at 18:00 UTC', () => {
    expect(todayInDhaka(new Date('2026-12-09T17:59:59Z'))).toBe('2026-12-09');
    expect(todayInDhaka(new Date('2026-12-09T18:00:00Z'))).toBe('2026-12-10');
    expect(nowInDhakaInput(new Date('2026-12-09T18:05:00Z'))).toBe('2026-12-10T00:05');
  });
  it('formats in Dhaka regardless of host zone', () => {
    expect(formatDhakaDateTime('2026-12-09T18:30:00Z', 'en')).toContain('10 Dec 2026');
    expect(formatDhakaDateTime('2026-12-09T18:30:00Z', 'en')).toMatch(/12:30/);
  });
});

describe('idempotency key', () => {
  it('is 8-100 chars without spaces and unique', () => {
    const a = newIdempotencyKey();
    expect(a).toMatch(/^\S{8,100}$/);
    expect(a).not.toBe(newIdempotencyKey());
  });
});
