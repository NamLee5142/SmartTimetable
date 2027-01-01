import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Slot } from '../school-calendar/week';

export interface Assignment {
  id: number;
  classId: number;
  subjectId: number;
  teacherId: number;
  lessonsPerWeek: number;
  doublePeriodCount: number | null;
  maxLessonsPerDay: number | null;
  isActive: boolean;
  /** An activity that somebody else than the homeroom teacher leads. */
  differsFromHomeroomTeacher: boolean;
  version: number;
}

export interface LessonValues {
  /** Empty for a new activity means the homeroom teacher. */
  teacherId: number | null;
  lessonsPerWeek: number | null;
  doublePeriodCount: number | null;
  maxLessonsPerDay: number | null;
}

export interface PinnedLesson {
  id: number;
  teachingAssignmentId: number;
  classId: number;
  subjectId: number;
  teacherId: number;
  timeSlotId: number;
  roomId: number | null;
  /** Why the lesson can no longer take place there. */
  problem: string | null;
}

export interface PinSubjectResult {
  pinned: number;
  refused: { teachingAssignmentId: number; classId: number; code: string }[];
}

export type RuleType = 'HARD' | 'SOFT';
export type RuleParameterKind =
  'NONE' | 'SLOTS' | 'SUBJECT_SLOTS' | 'SUBJECT_IDS' | 'MAX_LESSONS_PER_DAY';

/** Every rule uses only the parameters that belong to it. */
export interface RuleParameters {
  slots?: Slot[] | null;
  subjectSlots?: { subjectId: number; slots: Slot[] }[] | null;
  subjectIds?: number[] | null;
  maxLessonsPerDay?: number | null;
}

export interface SchoolRule {
  code: string;
  parameterKind: RuleParameterKind;
  allowedTypes: RuleType[];
  /** Empty while the school has not set up the rule. */
  type: RuleType | null;
  weight: number | null;
  isActive: boolean;
  parameters: RuleParameters | null;
  version: number;
}

export type SchoolRuleValues = Pick<
  SchoolRule,
  'type' | 'weight' | 'isActive' | 'parameters' | 'version'
>;

@Service()
export class TeachingPlanApi {
  private readonly http = inject(HttpClient);

  assignments(semesterId: number): Promise<Assignment[]> {
    return firstValueFrom(
      this.http.get<Assignment[]>(`/api/semesters/${semesterId}/teaching-assignments`),
    );
  }

  async createAssignment(
    semesterId: number,
    values: LessonValues & { classId: number | null; subjectId: number | null },
  ): Promise<void> {
    await firstValueFrom(
      this.http.post(`/api/semesters/${semesterId}/teaching-assignments`, values),
    );
  }

  async changeAssignment(
    id: number,
    values: LessonValues & { isActive: boolean; version: number },
  ): Promise<void> {
    await firstValueFrom(this.http.put(`/api/teaching-assignments/${id}`, values));
  }

  pinnedLessons(semesterId: number): Promise<PinnedLesson[]> {
    return firstValueFrom(
      this.http.get<PinnedLesson[]>(`/api/semesters/${semesterId}/pinned-lessons`),
    );
  }

  async pin(
    semesterId: number,
    values: {
      teachingAssignmentId: number | null;
      timeSlotId: number | null;
      roomId: number | null;
    },
  ): Promise<void> {
    await firstValueFrom(this.http.post(`/api/semesters/${semesterId}/pinned-lessons`, values));
  }

  async unpin(id: number): Promise<void> {
    await firstValueFrom(this.http.delete(`/api/pinned-lessons/${id}`));
  }

  /** Pins one lesson of the subject in every class that can have it then. */
  pinSubject(
    semesterId: number,
    values: { subjectId: number | null; timeSlotId: number | null },
  ): Promise<PinSubjectResult> {
    return firstValueFrom(
      this.http.post<PinSubjectResult>(
        `/api/semesters/${semesterId}/pinned-lessons/by-subject`,
        values,
      ),
    );
  }

  async unpinSubject(semesterId: number, subjectId: number, timeSlotId: number): Promise<void> {
    await firstValueFrom(
      this.http.delete(`/api/semesters/${semesterId}/pinned-lessons/by-subject`, {
        params: { subjectId, timeSlotId },
      }),
    );
  }

  rules(semesterId: number): Promise<SchoolRule[]> {
    return firstValueFrom(this.http.get<SchoolRule[]>(`/api/semesters/${semesterId}/school-rules`));
  }

  async saveRule(semesterId: number, code: string, values: SchoolRuleValues): Promise<void> {
    await firstValueFrom(
      this.http.put(`/api/semesters/${semesterId}/school-rules/${code}`, values),
    );
  }
}
