import { describeRoles } from '../../core/roles';
import { formatDate } from '../school-calendar/school-calendar.api';
import { dayNames, describeSlots, parseSlot, Slot, slotName } from '../school-calendar/week';
import { AuditEntry, RecordNames } from './administration.api';

/** What people did, by code. The filter lists them in this order. */
export const actionNames: Record<string, string> = {
  LOGIN_SUCCEEDED: 'Đăng nhập',
  LOGIN_FAILED: 'Đăng nhập sai mật khẩu',
  ACCOUNT_LOCKED: 'Tạm khóa do nhập sai mật khẩu',
  LOGGED_OUT: 'Đăng xuất',
  PASSWORD_CHANGED: 'Tự đổi mật khẩu',
  SETUP_COMPLETED: 'Thiết lập lần đầu',
  USER_CREATED: 'Thêm tài khoản',
  USER_NAME_CHANGED: 'Sửa họ tên của tài khoản',
  USER_ROLES_CHANGED: 'Đổi vai trò',
  USER_DEACTIVATED: 'Khóa tài khoản',
  USER_ACTIVATED: 'Mở lại tài khoản',
  PASSWORD_RESET: 'Đặt lại mật khẩu',
  SCHOOL_YEAR_CREATED: 'Thêm năm học',
  SCHOOL_YEAR_CHANGED: 'Sửa năm học',
  SEMESTER_CREATED: 'Thêm học kỳ',
  SEMESTER_CHANGED: 'Sửa học kỳ',
  TIME_SLOTS_CHANGED: 'Sửa khung tiết học',
  SUBJECT_CREATED: 'Thêm môn học',
  SUBJECT_CHANGED: 'Sửa môn học',
  ROOM_TYPE_CREATED: 'Thêm loại phòng',
  ROOM_TYPE_CHANGED: 'Sửa loại phòng',
  ROOM_CREATED: 'Thêm phòng',
  ROOM_CHANGED: 'Sửa phòng',
  TEACHER_CREATED: 'Thêm giáo viên',
  TEACHER_CHANGED: 'Sửa giáo viên',
  CLASS_CREATED: 'Thêm lớp',
  CLASS_CHANGED: 'Sửa lớp',
  CLASS_SETTINGS_CHANGED: 'Cài đặt lớp trong học kỳ',
  TEACHING_ASSIGNMENT_CREATED: 'Thêm phân công',
  TEACHING_ASSIGNMENT_CHANGED: 'Sửa phân công',
  LESSON_PINNED: 'Ghim tiết',
  LESSON_UNPINNED: 'Bỏ ghim tiết',
  SCHOOL_RULE_CHANGED: 'Cài đặt quy tắc',
};

type Value = string | number | boolean | null | Value[] | { [property: string]: Value };
type Reader = (value: Value, names: RecordNames) => string;

const empty = 'trống';

const text: Reader = (value) => String(value);
const date: Reader = (value) => formatDate(String(value));
const yesOrNo: Reader = (value) => (value ? 'Có' : 'Không');
const oneOf =
  (words: Record<string, string>): Reader =>
  (value) =>
    words[String(value)] ?? String(value);
const nameOf =
  (type: string): Reader =>
  (id, names) =>
    names[type]?.[String(id)] ?? `số ${String(id)}`;
const sessionName = (session: Value) => {
  const { dayOfWeek, session: part } = session as unknown as Slot;
  return `${dayNames[dayOfWeek - 1]} ${part === 'MORNING' ? 'sáng' : 'chiều'}`;
};

