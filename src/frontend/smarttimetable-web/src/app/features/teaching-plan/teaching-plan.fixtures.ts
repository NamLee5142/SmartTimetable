import { Semester } from '../school-calendar/school-calendar.api';
import { ClassSettings, Room, Subject, Teacher } from '../school-data/school-data.api';
import { Assignment } from './teaching-plan.api';

const period = (id: number, index: number) => ({ id, index, start: '07:00:00', end: '07:45:00' });

/** Two periods on Monday morning, one on Tuesday afternoon. */
export const semester: Semester = {
  id: 7,
  name: 'Học kỳ I',
  startDate: '2026-09-05',
  endDate: '2027-01-17',
  schoolYearId: 5,
  classesHaveFixedRoom: true,
  timetableVisibility: 'SCHOOL',
  sessions: [
    { id: 21, dayOfWeek: 1, session: 'MORNING', periods: [period(31, 1), period(32, 2)] },
    { id: 22, dayOfWeek: 2, session: 'AFTERNOON', periods: [period(33, 1)] },
  ],
  version: 1,
};

const maths: Subject = {
  id: 1,
  code: 'TOAN',
  name: 'Toán',
  kind: 'ACADEMIC',
  roomNeed: 'STANDARD',
  roomTypeId: null,
  isActive: true,
};
export const subjects: Subject[] = [
  maths,
  { ...maths, id: 2, code: 'CHAOCO', name: 'Chào cờ', kind: 'ACTIVITY', roomNeed: 'NONE' },
  { ...maths, id: 3, code: 'TIN', name: 'Tin học', roomNeed: 'SPECIAL', roomTypeId: 8 },
];

const an: Teacher = {
  id: 1,
  code: 'GV1',
  fullName: 'An',
  subjectId: 1,
  username: null,
  isActive: true,
  version: 1,
};
export const teachers: Teacher[] = [
  an,
  { ...an, id: 2, code: 'GV2', fullName: 'Bình', subjectId: 3 },
  { ...an, id: 3, code: 'GV3', fullName: 'Chi', isActive: false },
];

const first: ClassSettings = {
  classId: 11,
  name: '10A1',
  grade: 10,
  isActive: true,
  homeroomTeacherId: 1,
  homeRoomId: null,
  allowedSessionIds: [21],
  version: 1,
};
export const classes: ClassSettings[] = [
  first,
  { ...first, classId: 12, name: '10A2', homeroomTeacherId: null, allowedSessionIds: [21, 22] },
];

const room: Room = { id: 4, code: 'P101', name: 'Phòng 101', roomTypeId: null, isActive: true };
export const rooms: Room[] = [room, { ...room, id: 5, code: 'PM1', name: 'Máy 1', roomTypeId: 8 }];

export const mathsOfFirst: Assignment = {
  id: 41,
  classId: 11,
  subjectId: 1,
  teacherId: 1,
  lessonsPerWeek: 4,
  doublePeriodCount: 1,
  maxLessonsPerDay: null,
  isActive: true,
  differsFromHomeroomTeacher: false,
  version: 2,
};
