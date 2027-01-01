import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { SelectField } from '../../shared/select-field';
import { SavedSession, SchoolCalendarApi, Semester } from '../school-calendar/school-calendar.api';
import { SemesterHeader } from '../school-calendar/semester-header';
import { dayNames } from '../school-calendar/week';
import { ClassSettings, Room, SchoolDataApi, Teacher } from './school-data.api';

/** Homeroom teachers, fixed rooms and allowed sessions of all classes in one semester. */
@Component({
  imports: [EditDialog, ReactiveFormsModule, RouterLink, SelectField, SemesterHeader],
  selector: 'app-class-settings-page',
  templateUrl: './class-settings.html',
})
export class ClassSettingsPage {
  /** The semester, from the address. */
  readonly id = input.required<string>();

  private readonly api = inject(SchoolDataApi);
  private readonly calendar = inject(SchoolCalendarApi);
  protected readonly loading = new Submission();
  protected readonly editor = new RecordEditor<ClassSettings>();
  protected readonly dayNames = dayNames;
  protected readonly semester = signal<Semester | null>(null);
  protected readonly classes = signal<ClassSettings[]>([]);
  private readonly teachers = signal<Teacher[]>([]);
  private readonly rooms = signal<Room[]>([]);

  protected readonly form = inject(NonNullableFormBuilder).group({
    homeroomTeacherId: '',
    homeRoomId: '',
    allowedSessionIds: [[] as number[]],
  });
  private readonly chosenTeacher = toSignal(this.form.controls.homeroomTeacherId.valueChanges);
  protected readonly chosenSessions = toSignal(this.form.controls.allowedSessionIds.valueChanges);

  /** Teachers who are free to take the class. Nobody is the homeroom teacher of two classes. */
  protected readonly teacherOptions = computed(() => {
    const record = this.editor.record();
    const own = record?.homeroomTeacherId;
    const taken = new Set(
      this.classes()
        .filter((item) => item.classId !== record?.classId)
        .map((item) => item.homeroomTeacherId),
    );
    return this.teachers()
      .filter((teacher) => teacher.id === own || (teacher.isActive && !taken.has(teacher.id)))
      .map((teacher) => ({
        value: String(teacher.id),
        label: `${teacher.fullName} (${teacher.code})`,
      }));
  });

  protected readonly roomOptions = computed(() => {
    const own = this.editor.record()?.homeRoomId;
    return this.rooms()
      .filter((room) => room.id === own || room.isActive)
      .map((room) => ({ value: String(room.id), label: `${room.code}, ${room.name}` }));
  });

  protected readonly sessionGroups = computed(() =>
    (
      [
        ['MORNING', 'Buổi sáng được học'],
        ['AFTERNOON', 'Buổi chiều được học'],
      ] as const
    )
      .map(([code, title]) => ({
        title,
        sessions: this.sessionsOf(code, this.semester()?.sessions ?? []),
      }))
      .filter((group) => group.sessions.length > 0),
  );

  /** Tells what happens to the flag ceremony and class meeting when the homeroom teacher changes. */
  protected readonly transferNotice = computed(() => {
    const record = this.editor.record();
    const teacherId = this.chosenTeacher();
    if (!record?.version || !teacherId || teacherId === String(record.homeroomTeacherId ?? '')) {
      return '';
    }
    return record.homeroomTeacherId === null
      ? 'Mọi phân công hoạt động của lớp (Chào cờ, Sinh hoạt lớp...) sẽ tự chuyển sang giáo viên này.'
      : `Chào cờ, Sinh hoạt lớp và hoạt động khác của lớp do ${this.teacherOf(record)} phụ trách sẽ tự chuyển sang giáo viên mới. Môn văn hóa không chuyển.`;
  });

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.semester.set(null);
        void this.load();
      });
    });
  }

  protected teacherOf(item: ClassSettings): string {
    return this.teachers().find((teacher) => teacher.id === item.homeroomTeacherId)?.fullName ?? '';
  }

  protected roomOf(item: ClassSettings): string {
    return this.rooms().find((room) => room.id === item.homeRoomId)?.code ?? '';
  }

  /** For example "Sáng: Hai, Ba. Chiều: Tư." */
  protected sessionSummary(item: ClassSettings, semester: Semester): string {
    const allowed = semester.sessions.filter(({ id }) => item.allowedSessionIds.includes(id));
    return (
      [
        ['MORNING', 'Sáng'],
        ['AFTERNOON', 'Chiều'],
      ] as const
    )
      .map(([code, name]) => ({ name, sessions: this.sessionsOf(code, allowed) }))
      .filter(({ sessions }) => sessions.length > 0)
      .map(
        ({ name, sessions }) =>
          `${name}: ${sessions.map(({ dayOfWeek }) => dayNames[dayOfWeek - 1].replace('Thứ ', '')).join(', ')}.`,
      )
      .join(' ');
  }

  protected edit(item: ClassSettings): void {
    // Classes of a grade usually have the same sessions, so a new one starts with those of another
    const example =
      item.version > 0
        ? item
        : this.classes().find((other) => other.version > 0 && other.grade === item.grade);
    this.form.reset({
      homeroomTeacherId: String(item.homeroomTeacherId ?? ''),
      homeRoomId: String(item.homeRoomId ?? ''),
      allowedSessionIds: example?.allowedSessionIds ?? [],
    });
    this.editor.open(item);
  }

  protected toggle(sessionId: number, isAllowed: boolean): void {
    const control = this.form.controls.allowedSessionIds;
    const others = control.value.filter((id) => id !== sessionId);
    control.setValue(isAllowed ? [...others, sessionId] : others);
    control.markAsDirty();
  }

  protected save(): Promise<void> {
    const item = this.editor.record()!;
    const { homeroomTeacherId, homeRoomId, allowedSessionIds } = this.form.getRawValue();
    return this.editor.save(
      `lớp ${item.name}`,
      () =>
        this.api.saveClassSettings(Number(this.id()), item.classId, {
          homeroomTeacherId: homeroomTeacherId ? Number(homeroomTeacherId) : null,
          homeRoomId: homeRoomId ? Number(homeRoomId) : null,
          allowedSessionIds,
          version: item.version,
        }),
      () => this.load(),
    );
  }

  private sessionsOf(code: string, sessions: SavedSession[]): SavedSession[] {
    return sessions
      .filter(({ session }) => session === code)
      .sort((one, other) => one.dayOfWeek - other.dayOfWeek);
  }

  private load(): Promise<unknown> {
    return this.loading.run(async () => {
      const id = Number(this.id());
      const [semester, classes, teachers, rooms] = await Promise.all([
        this.calendar.semester(id),
        this.api.classSettings(id),
        this.api.teachers(),
        this.api.rooms(),
      ]);
      this.classes.set(classes);
      this.teachers.set(teachers);
      this.rooms.set(rooms);
      this.semester.set(semester);
    });
  }
}
