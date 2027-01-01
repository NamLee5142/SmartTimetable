import { HttpErrorResponse } from '@angular/common/http';

export interface ApiError {
  code: string;
  message: string;
  /** Messages by field name. */
  fields: Record<string, string>;
}

const messages: Record<string, string> = {
  login_failed:
    'Tên đăng nhập hoặc mật khẩu không đúng. Sau 5 lần sai, tài khoản bị khóa trong 15 phút.',
  setup_only_on_this_computer: 'Chỉ có thể thiết lập trên chính máy đang cài SmartTimetable.',
  setup_already_completed: 'SmartTimetable đã được thiết lập. Hãy đăng nhập.',
  current_password_wrong: 'Mật khẩu hiện tại không đúng.',
  password_change_required: 'Bạn cần đổi mật khẩu trước khi tiếp tục.',
  validation_failed: 'Hãy sửa các ô được đánh dấu.',
  name_taken: 'Tên này đã được dùng.',
  code_taken: 'Mã này đã được dùng.',
  changed_by_someone_else:
    'Người khác vừa thay đổi dữ liệu này. Hãy tải lại trang rồi sửa lại để không ghi đè lên nhau.',
  removed_period_has_pinned_lessons:
    'Không thể bỏ tiết học đang có tiết được ghim. Hãy bỏ ghim trước.',
  school_year_not_found: 'Không tìm thấy năm học này.',
  semester_not_found: 'Không tìm thấy học kỳ này.',
  class_not_found: 'Không tìm thấy lớp này.',
  room_not_found: 'Không tìm thấy phòng này.',
  room_type_not_found: 'Không tìm thấy loại phòng này.',
  subject_not_found: 'Không tìm thấy môn học này.',
  teacher_not_found: 'Không tìm thấy giáo viên này.',
  teaching_assignment_not_found: 'Không tìm thấy phân công này.',
  subject_already_assigned: 'Lớp này đã có phân công môn đó. Hãy sửa phân công đang có.',
  username_taken: 'Tên đăng nhập này đã được dùng.',
  user_not_found: 'Không tìm thấy tài khoản này.',
  own_account: 'Bạn không thể làm việc này với tài khoản của chính mình.',
  last_administrator: 'Cần còn ít nhất một quản trị viên đang hoạt động.',
  pinned_lesson_not_found: 'Tiết này đã được bỏ ghim. Hãy tải lại trang.',
};

const passwordMessages: Record<string, string> = {
  length: 'Mật khẩu cần có từ 8 đến 128 ký tự.',
  blank: 'Mật khẩu không được chỉ gồm khoảng trắng.',
  same_as_username: 'Mật khẩu không được trùng với tên đăng nhập.',
  same_as_current: 'Mật khẩu mới phải khác mật khẩu hiện tại.',
};

/** Why a lesson cannot be pinned, or why a pinned lesson can no longer take place. */
export const pinProblems: Record<string, string> = {
  class_not_in_session: 'Lớp không học buổi này.',
  already_pinned: 'Môn này của lớp đã được ghim ở đây.',
  class_busy: 'Lớp đã có tiết khác được ghim ở đây.',
  teacher_busy: 'Giáo viên đã có tiết ở lớp khác được ghim ở đây.',
  all_lessons_pinned: 'Số tiết ghim đã đủ hoặc vượt số tiết mỗi tuần của phân công.',
  daily_limit: 'Vượt số tiết tối đa mỗi ngày của phân công này.',
  unknown: 'Phòng không còn dùng.',
  unsuitable: 'Phòng không phù hợp với môn hoặc lớp này.',
  room_busy: 'Phòng đã có tiết khác được ghim ở đây.',
};

/** Used when a field has no message of its own for the code. */
const codeMessages: Record<string, string> = {
  required: 'Hãy nhập ô này.',
  length: 'Ô này không được để trống hoặc quá dài.',
  before_start: 'Giờ kết thúc phải sau giờ bắt đầu.',
  overlap: 'Giờ bị chồng với tiết trước đó.',
  unknown: 'Lựa chọn này không còn dùng được. Hãy tải lại trang.',
  count: 'Mỗi buổi có từ 1 đến 6 tiết.',
};

