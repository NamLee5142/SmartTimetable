import {
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { EditingPage } from '../../core/session.guard';
import { Submission } from '../../core/submission';
import { SchoolCalendarApi, Semester } from './school-calendar.api';
import { SemesterSettings } from './semester-settings';
import { WeekEditor } from './week-editor';

@Component({
  host: { '(window:beforeunload)': 'warnBeforeClosing($event)' },
  imports: [RouterLink, SemesterSettings, WeekEditor],
  selector: 'app-semester-page',
  template: `
    @if (loading.message()) {
      <p class="alert" role="alert">{{ loading.message() }}</p>
      @if (outdated()) {
        <p>
          <button type="button" class="secondary" (click)="refresh()">Tải lại dữ liệu</button>
        </p>
      }
    }
    @if (semester(); as current) {
      <p><a [routerLink]="['/school-years', current.schoolYearId]">← Quay lại năm học</a></p>
      <div class="page-head">
        <h1>{{ current.name }}</h1>
        <a [routerLink]="['/semesters', current.id, 'classes']">Cài đặt lớp</a>
      </div>
      <app-week-editor [semester]="current" [locked]="locked()" (changed)="refresh()" />
      <app-semester-settings [semester]="current" [locked]="locked()" (changed)="refresh()" />
    }
  `,
})
export class SemesterPage implements EditingPage {
  /** From the address. */
  readonly id = input.required<string>();

  private readonly api = inject(SchoolCalendarApi);
  private readonly week = viewChild(WeekEditor);
  private readonly settings = viewChild(SemesterSettings);
  protected readonly loading = new Submission();
  protected readonly semester = signal<Semester | null>(null);
  /** Something was saved, but the new version has not arrived yet. */
  protected readonly outdated = signal(false);
  /** Both forms send the version of the semester, so only one can be saved at a time. */
  protected readonly locked = computed(
    () =>
      this.outdated() || !!this.week()?.submission.busy() || !!this.settings()?.submission.busy(),
  );

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.semester.set(null);
        void this.refresh();
      });
    });
  }

  hasChanges(): boolean {
    return !!this.week()?.hasChanges() || !!this.settings()?.hasChanges();
  }

  /** Fetches the new version. What is being typed in the other form stays. */
  protected refresh(): Promise<unknown> {
    this.outdated.set(true);
    return this.loading.run(async () => {
      this.semester.set(await this.api.semester(Number(this.id())));
      this.outdated.set(false);
    });
  }

  protected warnBeforeClosing(event: Event): void {
    if (this.hasChanges()) {
      event.preventDefault();
    }
  }
}
