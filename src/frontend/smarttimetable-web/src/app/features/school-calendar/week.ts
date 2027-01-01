import { SessionCode, TeachingSession } from './school-calendar.api';

export const maxPeriods = 6;

export const dayNames = [
  'Thứ Hai',
  'Thứ Ba',
  'Thứ Tư',
  'Thứ Năm',
  'Thứ Sáu',
  'Thứ Bảy',
  'Chủ nhật',
];

/** A period by its place in the week. */
export interface Slot {
  dayOfWeek: number;
  session: SessionCode;
  /** Counted from 1 in its session. */
  period: number;
}

const sessionNames: Record<SessionCode, string> = { MORNING: 'sáng', AFTERNOON: 'chiều' };

/** For example "Thứ Hai sáng, tiết 1". */
export function slotName({ dayOfWeek, session, period }: Slot): string {
  return `${dayNames[dayOfWeek - 1]} ${sessionNames[session]}, tiết ${period}`;
}

/** For example "Thứ Hai sáng, tiết 1, 2; Thứ Ba chiều, tiết 3". */
export function describeSlots(slots: readonly Slot[]): string {
  const texts = new Map<string, string>();
  for (const slot of slots) {
    const key = `${slot.dayOfWeek} ${slot.session}`;
    const text = texts.get(key);
    texts.set(key, text ? `${text}, ${slot.period}` : slotName(slot));
  }
  return [...texts.values()].join('; ');
}

export function slotKey({ dayOfWeek, session, period }: Slot): string {
  return `${dayOfWeek} ${session} ${period}`;
}

export function parseSlot(key: string): Slot {
  const [dayOfWeek, session, period] = key.split(' ');
  return { dayOfWeek: Number(dayOfWeek), session: session as SessionCode, period: Number(period) };
}

export interface Period {
  /** HH:MM, or empty while the person has not typed it. */
  start: string;
  end: string;
}

/** One morning or afternoon. Without periods the school does not teach then. */
export interface WeekRow {
  dayOfWeek: number;
  session: SessionCode;
  periods: Period[];
}

/** All mornings from Monday to Sunday, then all afternoons. */
export function toRows(sessions: TeachingSession[]): WeekRow[] {
  return (['MORNING', 'AFTERNOON'] as const).flatMap((session) =>
    dayNames.map((_, index) => ({
      dayOfWeek: index + 1,
      session,
      periods: (
        sessions.find((item) => item.dayOfWeek === index + 1 && item.session === session)
          ?.periods ?? []
      ).map(({ start, end }) => ({ start: shorten(start), end: shorten(end) })),
    })),
  );
}

export function toSessions(rows: WeekRow[]): TeachingSession[] {
  return rows.map(({ dayOfWeek, session, periods }) => ({
    dayOfWeek,
    session,
    periods: periods.map(({ start, end }) => ({ start: lengthen(start), end: lengthen(end) })),
  }));
}

/** Suggests a period of the same length, five minutes after the previous one. */
export function nextPeriod(periods: Period[], session: SessionCode): Period {
  const last = periods.at(-1);
  const start = last ? minutesOf(last.end) + 5 : session === 'MORNING' ? 7 * 60 : 13 * 60;
  const length = last ? minutesOf(last.end) - minutesOf(last.start) : 45;
  // Also covers times that are missing or run past midnight
  return length > 0 && start + length < 24 * 60
    ? { start: toTime(start), end: toTime(start + length) }
    : { start: '', end: '' };
}

/** Finds the row and the period an error such as "sessions[2].periods[0]" belongs to. */
export function locateError(field: string): { row: number; period?: number } | undefined {
  const match = /^sessions\[(\d+)\](?:\.periods\[(\d+)\])?/.exec(field);
  return match
    ? { row: Number(match[1]), period: match[2] ? Number(match[2]) : undefined }
    : undefined;
}

function minutesOf(time: string): number {
  const [hours, minutes] = time.split(':').map(Number);
  return hours * 60 + minutes;
}

function toTime(minutes: number): string {
  const pad = (value: number) => String(value).padStart(2, '0');
  return `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`;
}

const shorten = (time: string | null) => time?.slice(0, 5) ?? '';
const lengthen = (time: string) => (time ? `${time}:00` : null);
