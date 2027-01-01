import { Component, effect, inject, input, output, signal, untracked } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Submission } from '../../core/submission';
import { TextField } from '../../shared/text-field';
import { SchoolCalendarApi, Semester, TimetableVisibility } from './school-calendar.api';

@Component({
  imports: [ReactiveFormsModule, TextField],
  selector: 'app-semester-settings',
  templateUrl: './semester-settings.html',
})
export class SemesterSettings {
  readonly semester = input.required<Semester>();
  /** Saving has to wait for the new version of the semester. */
  readonly locked = input(false);
  readonly changed = output();

  private readonly api = inject(SchoolCalendarApi);
  readonly submission = new Submission();
  protected readonly saved = signal(false);
  /** Somebody else changed the settings while this person was changing them too. */
  protected readonly overtaken = signal(false);
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: '',
    startDate: '',
    endDate: '',
    fixedRoom: '' as '' | 'yes' | 'no',
    timetableVisibility: 'SCHOOL' as TimetableVisibility,
  });

  /** What the API has, to notice changes of other people. */
  private stored = '';

  constructor() {
    effect(() => {
      const semester = this.semester();
      untracked(() => this.receive(semester));
    });
  }

  hasChanges(): boolean {
    return this.form.dirty;
  }

  protected async save(): Promise<void> {
    if (this.locked()) {
      return;
    }

    const typed = this.form.getRawValue();
    const { fixedRoom, ...values } = typed;
    const { id, version } = this.semester();
    this.saved.set(false);
    await this.submission.run(async () => {
      await this.api.changeSemester(id, version, {
        ...values,
        startDate: values.startDate || null,
        endDate: values.endDate || null,
        classesHaveFixedRoom: fixedRoom === '' ? null : fixedRoom === 'yes',
      });
      this.stored = JSON.stringify({ ...typed, name: typed.name.trim() });
      // What was typed while saving is not saved yet
      if (JSON.stringify(this.form.getRawValue()) === JSON.stringify(typed)) {
        this.form.markAsPristine();
      }
      this.overtaken.set(false);
      this.saved.set(true);
      this.changed.emit();
    });
  }

  /** Shows what the API has, unless that would lose what the person typed. */
  private receive(semester: Semester): void {
    const { name, startDate, endDate, classesHaveFixedRoom, timetableVisibility } = semester;
    const values: ReturnType<typeof this.form.getRawValue> = {
      name,
      startDate,
      endDate,
      fixedRoom: classesHaveFixedRoom === null ? '' : classesHaveFixedRoom ? 'yes' : 'no',
      timetableVisibility,
    };
    const stored = JSON.stringify(values);
    if (stored === this.stored) {
      return;
    }
    if (this.hasChanges()) {
      this.overtaken.set(true);
    } else {
      this.form.reset(values);
    }
    this.stored = stored;
  }
}
