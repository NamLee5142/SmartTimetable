import { Component, inject, input, OnInit, output, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Submission } from '../../core/submission';
import { TextField } from '../../shared/text-field';
import { SchoolCalendarApi, Semester, TimetableVisibility } from './school-calendar.api';

@Component({
  imports: [ReactiveFormsModule, TextField],
  selector: 'app-semester-settings',
  templateUrl: './semester-settings.html',
})
export class SemesterSettings implements OnInit {
  readonly semester = input.required<Semester>();
  readonly changed = output();

  private readonly api = inject(SchoolCalendarApi);
  protected readonly submission = new Submission();
  protected readonly saved = signal(false);
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: '',
    startDate: '',
    endDate: '',
    fixedRoom: '' as '' | 'yes' | 'no',
    timetableVisibility: 'SCHOOL' as TimetableVisibility,
  });

  ngOnInit(): void {
    const { classesHaveFixedRoom, ...semester } = this.semester();
    this.form.reset({
      ...semester,
      fixedRoom: classesHaveFixedRoom === null ? '' : classesHaveFixedRoom ? 'yes' : 'no',
    });
  }

  hasChanges(): boolean {
    return this.form.dirty;
  }

  protected async save(): Promise<void> {
    const { fixedRoom, ...values } = this.form.getRawValue();
    const { id, version } = this.semester();
    this.saved.set(false);
    await this.submission.run(async () => {
      await this.api.changeSemester(id, version, {
        ...values,
        startDate: values.startDate || null,
        endDate: values.endDate || null,
        classesHaveFixedRoom: fixedRoom === '' ? null : fixedRoom === 'yes',
      });
      this.form.markAsPristine();
      this.saved.set(true);
      this.changed.emit();
    });
  }
}
