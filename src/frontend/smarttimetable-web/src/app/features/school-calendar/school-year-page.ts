import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Submission } from '../../core/submission';
import { TextField } from '../../shared/text-field';
import { formatDate, SchoolCalendarApi, SchoolYear } from './school-calendar.api';

/** Creates a school year, or changes one and adds its semesters. */
@Component({
  imports: [ReactiveFormsModule, RouterLink, TextField],
  selector: 'app-school-year-page',
  templateUrl: './school-year-page.html',
})
export class SchoolYearPage {
  /** From the address: a number, or "new". */
  readonly id = input.required<string>();

  private readonly api = inject(SchoolCalendarApi);
  private readonly router = inject(Router);
  protected readonly formatDate = formatDate;
  protected readonly loading = new Submission();
  protected readonly saving = new Submission();
  protected readonly adding = new Submission();
  protected readonly saved = signal(false);
  protected readonly year = signal<SchoolYear | null>(null);

  /** Semesters whose settings can be copied, the newest first. */
  protected readonly sources = signal<{ id: number; label: string }[]>([]);

  protected readonly yearForm = inject(NonNullableFormBuilder).group({
    name: '',
    startDate: '',
    endDate: '',
    isActive: true,
  });
  protected readonly semesterForm = inject(NonNullableFormBuilder).group({
    name: '',
    startDate: '',
    endDate: '',
    copyFrom: '',
  });

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
  }

  protected async saveYear(): Promise<void> {
    const { name, startDate, endDate, isActive } = this.yearForm.getRawValue();
    const values = { name, startDate: startDate || null, endDate: endDate || null, isActive };
    const year = this.year();
    this.saved.set(false);
    await this.saving.run(async () => {
      if (!year) {
        const created = await this.api.createYear(values);
        await this.router.navigate(['/school-years', created.id]);
        return;
      }
      await this.api.changeYear(year.id, values);
      this.year.set({ ...year, name });
      this.saved.set(true);
    });
  }

  protected async addSemester(yearId: number): Promise<void> {
    const { name, startDate, endDate, copyFrom } = this.semesterForm.getRawValue();
    await this.adding.run(async () => {
      const created = await this.api.createSemester(yearId, {
        name,
        startDate: startDate || null,
        endDate: endDate || null,
        copyFromSemesterId: copyFrom ? Number(copyFrom) : null,
      });
      await this.router.navigate(['/semesters', created.id]);
    });
  }

  private async load(id: string): Promise<void> {
    this.year.set(null);
    if (id === 'new') {
      return;
    }

    await this.loading.run(async () => {
      const years = await this.api.years();
      const year = years.find((item) => String(item.id) === id);
      if (!year) {
        this.loading.show('Không tìm thấy năm học này.');
        return;
      }

      this.yearForm.reset(year);
      this.sources.set(
        years.flatMap((item) =>
          [...item.semesters]
            .reverse()
            .map((semester) => ({ id: semester.id, label: `${semester.name}, ${item.name}` })),
        ),
      );
      this.semesterForm.reset({ copyFrom: String(this.sources()[0]?.id ?? '') });
      this.year.set(year);
    });
  }
}
