import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { pinProblems } from '../../core/api-error';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { SelectField } from '../../shared/select-field';
import { toNumber } from '../../shared/text-field';
import { SchoolCalendarApi, Semester } from '../school-calendar/school-calendar.api';
import { SemesterHeader } from '../school-calendar/semester-header';
import { slotName } from '../school-calendar/week';
import { ClassSettings, Room, SchoolDataApi, Subject } from '../school-data/school-data.api';
import { Assignment, PinnedLesson, PinSubjectResult, TeachingPlanApi } from './teaching-plan.api';

/** Lessons of one subject at the same time, for example the flag ceremony of the whole school. */
interface PinGroup {
  subjectId: number;
  timeSlotId: number;
  lessons: PinnedLesson[];
}

/** Lessons that the solver must leave where they are. */
@Component({
  imports: [EditDialog, ReactiveFormsModule, RouterLink, SelectField, SemesterHeader],
  selector: 'app-pinned-lessons',
  styles: `
    .lessons {
      display: flex;
      flex-wrap: wrap;
      gap: 0.25rem 1rem;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .buttons {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      margin-bottom: 1rem;
    }

    .secondary {
      padding: 0.6rem 1rem;
    }
  `,
  templateUrl: './pinned-lessons.html',
})
export class PinnedLessons {
  /** The semester, from the address. */
  readonly id = input.required<string>();

  private readonly api = inject(TeachingPlanApi);
  private readonly calendar = inject(SchoolCalendarApi);
  private readonly data = inject(SchoolDataApi);
  protected readonly loading = new Submission();
  protected readonly removing = new Submission();
  protected readonly schoolEditor = new RecordEditor<never>();
  protected readonly lessonEditor = new RecordEditor<never>();
  protected readonly result = signal<PinSubjectResult | null>(null);
  protected readonly semester = signal<Semester | null>(null);
  protected readonly lessons = signal<PinnedLesson[]>([]);
  private readonly classes = signal<ClassSettings[]>([]);
  private readonly assignments = signal<Assignment[]>([]);
  private readonly subjects = signal<Subject[]>([]);
  private readonly rooms = signal<Room[]>([]);

  /** All periods in the order of the week. */
  private readonly slots = computed(() =>
    [...(this.semester()?.sessions ?? [])]
      .sort(
        (one, other) => one.dayOfWeek - other.dayOfWeek || other.session.localeCompare(one.session),
      )
      .flatMap((session) =>
        session.periods.map((period) => ({
          id: period.id,
          sessionId: session.id,
          name: slotName({
            dayOfWeek: session.dayOfWeek,
            session: session.session,
            period: period.index,
          }),
        })),
      ),
  );

  protected readonly groups = computed(() => {
    const groups = new Map<string, PinGroup>();
    const classes = this.classes().map((item) => item.classId);
    for (const lesson of [...this.lessons()].sort(
      (one, other) => classes.indexOf(one.classId) - classes.indexOf(other.classId),
    )) {
      const { subjectId, timeSlotId } = lesson;
      const key = `${subjectId} ${timeSlotId}`;
      const group = groups.get(key) ?? { subjectId, timeSlotId, lessons: [] };
      group.lessons.push(lesson);
      groups.set(key, group);
    }
    const order = this.slots().map((slot) => slot.id);
    return [...groups.values()].sort(
      (one, other) => order.indexOf(one.timeSlotId) - order.indexOf(other.timeSlotId),
    );
  });

  protected readonly broken = computed(() => this.lessons().filter((lesson) => lesson.problem));

  protected readonly schoolForm = inject(NonNullableFormBuilder).group({
    subjectId: '',
    timeSlotId: '',
  });
  protected readonly lessonForm = inject(NonNullableFormBuilder).group({
    classId: '',
    teachingAssignmentId: '',
    timeSlotId: '',
    roomId: '',
  });
  private readonly typedClass = toSignal(this.lessonForm.controls.classId.valueChanges);
  private readonly typedAssignment = toSignal(
    this.lessonForm.controls.teachingAssignmentId.valueChanges,
  );

  protected readonly hasAssignments = computed(() => this.assignments().length > 0);
  protected readonly slotOptions = computed(() =>
    this.slots().map((slot) => ({ value: String(slot.id), label: slot.name })),
  );
  protected readonly subjectOptions = computed(() =>
    this.subjects()
      .filter((subject) => this.assignments().some((item) => item.subjectId === subject.id))
      // Activities are what a whole school does at the same time
      .sort((one, other) => other.kind.localeCompare(one.kind))
      .map((subject) => ({ value: String(subject.id), label: subject.name })),
  );
  protected readonly classOptions = computed(() =>
    this.classes()
      .filter((item) => this.assignments().some(({ classId }) => classId === item.classId))
      .map((item) => ({ value: String(item.classId), label: item.name })),
  );
  protected readonly assignmentOptions = computed(() =>
    this.assignments()
      .filter((item) => String(item.classId) === this.typedClass())
      .map((item) => ({ value: String(item.id), label: this.subjectName(item.subjectId) })),
  );
  protected readonly classSlotOptions = computed(() => {
    const allowed = this.classes().find(
      (item) => String(item.classId) === this.typedClass(),
    )?.allowedSessionIds;
    return this.slots()
      .filter((slot) => allowed?.includes(slot.sessionId))
      .map((slot) => ({ value: String(slot.id), label: slot.name }));
  });