/** How to show a property: its label and its value. */
const properties: Record<string, [label: string, read: Reader]> = {
  username: ['Tên đăng nhập', text],
  roles: ['Vai trò', (value) => describeRoles(value as string[])],
  schoolYear: ['Năm học', text],
  code: ['Mã', text],
  name: ['Tên', text],
  startDate: ['Ngày bắt đầu', date],
  endDate: ['Ngày kết thúc (dự kiến)', date],
  classesHaveFixedRoom: ['Lớp có phòng cố định', yesOrNo],
  timetableVisibility: [
    'Giáo viên xem thời khóa biểu',
    oneOf({ SCHOOL: 'Của toàn trường', RELATED: 'Chỉ phần liên quan' }),
  ],
  copiedFromSemesterId: ['Chép cài đặt từ', nameOf('Semester')],
  kind: ['Loại', oneOf({ ACADEMIC: 'Môn văn hóa', ACTIVITY: 'Hoạt động' })],
  roomNeed: [
    'Phòng cần dùng',
    oneOf({
      STANDARD: 'Phòng học thường',
      SPECIAL: 'Phòng chức năng',
      NONE: 'Không cần phòng',
    }),
  ],
  roomTypeId: ['Loại phòng', nameOf('RoomType')],
  grade: ['Khối', text],
  semesterId: ['Học kỳ', nameOf('Semester')],
  classId: ['Lớp', nameOf('SchoolClass')],
  subjectId: ['Môn', nameOf('Subject')],
  teacherId: ['Giáo viên', nameOf('Teacher')],
  homeroomTeacherId: ['Giáo viên chủ nhiệm', nameOf('Teacher')],
  homeRoomId: ['Phòng cố định', nameOf('Room')],
  allowedSessions: ['Buổi học', (value) => (value as Value[]).map(sessionName).join(', ')],
  lessonsPerWeek: ['Số tiết mỗi tuần', text],
  doublePeriodCount: ['Số cặp tiết đôi', text],
  maxLessonsPerDay: ['Số tiết tối đa mỗi ngày', text],
  timeSlotId: [
    'Tiết',
    (id, names) => {
      const place = names['TimeSlot']?.[String(id)];
      return place ? slotName(parseSlot(place)) : 'Tiết đã bị bỏ khỏi khung tiết học';
    },
  ],
  roomId: ['Phòng', nameOf('Room')],
  type: ['Mức độ', oneOf({ HARD: 'Bắt buộc', SOFT: 'Ưu tiên' })],
  weight: ['Trọng số', text],
  slots: ['Các tiết', (value) => describeSlots(value as unknown as Slot[])],
  subjectIds: [
    'Các môn',
    (value, names) =>
      (value as Value[]).map((id) => nameOf('Subject')(id, names)).join(', ') || 'Không có',
  ],
  isActive: ['Trạng thái', (value) => (value ? 'Đang dùng' : 'Ngưng dùng')],
};

/** Properties that the name of the record already tells. */
const toldByName: Record<string, string[]> = {
  TeachingAssignment: ['semesterId', 'classId', 'subjectId'],
  SchoolRule: ['semesterId', 'code'],
};

/** What an action changed, or the values it created or removed, one line each. */
export function describeValues(entry: AuditEntry, names: RecordNames): string[] {
  const before = read(entry.oldValue, entry, names);
  const after = read(entry.newValue, entry, names);
  if (!entry.oldValue || !entry.newValue) {
    return [...before, ...after]
      .filter(([, value]) => value !== empty)
      .map(([label, value]) => `${label}: ${value}`);
  }
  const lines = [...new Set([...before.keys(), ...after.keys()])]
    .filter((label) => before.get(label) !== after.get(label))
    .map((label) => `${label}: ${before.get(label) ?? empty} → ${after.get(label) ?? empty}`);
  const isRenamed = (JSON.parse(entry.newValue) as { nameChanged?: boolean }).nameChanged;
  return isRenamed ? ['Họ và tên: đã sửa', ...lines] : lines;
}

/** The values by label. */
function read(json: string | null, entry: AuditEntry, names: RecordNames): Map<string, string> {
  const result = new Map<string, string>();
  const skipped = toldByName[entry.entityType ?? ''] ?? [];

  const add = (value: Value, property: string): void => {
    if (skipped.includes(property) || property === 'nameChanged') {
      return;
    }
    const known = properties[property] as [string, Reader] | undefined;
    if (property === 'parameters') {
      addAll(JSON.parse(value as string) as Value);
    } else if (property === 'week') {
      addWeek(value as Value[]);
    } else if (property === 'subjectSlots') {
      for (const item of (value ?? []) as { subjectId: number; slots: Value }[]) {
        const subject = nameOf('Subject')(item.subjectId, names);
        result.set(subject, describeSlots(item.slots as unknown as Slot[]));
      }
    } else if (known) {
      result.set(known[0], value === null ? empty : known[1](value, names));
    } else if (value !== null && typeof value === 'object') {
      addAll(value);
    } else {
      result.set(property, String(value));
    }
  };
  const addAll = (values: Value): void =>
    Object.entries(values as Record<string, Value>).forEach(([property, value]) =>
      add(value, property),
    );
  const addWeek = (sessions: Value[]): void =>
    sessions.forEach((session) =>
      result.set(sessionName(session), (session as { periods: string }).periods),
    );

  const value = json ? (JSON.parse(json) as Value) : null;
  if (Array.isArray(value)) {
    if (entry.entityType === 'User') {
      add(value, 'roles');
    } else {
      addWeek(value);
    }
  } else if (typeof value === 'string') {
    add(value, 'name');
  } else if (value !== null) {
    addAll(value);
  }
  return result;
}
