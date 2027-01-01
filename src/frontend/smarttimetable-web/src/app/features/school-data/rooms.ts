import { Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Submission } from '../../core/submission';
import { EditDialog } from '../../shared/edit-dialog';
import { RecordEditor } from '../../shared/record-editor';
import { SelectField } from '../../shared/select-field';
import { TextField } from '../../shared/text-field';
import { Room, RoomType, SchoolDataApi } from './school-data.api';

/** Rooms, and the kinds of special rooms that subjects can ask for. */
@Component({
  imports: [EditDialog, ReactiveFormsModule, SelectField, TextField],
  selector: 'app-rooms',
  templateUrl: './rooms.html',
})
export class Rooms {
  private readonly api = inject(SchoolDataApi);
  protected readonly loading = new Submission();
  protected readonly roomEditor = new RecordEditor<Room>();
  protected readonly typeEditor = new RecordEditor<RoomType>();
  protected readonly rooms = signal<Room[] | null>(null);
  protected readonly roomTypes = signal<RoomType[]>([]);
  protected readonly typeOptions = computed(() =>
    this.roomTypes().map((type) => ({ value: String(type.id), label: type.name })),
  );

  protected readonly roomForm = inject(NonNullableFormBuilder).group({
    code: '',
    name: '',
    roomTypeId: '',
    isActive: true,
  });
  protected readonly typeForm = inject(NonNullableFormBuilder).group({ name: '' });

  constructor() {
    void this.load();
  }

  protected typeOf(room: Room): string {
    return this.roomTypes().find((type) => type.id === room.roomTypeId)?.name ?? 'Phòng học thường';
  }

  protected editRoom(room: Room | null): void {
    this.typeEditor.saved.set('');
    this.roomForm.reset({ ...room, roomTypeId: String(room?.roomTypeId ?? '') });
    this.roomEditor.open(room);
  }

  protected editType(type: RoomType | null): void {
    this.roomEditor.saved.set('');
    this.typeForm.reset({ name: type?.name });
    this.typeEditor.open(type);
  }

  protected saveRoom(): Promise<void> {
    const { roomTypeId, ...values } = this.roomForm.getRawValue();
    return this.roomEditor.save(
      `phòng ${values.name.trim()}`,
      () =>
        this.api.saveRoom(this.roomEditor.record()?.id, {
          ...values,
          roomTypeId: roomTypeId ? Number(roomTypeId) : null,
        }),
      () => this.load(),
    );
  }

  protected saveType(): Promise<void> {
    const values = this.typeForm.getRawValue();
    return this.typeEditor.save(
      `loại phòng ${values.name.trim()}`,
      () => this.api.saveRoomType(this.typeEditor.record()?.id, values),
      () => this.load(),
    );
  }

  private load(): Promise<unknown> {
    return this.loading.run(async () => {
      const [rooms, roomTypes] = await Promise.all([this.api.rooms(), this.api.roomTypes()]);
      this.roomTypes.set(roomTypes);
      this.rooms.set(rooms);
    });
  }
}
