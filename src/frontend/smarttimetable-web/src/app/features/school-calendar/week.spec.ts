import { locateError, nextPeriod, toRows, toSessions } from './week';

describe('week', () => {
  it('has a row for every morning and afternoon', () => {
    const rows = toRows([
      { dayOfWeek: 2, session: 'AFTERNOON', periods: [{ start: '13:00:00', end: '13:45:00' }] },
    ]);

    expect(rows.length).toBe(14);
    expect(rows.filter((row) => row.periods.length > 0)).toEqual([
      { dayOfWeek: 2, session: 'AFTERNOON', periods: [{ start: '13:00', end: '13:45' }] },
    ]);
  });

  it('sends missing times as empty values', () => {
    const row = {
      dayOfWeek: 1,
      session: 'MORNING',
      periods: [{ start: '07:00', end: '' }],
    } as const;

    expect(toSessions([{ ...row, periods: [...row.periods] }])[0].periods).toEqual([
      { start: '07:00:00', end: null },
    ]);
  });

  it('suggests the next period', () => {
    expect(nextPeriod([], 'MORNING')).toEqual({ start: '07:00', end: '07:45' });
    expect(nextPeriod([], 'AFTERNOON')).toEqual({ start: '13:00', end: '13:45' });
    expect(nextPeriod([{ start: '07:00', end: '07:40' }], 'MORNING')).toEqual({
      start: '07:45',
      end: '08:25',
    });
  });

  it('suggests nothing after missing or very late times', () => {
    const nothing = { start: '', end: '' };
    expect(nextPeriod([{ start: '07:00', end: '' }], 'MORNING')).toEqual(nothing);
    expect(nextPeriod([{ start: '23:00', end: '23:45' }], 'AFTERNOON')).toEqual(nothing);
  });

  it('finds the place of an error', () => {
    expect(locateError('sessions[2].periods[0]')).toEqual({ row: 2, period: 0 });
    expect(locateError('sessions[1]')).toEqual({ row: 1, period: undefined });
    expect(locateError('name')).toBeUndefined();
  });
});
