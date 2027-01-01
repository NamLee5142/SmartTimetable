import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface SemesterSummary {
  id: number;
  name: string;
  startDate: string;
  endDate: string;
}

export interface SchoolYear {
  id: number;
  name: string;
  startDate: string;
  endDate: string;
  isActive: boolean;
  semesters: SemesterSummary[];
}

export interface SchoolYearValues {
  name: string;
  /** Empty when the person has not chosen a date. */
  startDate: string | null;
  endDate: string | null;
  isActive: boolean;
}

export type SessionCode = 'MORNING' | 'AFTERNOON';
export type TimetableVisibility = 'SCHOOL' | 'RELATED';

export interface TeachingSession {
  dayOfWeek: number;
  session: SessionCode;
  periods: { start: string | null; end: string | null }[];
}

export interface SavedPeriod {
  id: number;
  /** Counted from 1 in its session. */
  index: number;
  start: string;
  end: string;
}

/** Classes refer to sessions by their id, pinned lessons to periods. */
export interface SavedSession extends TeachingSession {
  id: number;
  periods: SavedPeriod[];
}

export interface Semester extends SemesterSummary {
  schoolYearId: number;
  classesHaveFixedRoom: boolean | null;
  timetableVisibility: TimetableVisibility;
  sessions: SavedSession[];
  /** Sent back with a change, so that nobody overwrites a newer change. */
  version: number;
}

export interface NewSemester {
  name: string;
  startDate: string | null;
  endDate: string | null;
  copyFromSemesterId: number | null;
}

export interface SemesterValues {
  name: string;
  startDate: string | null;
  endDate: string | null;
  classesHaveFixedRoom: boolean | null;
  timetableVisibility: TimetableVisibility;
}

@Service()
export class SchoolCalendarApi {
  private readonly http = inject(HttpClient);

  years(): Promise<SchoolYear[]> {
    return firstValueFrom(this.http.get<SchoolYear[]>('/api/school-years'));
  }

  createYear(values: SchoolYearValues): Promise<SchoolYear> {
    return firstValueFrom(this.http.post<SchoolYear>('/api/school-years', values));
  }

  async changeYear(id: number, values: SchoolYearValues): Promise<void> {
    await firstValueFrom(this.http.put(`/api/school-years/${id}`, values));
  }

  createSemester(yearId: number, values: NewSemester): Promise<Semester> {
    return firstValueFrom(
      this.http.post<Semester>(`/api/school-years/${yearId}/semesters`, values),
    );
  }

  semester(id: number): Promise<Semester> {
    return firstValueFrom(this.http.get<Semester>(`/api/semesters/${id}`));
  }

  async changeSemester(id: number, version: number, values: SemesterValues): Promise<void> {
    await firstValueFrom(this.http.put(`/api/semesters/${id}`, { ...values, version }));
  }

  async changeWeek(id: number, version: number, sessions: TeachingSession[]): Promise<void> {
    await firstValueFrom(this.http.put(`/api/semesters/${id}/time-slots`, { sessions, version }));
  }
}

/** 2026-09-05 becomes 05/09/2026. */
export function formatDate(date: string): string {
  return date.split('-').reverse().join('/');
}
