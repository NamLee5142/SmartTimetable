import { Component, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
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
    }
    @if (semester(); as current) {
      <p><a [routerLink]="['/school-years', current.schoolYearId]">← Quay lại năm học</a></p>
      <h1>{{ current.name }}</h1>
      <app-week-editor [semester]="current" (changed)="refresh()" />
      <app-semester-settings [semester]="current" (changed)="refresh()" />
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
    return this.loading.run(async () =>
      this.semester.set(await this.api.semester(Number(this.id()))),
    );
  }

  protected warnBeforeClosing(event: Event): void {
    if (this.hasChanges()) {
      event.preventDefault();
    }
  }
}