const fieldMessages: Record<string, Record<string, string>> = {
  username: {
    length: 'Tên đăng nhập cần có từ 3 đến 50 ký tự.',
    characters: 'Tên đăng nhập không được có khoảng trắng.',
    unknown: 'Không có tài khoản nào với tên đăng nhập này.',
    taken: 'Tài khoản này đã gắn với giáo viên khác.',
  },
  code: {
    length: 'Mã cần có từ 1 đến 20 ký tự.',
    characters: 'Mã không được có khoảng trắng.',
  },
  subjectId: {
    required: 'Hãy chọn môn dạy.',
    inactive: 'Môn này đã ngưng dùng.',
    not_assigned: 'Chưa lớp nào có phân công môn này.',
    has_assignments:
      'Giáo viên đang được phân công dạy môn hiện tại. Hãy ngưng các phân công đó trước khi đổi môn.',
  },
  classId: {
    required: 'Hãy chọn lớp.',
    unknown: 'Lớp này không còn dùng.',
    not_set_up: 'Lớp chưa được cài đặt cho học kỳ này. Hãy cài đặt ở mục Lớp.',
  },
  teacherId: {
    required: 'Hãy chọn giáo viên.',
    unknown: 'Giáo viên này đã ngưng dùng. Hãy chọn người khác.',
    no_homeroom_teacher: 'Lớp chưa có giáo viên chủ nhiệm. Hãy chọn người phụ trách.',
    other_subject: 'Giáo viên này dạy môn khác.',
    assignment_inactive: 'Không đổi được giáo viên của phân công đã ngưng.',
  },
  lessonsPerWeek: { required: 'Hãy nhập số tiết.', range: 'Hãy nhập số từ 1 đến 84.' },
  doublePeriodCount: {
    range: 'Hãy nhập số từ 1 trở lên, hoặc để trống.',
    too_many: 'Mỗi cặp dùng 2 tiết, nên số cặp này vượt số tiết mỗi tuần.',
  },
  maxLessonsPerDay: {
    range: 'Hãy nhập số từ 1 đến 12, hoặc để trống.',
    too_few_for_double_period: 'Có tiết đôi thì cần cho phép ít nhất 2 tiết mỗi ngày.',
  },
  teachingAssignmentId: { required: 'Hãy chọn lớp và môn.' },
  timeSlotId: { ...pinProblems, required: 'Hãy chọn tiết.', unknown: codeMessages['unknown'] },
  roomId: pinProblems,
  weight: { range: 'Hãy nhập số từ 1 đến 100.' },
  'parameters.slots': { required: 'Hãy chọn ít nhất một tiết.' },
  'parameters.subjectSlots': { required: 'Hãy chọn ít nhất một tiết cho một môn.' },
  'parameters.subjectIds': { required: 'Hãy chọn ít nhất một môn.' },
  'parameters.maxLessonsPerDay': { range: 'Hãy nhập số từ 1 đến 12.' },
  roomTypeId: { required: 'Hãy chọn loại phòng.' },
  homeroomTeacherId: { taken: 'Giáo viên này đang chủ nhiệm lớp khác.' },
  displayName: { length: 'Hãy nhập họ tên, tối đa 100 ký tự.' },
  roles: { required: 'Hãy chọn ít nhất một vai trò.' },
  password: passwordMessages,
  newPassword: passwordMessages,
  startDate: {
    required: 'Hãy chọn ngày bắt đầu.',
    semester_outside: 'Có học kỳ bắt đầu trước ngày này.',
    outside_school_year: 'Học kỳ phải nằm trong thời gian của năm học.',
    overlaps_semester: 'Thời gian bị trùng với học kỳ khác của năm học.',
  },
  endDate: {
    required: 'Hãy chọn ngày kết thúc dự kiến. Bạn có thể sửa lại sau.',
    before_start: 'Ngày kết thúc phải sau ngày bắt đầu.',
    semester_outside: 'Có học kỳ kết thúc sau ngày này.',
    outside_school_year:
      'Học kỳ phải nằm trong thời gian của năm học. Hãy kéo dài năm học trước nếu cần.',
  },
};

// No answer at all, or a proxy that got no answer
const unreachable = [0, 502, 503, 504];

/** Turns the error codes of the API into text for the screen. */
export function describeError(error: unknown): ApiError {
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  const body = error instanceof HttpErrorResponse ? (error.error as Partial<Problem> | null) : null;
  const code = body?.code ?? '';
  const fields = Object.entries(body?.errors ?? {}).map(([field, codes]) => [
    field,
    fieldMessages[field]?.[codes[0]] ?? codeMessages[codes[0]] ?? 'Giá trị không hợp lệ.',
  ]);
  return {
    code,
    message:
      messages[code] ??
      (unreachable.includes(status)
        ? 'Không kết nối được với SmartTimetable. Hãy thử lại sau ít phút.'
        : 'Có lỗi xảy ra. Hãy thử lại.'),
    fields: Object.fromEntries(fields) as Record<string, string>,
  };
}

interface Problem {
  code: string;
  errors: Record<string, string[]>;
}