  /** Empty when there is no choice: the class has its own room, or the lesson needs none. */
  protected readonly roomOptions = computed(() => {
    const assignment = this.assignments().find(
      (item) => String(item.id) === this.typedAssignment(),
    );
    const subject = this.subjects().find((item) => item.id === assignment?.subjectId);
    if (
      !subject ||
      subject.roomNeed === 'NONE' ||
      (subject.roomNeed === 'STANDARD' && this.semester()?.classesHaveFixedRoom)
    ) {
      return [];
    }
    return this.rooms()
      .filter((room) => room.isActive && room.roomTypeId === subject.roomTypeId)
      .map((room) => ({ value: String(room.id), label: `${room.code}, ${room.name}` }));
  });

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.semester.set(null);
        void this.fetch();
      });
    });
  }

  protected subjectName(id: number): string {
    return this.subjects().find((subject) => subject.id === id)?.name ?? '';
  }

  protected className(id: number): string {
    return this.classes().find((item) => item.classId === id)?.name ?? '';
  }

  protected roomCode(id: number): string {
    return this.rooms().find((room) => room.id === id)?.code ?? '';
  }

  protected slotText(id: number): string {
    return this.slots().find((slot) => slot.id === id)?.name ?? '';
  }

  protected problemText(code: string): string {
    return pinProblems[code] ?? 'Không thể học ở tiết này.';
  }

  protected openSchool(): void {
    this.forget();
    this.schoolForm.reset();
    this.schoolEditor.open(null);
  }

  protected openLesson(): void {
    this.forget();
    this.lessonForm.reset();
    this.lessonEditor.open(null);
  }

  /** The choices below depend on the class and the subject. */
  protected clearAfter(field: 'classId' | 'teachingAssignmentId'): void {
    const { teachingAssignmentId, timeSlotId, roomId } = this.lessonForm.controls;
    roomId.setValue('');
    if (field === 'classId') {
      teachingAssignmentId.setValue('');
      timeSlotId.setValue('');
    }
  }

  protected async pinSchool(): Promise<void> {
    const subjectId = toNumber(this.schoolForm.getRawValue().subjectId);
    const timeSlotId = toNumber(this.schoolForm.getRawValue().timeSlotId);
    let result: PinSubjectResult | null = null;
    await this.schoolEditor.save(
      `tiết ghim ${this.subjectName(subjectId ?? 0)}`,
      async () => {
        result = await this.api.pinSubject(Number(this.id()), { subjectId, timeSlotId });
      },
      () => this.fetch(),
    );
    // The result says more, and maybe no class could have the lesson
    this.schoolEditor.saved.set('');
    this.result.set(result);
  }

  protected pinLesson(): Promise<void> {
    const typed = this.lessonForm.getRawValue();
    return this.lessonEditor.save(
      `tiết ghim của lớp ${this.className(Number(typed.classId))}`,
      () =>
        this.api.pin(Number(this.id()), {
          teachingAssignmentId: toNumber(typed.teachingAssignmentId),
          timeSlotId: toNumber(typed.timeSlotId),
          roomId: toNumber(typed.roomId),
        }),
      () => this.fetch(),
    );
  }

  protected unpin(lesson: PinnedLesson): Promise<unknown> {
    return this.remove(() => this.api.unpin(lesson.id));
  }

  protected async unpinGroup(group: PinGroup): Promise<void> {
    const what = `${this.subjectName(group.subjectId)}, ${this.slotText(group.timeSlotId)}`;
    if (confirm(`Bỏ ghim ${what} của ${group.lessons.length} lớp?`)) {
      await this.remove(() =>
        this.api.unpinSubject(Number(this.id()), group.subjectId, group.timeSlotId),
      );
    }
  }

  private remove(action: () => Promise<void>): Promise<unknown> {
    this.forget();
    return this.removing.run(async () => {
      await action();
      await this.fetch();
    });
  }

  /** Messages about what was done before. */
  private forget(): void {
    this.result.set(null);
    this.removing.show('');
    this.schoolEditor.saved.set('');
    this.lessonEditor.saved.set('');
  }

  private fetch(): Promise<unknown> {
    return this.loading.run(async () => {
      const id = Number(this.id());
      const [semester, classes, subjects, rooms, assignments, lessons] = await Promise.all([
        this.calendar.semester(id),
        this.data.classSettings(id),
        this.data.subjects(),
        this.data.rooms(),
        this.api.assignments(id),
        this.api.pinnedLessons(id),
      ]);
      this.classes.set(classes);
      this.subjects.set(subjects);
      this.rooms.set(rooms);
      this.assignments.set(assignments.filter((item) => item.isActive));
      this.lessons.set(lessons);
      this.semester.set(semester);
    });
  }
}
