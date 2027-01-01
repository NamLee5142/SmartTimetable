import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { SelectField } from '../../shared/select-field';
import { TextField, toNumber } from '../../shared/text-field';
import { SchoolCalendarApi, Semester } from '../school-calendar/school-calendar.api';
import { SemesterHeader } from '../school-calendar/semester-header';
import { describeSlots, parseSlot, Slot, slotKey } from '../school-calendar/week';
import { SchoolDataApi, Subject } from '../school-data/school-data.api';
import { fixedRuleTexts, schoolRuleTexts } from './rule-texts';
import { SlotGrid } from './slot-grid';
import { RuleParameters, RuleType, SchoolRule, TeachingPlanApi } from './teaching-plan.api';

/** The rules of the school for one semester, next to those that always apply. */
@Component({
  imports: [
    EditDialog,
    ReactiveFormsModule,
    RouterLink,
    SelectField,
    SemesterHeader,
    SlotGrid,
    TextField,
  ],
  selector: 'app-rules',
  templateUrl: './rules.html',
})
export class Rules {
  /** The semester, from the address. */
  readonly id = input.required<string>();

  private readonly api = inject(TeachingPlanApi);
  private readonly calendar = inject(SchoolCalendarApi);
  private readonly data = inject(SchoolDataApi);
  protected readonly loading = new Submission();
  protected readonly editor = new RecordEditor<SchoolRule>();
  protected readonly semester = signal<Semester | null>(null);
  protected readonly rules = signal<SchoolRule[]>([]);
  private readonly subjects = signal<Subject[]>([]);
  protected readonly texts = schoolRuleTexts;
  protected readonly fixedRules = fixedRuleTexts;
  protected readonly types = [
    { value: 'HARD', label: 'Bắt buộc, không bao giờ vi phạm' },
    { value: 'SOFT', label: 'Ưu tiên, đạt được thì tốt' },
  ];

  protected readonly form = inject(NonNullableFormBuilder).group({
    isActive: true,
    type: 'SOFT' as string,
    weight: '',
    maxLessonsPerDay: '',
    slots: [[] as string[]],
    subjectIds: [[] as number[]],
    /** Keys of the chosen periods by subject. */
    subjectSlots: new FormControl<Record<number, string[]>>({}, { nonNullable: true }),
  });
  protected readonly type = toSignal(this.form.controls.type.valueChanges);
  protected readonly slots = toSignal(this.form.controls.slots.valueChanges, { initialValue: [] });
  protected readonly subjectIds = toSignal(this.form.controls.subjectIds.valueChanges);
  private readonly subjectSlots = toSignal(this.form.controls.subjectSlots.valueChanges);

  /** The subject whose periods the grid shows. */
  protected readonly gridSubject = signal(0);
  protected readonly gridSlots = computed(() => this.subjectSlots()?.[this.gridSubject()] ?? []);
  /** The rule names periods that the semester no longer has. */
  protected readonly lostSlots = signal(false);

  /** What is in use, and what the rule names already. */
  protected readonly ruleSubjects = computed(() => {
    const parameters = this.editor.record()?.parameters;
    const named = new Set([
      ...(parameters?.subjectIds ?? []),
      ...(parameters?.subjectSlots ?? []).map((item) => item.subjectId),
    ]);
    return this.subjects()
      .filter((subject) => subject.isActive || named.has(subject.id))
      .map((subject) => ({
        ...subject,
        chosen: this.subjectSlots()?.[subject.id]?.length ?? 0,
      }));
  });

