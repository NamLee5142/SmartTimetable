import { Component, computed, input, output } from '@angular/core';
import { TeachingSession } from '../school-calendar/school-calendar.api';
import { dayNames, Slot, slotKey, slotName } from '../school-calendar/week';

/** Chooses periods of the week. */
@Component({
  selector: 'app-slot-grid',
  styles: `
    div {
      overflow-x: auto;
    }

    table {
      border-collapse: collapse;
    }

    th,
    td {
      padding: 0.2rem 0.4rem;
      font-size: 0.875rem;
      text-align: center;
      border: 1px solid var(--border);
    }

    tbody th {
      font-weight: 400;
      text-align: left;
      white-space: nowrap;
    }

    label {
      display: block;
      margin: 0;
    }

    input {
      margin: 0;
    }
  `,
  template: `
    <div>
      <table>
        <thead>
          <tr>
            <td></td>
            @for (day of days(); track day) {
              <th scope="col">{{ day === 7 ? 'CN' : 'T' + (day + 1) }}</th>
            }
          </tr>
        </thead>
        <tbody>
          @for (row of rows(); track row.title) {
            <tr>
              <th scope="row">{{ row.title }}</th>
              @for (slot of row.slots; track $index) {
                <td>
                  @if (slot) {
                    <label>
                      <input
                        type="checkbox"
                        [attr.aria-label]="nameOf(slot)"
                        [checked]="selected().includes(keyOf(slot))"
                        (change)="toggle(slot, $any($event.target).checked)"
                      />
                    </label>
                  }
                </td>
              }
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class SlotGrid {
  readonly sessions = input.required<readonly TeachingSession[]>();
  /** Keys of the chosen periods. */
  readonly selected = input.required<readonly string[]>();
  readonly selectedChange = output<string[]>();

  protected readonly keyOf = slotKey;
  protected readonly nameOf = slotName;
  protected readonly days = computed(() =>
    dayNames
      .map((_, index) => index + 1)
      .filter((day) => this.sessions().some((session) => session.dayOfWeek === day)),
  );

  protected readonly rows = computed(() =>
    (
      [
        ['MORNING', 'Sáng'],
        ['AFTERNOON', 'Chiều'],
      ] as const
    ).flatMap(([session, title]) => {
      const sessions = this.sessions().filter((item) => item.session === session);
      const periods = Math.max(0, ...sessions.map((item) => item.periods.length));
      return Array.from({ length: periods }, (_, index) => ({
        title: `${title}, tiết ${index + 1}`,
        slots: this.days().map((dayOfWeek): Slot | null => {
          const count = sessions.find((item) => item.dayOfWeek === dayOfWeek)?.periods.length ?? 0;
          return index < count ? { dayOfWeek, session, period: index + 1 } : null;
        }),
      }));
    }),
  );

  protected toggle(slot: Slot, isChosen: boolean): void {
    const key = slotKey(slot);
    const others = this.selected().filter((item) => item !== key);
    this.selectedChange.emit(isChosen ? [...others, key] : others);
  }
}
