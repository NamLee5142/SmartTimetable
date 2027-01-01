import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface RoomType {
  id: number;
  name: string;
}

export interface Room {
  id: number;
  code: string;
  name: string;
  /** Empty for an ordinary classroom. */
  roomTypeId: number | null;
  isActive: boolean;
}

export type SubjectKind = 'ACADEMIC' | 'ACTIVITY';
export type RoomNeed = 'STANDARD' | 'SPECIAL' | 'NONE';

export interface Subject {
  id: number;
  code: string;
  name: string;
  /** Cannot change once the subject exists. */
  kind: SubjectKind;
  roomNeed: RoomNeed;
  roomTypeId: number | null;
  isActive: boolean;
}

export interface Teacher {
  id: number;
  code: string;
  fullName: string;
  subjectId: number;
  username: string | null;
  isActive: boolean;
  version: number;
}

export type TeacherValues = Omit<Teacher, 'id' | 'subjectId'> & { subjectId: number | null };

export interface SchoolClass {
  id: number;
  name: string;
  grade: number;
  isActive: boolean;
}

export interface ClassSettings {
  classId: number;
  name: string;
  grade: number;
  isActive: boolean;
  homeroomTeacherId: number | null;
  homeRoomId: number | null;
  allowedSessionIds: number[];
  /** 0 while the class has not been set up for the semester. */
  version: number;
}

export type ClassSettingsValues = Pick<
  ClassSettings,
  'homeroomTeacherId' | 'homeRoomId' | 'allowedSessionIds' | 'version'
>;

@Service()
export class SchoolDataApi {
  private readonly http = inject(HttpClient);

  roomTypes(): Promise<RoomType[]> {
    return this.list('/api/room-types');
  }

  saveRoomType(id: number | undefined, values: Omit<RoomType, 'id'>): Promise<void> {
    return this.save('/api/room-types', id, values);
  }

  rooms(): Promise<Room[]> {
    return this.list('/api/rooms');
  }

  saveRoom(id: number | undefined, values: Omit<Room, 'id'>): Promise<void> {
    return this.save('/api/rooms', id, values);
  }

  subjects(): Promise<Subject[]> {
    return this.list('/api/subjects');
  }

  saveSubject(id: number | undefined, values: Omit<Subject, 'id'>): Promise<void> {
    return this.save('/api/subjects', id, values);
  }

  teachers(): Promise<Teacher[]> {
    return this.list('/api/teachers');
  }

  saveTeacher(id: number | undefined, values: TeacherValues): Promise<void> {
    return this.save('/api/teachers', id, values);
  }

  classes(yearId: number): Promise<SchoolClass[]> {
    return this.list(`/api/school-years/${yearId}/classes`);
  }

  async createClass(yearId: number, values: Omit<SchoolClass, 'id'>): Promise<void> {
    await firstValueFrom(this.http.post(`/api/school-years/${yearId}/classes`, values));
  }

  async changeClass(id: number, values: Omit<SchoolClass, 'id'>): Promise<void> {
    await firstValueFrom(this.http.put(`/api/classes/${id}`, values));
  }

  classSettings(semesterId: number): Promise<ClassSettings[]> {
    return this.list(`/api/semesters/${semesterId}/classes`);
  }

  async saveClassSettings(
    semesterId: number,
    classId: number,
    values: ClassSettingsValues,
  ): Promise<void> {
    await firstValueFrom(this.http.put(`/api/semesters/${semesterId}/classes/${classId}`, values));
  }

  private list<T>(url: string): Promise<T[]> {
    return firstValueFrom(this.http.get<T[]>(url));
  }

  /** Creates a record when there is no id yet. */
  private async save(url: string, id: number | undefined, values: object): Promise<void> {
    await firstValueFrom(
      id === undefined ? this.http.post(url, values) : this.http.put(`${url}/${id}`, values),
    );
  }
}
