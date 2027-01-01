import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { contains } from '../../shared/search';
import { SelectField } from '../../shared/select-field';
import { TextField, toNumber } from '../../shared/text-field';
import { SchoolCalendarApi, Semester } from '../school-calendar/school-calendar.api';
import { SemesterHeader } from '../school-calendar/semester-header';
import { ClassSettings, SchoolDataApi, Subject, Teacher } from '../school-data/school-data.api';
import { Assignment, TeachingPlanApi } from './teaching-plan.api';

type Shown = 'active' | 'differs' | 'all';

/** Who teaches what to which class in one semester. */
@Component({
  imports: [EditDialog, ReactiveFormsModule, RouterLink, SelectField, SemesterHeader, TextField],
  selector: 'app-assignments',
  templateUrl: './assignments.html',
})
export class Assignments {
  /** The semester, from the address. */
  readonly id = input.required<string>();

  private readonly api = inject(TeachingPlanApi);
  private readonly calendar = inject(SchoolCalendarApi);
  private readonly data = inject(SchoolDataApi);
  protected readonly loading = new Submission();
  protected readonly editor = new RecordEditor<Assignment>();
  protected readonly semester = signal<Semester | null>(null);
  protected readonly classes = signal<ClassSettings[]>([]);
  private readonly assignments = signal<Assignment[]>([]);
  private readonly subjects = signal<Subject[]>([]);
  private readonly teachers = signal<Teacher[]>([]);

  /** The chosen class, or nothing for all of them. */
  protected readonly classId = signal('');
  protected readonly search = signal('');
  protected readonly shown = signal<Shown>('active');

  private readonly active = computed(() => this.assignments().filter((item) => item.isActive));
  protected readonly differing = computed(
    () => this.assignments().filter((item) => item.differsFromHomeroomTeacher).length,
  );
  protected readonly found = computed(() => {
    const order = new Map(this.classes().map((item, index) => [item.classId, index]));
    return this.assignments()
      .filter(
        (item) =>
          (!this.classId() || String(item.classId) === this.classId()) &&
          (this.shown() === 'all' ||
            (this.shown() === 'active' ? item.isActive : item.differsFromHomeroomTeacher)) &&
          contains(
            `${this.subjectOf(item.subjectId)?.name} ${this.teacherName(item.teacherId)}`,
            this.search(),
          ),
      )
      .sort((one, other) => order.get(one.classId)! - order.get(other.classId)!);
  });

  /** How much of its week the chosen class uses. */
  protected readonly load = computed(() => {
    const chosen = this.classes().find((item) => String(item.classId) === this.classId());
    if (!chosen) {
      return null;
    }
    const lessons = this.active()
      .filter((item) => item.classId === chosen.classId)
      .reduce((sum, item) => sum + item.lessonsPerWeek, 0);
    const periods = (this.semester()?.sessions ?? [])
      .filter((session) => chosen.allowedSessionIds.includes(session.id))
      .reduce((sum, session) => sum + session.periods.length, 0);
    return { name: chosen.name, lessons, periods };
  });

  protected readonly form = inject(NonNullableFormBuilder).group({
    classId: '',
    subjectId: '',
    teacherId: '',
    lessonsPerWeek: '',
    doublePeriodCount: '',
    maxLessonsPerDay: '',
    isActive: true,
  });
  private readonly typedClass = toSignal(this.form.controls.classId.valueChanges);
  private readonly typedSubject = toSignal(this.form.controls.subjectId.valueChanges);
  protected readonly stays = toSignal(this.form.controls.isActive.valueChanges);

  protected readonly classOptions = computed(() =>
    this.classes()
      .filter((item) => (item.isActive && item.version > 0) || this.editor.record())
      .map((item) => ({ value: String(item.classId), label: item.name })),
  );

  /** Every subject once per class. */
  protected readonly subjectOptions = computed(() => {
    const record = this.editor.record();
    const taken = new Set(
      this.active()
        .filter((item) => String(item.classId) === this.typedClass())
        .map((item) => item.subjectId),
    );
    return this.subjects()
      .filter((item) =>
        record ? item.id === record.subjectId : item.isActive && !taken.has(item.id),
      )
      .map((item) => ({ value: String(item.id), label: item.name }));
  });

