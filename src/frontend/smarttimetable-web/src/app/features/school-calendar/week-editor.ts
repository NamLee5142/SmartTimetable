import {
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { Submission } from '../../core/submission';
import { SchoolCalendarApi, Semester } from './school-calendar.api';
import {
  dayNames,
  locateError,
  maxPeriods,
  nextPeriod,
  Period,
  toRows,
  toSessions,
  WeekRow,
} from './week';

/** The days, sessions and times of all periods of a semester. */
@Component({
  selector: 'app-week-editor',
  styleUrl: './week-editor.scss',
  templateUrl: './week-editor.html',
})
export class WeekEditor {
  readonly semester = input.required<Semester>();
  /** Saving has to wait for the new version of the semester. */
  readonly locked = input(false);
  readonly changed = output();

  private readonly api = inject(SchoolCalendarApi);
  readonly submission = new Submission();
  protected readonly saved = signal(false);
  /** Somebody else changed the week while this person was changing it too. */
  protected readonly overtaken = signal(false);
  protected readonly dayNames = dayNames;
  protected readonly maxPeriods = maxPeriods;
  protected readonly periodNumbers = Array.from({ length: maxPeriods }, (_, index) => index + 1);

  private readonly rows = signal<WeekRow[]>([]);
  private readonly stored = signal<WeekRow[]>([]);
  private readonly sent = signal<WeekRow[]>([]);

  protected readonly tables = computed(() => [
    { title: 'Buổi sáng', rows: this.rows().filter((row) => row.session === 'MORNING') },
    { title: 'Buổi chiều', rows: this.rows().filter((row) => row.session === 'AFTERNOON') },
  ]);

  private readonly errors = computed(() =>
    Object.entries(this.submission.fields()).flatMap(([field, message]) => {
      const place = locateError(field);
      const row = place && this.sent()[place.row];
      return row
        ? [{ dayOfWeek: row.dayOfWeek, session: row.session, period: place.period, message }]
        : [];
    }),
  );

  constructor() {
    effect(() => {
      const { sessions } = this.semester();
      untracked(() => this.receive(toRows(sessions)));
    });
  }

  hasChanges(): boolean {
    return JSON.stringify(this.rows()) !== JSON.stringify(this.stored());
  }

  protected errorsOf(row: WeekRow) {
    return this.errors().filter(
      (error) => error.dayOfWeek === row.dayOfWeek && error.session === row.session,
    );
  }

  protected isWrong(row: WeekRow, period: number): boolean {
    return this.errorsOf(row).some((error) => error.period === period);
  }

  protected toggle(row: WeekRow, isTaught: boolean): void {
    // Most schools use the same times every day, so a new day starts with those of another
    const example = this.rows().find(
      (other) => other.session === row.session && other.periods.length > 0,
    );
    this.setPeriods(row, isTaught ? (example?.periods ?? [nextPeriod([], row.session)]) : []);
  }

  protected addPeriod(row: WeekRow): void {
    this.setPeriods(row, [...row.periods, nextPeriod(row.periods, row.session)]);
  }

  protected removePeriod(row: WeekRow): void {
    this.setPeriods(row, row.periods.slice(0, -1));
  }

  protected setTime(row: WeekRow, index: number, part: keyof Period, event: Event): void {
    const { value } = event.target as HTMLInputElement;
    this.setPeriods(
      row,
      row.periods.map((period, at) => (at === index ? { ...period, [part]: value } : period)),
    );
  }

  protected copyToOtherDays(source: WeekRow): void {
    this.update((row) =>
      row.session === source.session && row.periods.length > 0
        ? { ...row, periods: source.periods }
        : row,
    );
  }

  protected async save(): Promise<void> {
    if (this.locked()) {
      return;
    }
    const rows = this.rows();
    const taught = rows.filter((row) => row.periods.length > 0);
    const givenUp = this.stored().some(
      (old, index) => old.periods.length > 0 && rows[index].periods.length === 0,
    );
    if (
      givenUp &&
      !confirm('Buổi học bạn bỏ sẽ bị gỡ khỏi cài đặt của mọi lớp trong học kỳ này. Tiếp tục lưu?')
    ) {
      return;
    }

    this.saved.set(false);
    this.sent.set(taught);
    const { id, version } = this.semester();
    await this.submission.run(async () => {
      await this.api.changeWeek(id, version, toSessions(taught));
      this.stored.set(rows);
      this.overtaken.set(false);
      this.saved.set(true);
      this.changed.emit();
    });
  }

  /** Shows what the API has, unless that would lose what the person typed. */
  private receive(rows: WeekRow[]): void {
    if (JSON.stringify(rows) === JSON.stringify(this.stored())) {
      return;
    }
    if (this.hasChanges()) {
      this.overtaken.set(true);
    } else {
      this.rows.set(rows);
    }
    this.stored.set(rows);
  }

  private setPeriods(target: WeekRow, periods: Period[]): void {
    this.update((row) => (row === target ? { ...row, periods } : row));
  }

  private update(change: (row: WeekRow) => WeekRow): void {
    this.saved.set(false);
    this.rows.update((rows) => rows.map(change));
  }
}