  protected readonly parameterError = computed(
    () =>
      Object.entries(this.editor.submission.fields()).find(([field]) =>
        field.startsWith('parameters.'),
      )?.[1],
  );

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.semester.set(null);
        void this.fetch();
      });
    });
  }

  protected state(rule: SchoolRule): string {
    return !rule.isActive
      ? 'Không áp dụng'
      : rule.type === 'HARD'
        ? 'Bắt buộc'
        : `Ưu tiên, mức ${rule.weight}`;
  }

  /** For example "Toán: Thứ Hai sáng, tiết 1, 2". */
  protected summary({ parameters }: SchoolRule): string[] {
    return [
      ...(parameters?.slots ? [describeSlots(parameters.slots)] : []),
      ...(parameters?.subjectSlots ?? []).map(
        (item) => `${this.subjectName(item.subjectId)}: ${describeSlots(item.slots)}`,
      ),
      ...(parameters?.subjectIds
        ? [parameters.subjectIds.map((id) => this.subjectName(id)).join(', ')]
        : []),
      ...(parameters?.maxLessonsPerDay
        ? [`Tối đa ${parameters.maxLessonsPerDay} tiết mỗi ngày`]
        : []),
    ];
  }

  protected edit(rule: SchoolRule): void {
    const { parameters } = rule;
    const named = [
      ...(parameters?.slots ?? []),
      ...(parameters?.subjectSlots ?? []).flatMap((item) => item.slots),
    ];
    this.lostSlots.set(this.existing(named).length < named.length);
    this.form.reset({
      isActive: rule.version === 0 || rule.isActive,
      type: rule.type ?? rule.allowedTypes[0],
      weight: String(rule.weight ?? 50),
      maxLessonsPerDay: String(parameters?.maxLessonsPerDay ?? ''),
      slots: this.existing(parameters?.slots ?? []),
      subjectIds: parameters?.subjectIds ?? [],
      subjectSlots: Object.fromEntries(
        (parameters?.subjectSlots ?? []).map((item) => [item.subjectId, this.existing(item.slots)]),
      ),
    });
    this.editor.open(rule);
    this.gridSubject.set(parameters?.subjectSlots?.[0]?.subjectId ?? this.ruleSubjects()[0]?.id);
  }

  protected chooseSlots(keys: string[]): void {
    this.form.controls.slots.setValue(keys);
    this.form.markAsDirty();
  }

  protected chooseSubjectSlots(keys: string[]): void {
    const control = this.form.controls.subjectSlots;
    control.setValue({ ...control.value, [this.gridSubject()]: keys });
    this.form.markAsDirty();
  }

  protected toggleSubject(id: number, isChosen: boolean): void {
    const control = this.form.controls.subjectIds;
    const others = control.value.filter((item) => item !== id);
    control.setValue(isChosen ? [...others, id] : others);
    this.form.markAsDirty();
  }

  protected save(): Promise<void> {
    const rule = this.editor.record()!;
    const { isActive, type, weight } = this.form.getRawValue();
    return this.editor.save(
      `quy tắc ${rule.code}`,
      () =>
        this.api.saveRule(Number(this.id()), rule.code, {
          type: type as RuleType,
          weight: type === 'SOFT' ? toNumber(weight) : null,
          isActive,
          parameters: this.typedParameters(rule),
          version: rule.version,
        }),
      () => this.fetch(),
    );
  }

  private typedParameters(rule: SchoolRule): RuleParameters {
    const { slots, subjectSlots, subjectIds, maxLessonsPerDay } = this.form.getRawValue();
    switch (rule.parameterKind) {
      case 'SLOTS':
        return { slots: slots.map(parseSlot) };
      case 'SUBJECT_SLOTS':
        return {
          subjectSlots: Object.entries(subjectSlots)
            .filter(([, keys]) => keys.length > 0)
            .map(([id, keys]) => ({ subjectId: Number(id), slots: keys.map(parseSlot) })),
        };
      case 'SUBJECT_IDS':
        return { subjectIds };
      case 'MAX_LESSONS_PER_DAY':
        return { maxLessonsPerDay: toNumber(maxLessonsPerDay) };
      case 'NONE':
        return {};
    }
  }

  /** Keys of those periods that the semester still has. */
  private existing(slots: Slot[]): string[] {
    return slots
      .filter((slot) =>
        this.semester()?.sessions.some(
          (item) =>
            item.dayOfWeek === slot.dayOfWeek &&
            item.session === slot.session &&
            item.periods.length >= slot.period,
        ),
      )
      .map(slotKey);
  }

  private subjectName(id: number): string {
    return this.subjects().find((subject) => subject.id === id)?.name ?? '';
  }

  private fetch(): Promise<unknown> {
    return this.loading.run(async () => {
      const id = Number(this.id());
      const [semester, subjects, rules] = await Promise.all([
        this.calendar.semester(id),
        this.data.subjects(),
        this.api.rules(id),
      ]);
      this.subjects.set(subjects);
      this.rules.set(rules);
      this.semester.set(semester);
    });
  }
}