  /** Anybody may lead an activity. An academic subject needs a teacher of that subject. */
  protected readonly teacherOptions = computed(() => {
    const subject = this.subjectOf(Number(this.typedSubject()));
    const lessons = new Map<number, number>();
    for (const item of this.active()) {
      lessons.set(item.teacherId, (lessons.get(item.teacherId) ?? 0) + item.lessonsPerWeek);
    }
    return this.teachers()
      .filter(
        (teacher) =>
          teacher.id === this.editor.record()?.teacherId ||
          (teacher.isActive &&
            !!subject &&
            (subject.kind === 'ACTIVITY' || teacher.subjectId === subject.id)),
      )
      .map((teacher) => ({
        value: String(teacher.id),
        label: `${teacher.fullName} (${teacher.code}), đang có ${lessons.get(teacher.id) ?? 0} tiết`,
      }));
  });

  /** The text for "nobody chosen". A new activity then goes to the homeroom teacher. */
  protected readonly noTeacher = computed(() => {
    const isNewActivity =
      !this.editor.record() && this.subjectOf(Number(this.typedSubject()))?.kind === 'ACTIVITY';
    const homeroomTeacher = this.classes().find(
      (item) => String(item.classId) === this.typedClass(),
    )?.homeroomTeacherId;
    return isNewActivity && homeroomTeacher
      ? `Giáo viên chủ nhiệm: ${this.teacherName(homeroomTeacher)}`
      : 'Chọn giáo viên';
  });

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.semester.set(null);
        this.classId.set('');
        void this.fetch();
      });
    });

    // A choice that is no longer offered must not be sent
    const { classId, subjectId, teacherId } = this.form.controls;
    classId.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      if (!this.subjectOptions().some((option) => option.value === subjectId.value)) {
        subjectId.setValue('');
      }
    });
    subjectId.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      if (!this.teacherOptions().some((option) => option.value === teacherId.value)) {
        teacherId.setValue('');
      }
    });
  }

  protected subjectOf(id: number): Subject | undefined {
    return this.subjects().find((subject) => subject.id === id);
  }

  protected teacherName(id: number): string {
    return this.teachers().find((teacher) => teacher.id === id)?.fullName ?? '';
  }

  protected className(id: number): string {
    return this.classes().find((item) => item.classId === id)?.name ?? '';
  }

  protected showDiffering(): void {
    this.classId.set('');
    this.search.set('');
    this.shown.set('differs');
  }

  protected edit(item: Assignment | null): void {
    this.editor.open(item);
    const text = (value: number | null | undefined) => String(value ?? '');
    this.form.reset({
      classId: text(item?.classId) || this.classId(),
      subjectId: text(item?.subjectId),
      teacherId: text(item?.teacherId),
      lessonsPerWeek: text(item?.lessonsPerWeek),
      doublePeriodCount: text(item?.doublePeriodCount),
      maxLessonsPerDay: text(item?.maxLessonsPerDay),
      isActive: item?.isActive ?? true,
    });
    for (const control of [this.form.controls.classId, this.form.controls.subjectId]) {
      if (item) {
        control.disable({ emitEvent: false });
      } else {
        control.enable({ emitEvent: false });
      }
    }
  }

  protected save(): Promise<void> {
    const typed = this.form.getRawValue();
    const item = this.editor.record();
    const values = {
      teacherId: toNumber(typed.teacherId),
      lessonsPerWeek: toNumber(typed.lessonsPerWeek),
      doublePeriodCount: toNumber(typed.doublePeriodCount),
      maxLessonsPerDay: toNumber(typed.maxLessonsPerDay),
    };
    const subjectId = toNumber(typed.subjectId);
    const classId = toNumber(typed.classId);
    return this.editor.save(
      `phân công ${this.subjectOf(subjectId ?? 0)?.name} cho ${this.className(classId ?? 0)}`,
      () =>
        item
          ? this.api.changeAssignment(item.id, {
              ...values,
              isActive: typed.isActive,
              version: item.version,
            })
          : this.api.createAssignment(Number(this.id()), { ...values, classId, subjectId }),
      () => this.fetch(),
    );
  }

  private fetch(): Promise<unknown> {
    return this.loading.run(async () => {
      const id = Number(this.id());
      const [semester, classes, subjects, teachers, assignments] = await Promise.all([
        this.calendar.semester(id),
        this.data.classSettings(id),
        this.data.subjects(),
        this.data.teachers(),
        this.api.assignments(id),
      ]);
      this.classes.set(classes);
      this.subjects.set(subjects);
      this.teachers.set(teachers);
      this.assignments.set(assignments);
      if (!this.semester()) {
        this.classId.set(String(classes[0]?.classId ?? ''));
      }
      this.semester.set(semester);
    });
  }
}
