import { Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { contains } from '../../shared/search';
import { SelectField } from '../../shared/select-field';
import { TextField } from '../../shared/text-field';
import { SchoolDataApi, Subject, Teacher } from './school-data.api';

@Component({
  imports: [EditDialog, ReactiveFormsModule, SelectField, TextField],
  selector: 'app-teachers',
  templateUrl: './teachers.html',
})
export class Teachers {
  private readonly api = inject(SchoolDataApi);
  protected readonly loading = new Submission();
  protected readonly editor = new RecordEditor<Teacher>();
  protected readonly search = signal('');
  protected readonly teachers = signal<Teacher[] | null>(null);
  private readonly subjects = signal<Subject[]>([]);

  protected readonly found = computed(() =>
    (this.teachers() ?? []).filter((teacher) =>
      contains(`${teacher.code} ${teacher.fullName} ${this.subjectOf(teacher)}`, this.search()),
    ),
  );

  /** What a teacher can teach, and what this teacher teaches already. */
  protected readonly subjectOptions = computed(() =>
    this.subjects()
      .filter(
        (subject) =>
          (subject.kind === 'ACADEMIC' && subject.isActive) ||
          subject.id === this.editor.record()?.subjectId,
      )
      .map((subject) => ({ value: String(subject.id), label: subject.name })),
  );

  protected readonly form = inject(NonNullableFormBuilder).group({
    code: '',
    fullName: '',
    subjectId: '',
    username: '',
    isActive: true,
  });

  constructor() {
    void this.load();
  }

  protected subjectOf(teacher: Teacher): string {
    return this.subjects().find((subject) => subject.id === teacher.subjectId)?.name ?? '';
  }

  protected edit(teacher: Teacher | null): void {
    this.form.reset({
      ...teacher,
      subjectId: String(teacher?.subjectId ?? ''),
      username: teacher?.username ?? '',
    });
    this.editor.open(teacher);
  }

  protected save(): Promise<void> {
    const { subjectId, username, ...values } = this.form.getRawValue();
    const teacher = this.editor.record();
    return this.editor.save(
      `giáo viên ${values.fullName.trim()}`,
      () =>
        this.api.saveTeacher(teacher?.id, {
          ...values,
          subjectId: subjectId ? Number(subjectId) : null,
          username: username.trim() || null,
          version: teacher?.version ?? 0,
        }),
      () => this.load(),
    );
  }

  private load(): Promise<unknown> {
    return this.loading.run(async () => {
      const [teachers, subjects] = await Promise.all([this.api.teachers(), this.api.subjects()]);
      this.subjects.set(subjects);
      this.teachers.set(teachers);
    });
  }
}
