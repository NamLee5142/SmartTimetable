import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { Option, SelectField } from '../../shared/select-field';
import { TextField } from '../../shared/text-field';
import { RoomNeed, RoomType, SchoolDataApi, Subject, SubjectKind } from './school-data.api';

@Component({
  imports: [EditDialog, ReactiveFormsModule, SelectField, TextField],
  selector: 'app-subjects',
  templateUrl: './subjects.html',
})
export class Subjects {
  private readonly api = inject(SchoolDataApi);
  protected readonly loading = new Submission();
  protected readonly editor = new RecordEditor<Subject>();
  protected readonly subjects = signal<Subject[] | null>(null);
  private readonly roomTypes = signal<RoomType[]>([]);

  protected readonly kinds: Option[] = [
    { value: 'ACADEMIC', label: 'Môn văn hóa' },
    { value: 'ACTIVITY', label: 'Hoạt động (Chào cờ, Sinh hoạt lớp...)' },
  ];
  protected readonly roomNeeds: Option[] = [
    { value: 'STANDARD', label: 'Phòng học thường' },
    { value: 'SPECIAL', label: 'Phòng chức năng' },
    { value: 'NONE', label: 'Không cần phòng' },
  ];
  protected readonly roomTypeOptions = computed(() =>
    this.roomTypes().map((type) => ({ value: String(type.id), label: type.name })),
  );

  protected readonly form = inject(NonNullableFormBuilder).group({
    code: '',
    name: '',
    kind: 'ACADEMIC',
    roomNeed: 'STANDARD',
    roomTypeId: '',
    isActive: true,
  });
  protected readonly roomNeed = toSignal(this.form.controls.roomNeed.valueChanges);

  constructor() {
    void this.load();
  }

  protected roomOf(subject: Subject): string {
    return subject.roomNeed === 'SPECIAL'
      ? (this.roomTypes().find((type) => type.id === subject.roomTypeId)?.name ?? '')
      : this.roomNeeds.find((need) => need.value === subject.roomNeed)!.label;
  }

  protected edit(subject: Subject | null): void {
    this.form.reset({ ...subject, roomTypeId: String(subject?.roomTypeId ?? '') });
    if (subject) {
      this.form.controls.kind.disable();
    } else {
      this.form.controls.kind.enable();
    }
    this.editor.open(subject);
  }

  protected save(): Promise<void> {
    const { kind, roomNeed, roomTypeId, ...values } = this.form.getRawValue();
    return this.editor.save(
      `môn ${values.name.trim()}`,
      () =>
        this.api.saveSubject(this.editor.record()?.id, {
          ...values,
          kind: kind as SubjectKind,
          roomNeed: roomNeed as RoomNeed,
          roomTypeId: roomNeed === 'SPECIAL' && roomTypeId ? Number(roomTypeId) : null,
        }),
      () => this.load(),
    );
  }

  private load(): Promise<unknown> {
    return this.loading.run(async () => {
      const [subjects, roomTypes] = await Promise.all([this.api.subjects(), this.api.roomTypes()]);
      this.roomTypes.set(roomTypes);
      this.subjects.set(subjects);
    });
  }
}
