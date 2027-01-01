import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { SelectField } from '../../shared/select-field';
import { TextField } from '../../shared/text-field';
import { SchoolCalendarApi, SchoolYear } from '../school-calendar/school-calendar.api';
import { SchoolClass, SchoolDataApi } from './school-data.api';

/** The classes of one school year. */
@Component({
  imports: [EditDialog, ReactiveFormsModule, RouterLink, SelectField, TextField],
  selector: 'app-classes',
  templateUrl: './classes.html',
})
export class Classes {
  /** The chosen school year, from the address. */
  readonly year = input<string>();

  private readonly api = inject(SchoolDataApi);
  private readonly calendar = inject(SchoolCalendarApi);
  private readonly router = inject(Router);
  protected readonly loading = new Submission();
  protected readonly editor = new RecordEditor<SchoolClass>();
  protected readonly years = signal<SchoolYear[] | null>(null);
  protected readonly classes = signal<SchoolClass[] | null>(null);
  private loadedYear?: number;
  protected readonly current = computed(() => {
    const years = this.years() ?? [];
    return (
      years.find((item) => String(item.id) === this.year()) ??
      years.find((item) => item.isActive) ??
      years.at(0)
    );
  });

  protected readonly grades = Array.from({ length: 12 }, (_, index) => ({
    value: String(index + 1),
    label: `Khối ${index + 1}`,
  }));
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: '',
    grade: '10',
    isActive: true,
  });

  constructor() {
    effect(() => {
      this.year();
      untracked(() => void this.load());
    });
  }

  protected choose(yearId: string): void {
    this.editor.saved.set('');
    void this.router.navigate([], { queryParams: { year: yearId } });
  }

  protected edit(item: SchoolClass | null): void {
    // The next class is usually in the same grade as the one before
    this.form.reset({ ...item, grade: String(item?.grade ?? this.form.getRawValue().grade) });
    this.editor.open(item);
  }

  protected save(yearId: number): Promise<void> {
    const { grade, ...typed } = this.form.getRawValue();
    const values = { ...typed, grade: Number(grade) };
    const item = this.editor.record();
    return this.editor.save(
      `lớp ${values.name.trim()}`,
      () => (item ? this.api.changeClass(item.id, values) : this.api.createClass(yearId, values)),
      () => this.load(),
    );
  }

  private load(): Promise<unknown> {
    return this.loading.run(async () => {
      if (!this.years()) {
        this.years.set(await this.calendar.years());
      }

      // Another year may be chosen while the classes are on their way
      let year = this.current()?.id;
      while (year !== undefined) {
        if (year !== this.loadedYear) {
          this.classes.set(null);
        }
        this.classes.set(await this.api.classes(year));
        this.loadedYear = year;
        const chosen = this.current()?.id;
        year = chosen === year ? undefined : chosen;
      }
    });
  }
}
