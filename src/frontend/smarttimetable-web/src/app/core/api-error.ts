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
};

const passwordMessages: Record<string, string> = {
  length: 'Mật khẩu cần có từ 8 đến 128 ký tự.',
  blank: 'Mật khẩu không được chỉ gồm khoảng trắng.',
  same_as_username: 'Mật khẩu không được trùng với tên đăng nhập.',
  same_as_current: 'Mật khẩu mới phải khác mật khẩu hiện tại.',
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
    has_assignments:
      'Giáo viên đang được phân công dạy môn hiện tại. Hãy ngưng các phân công đó trước khi đổi môn.',
  },
  roomTypeId: { required: 'Hãy chọn loại phòng.' },
  homeroomTeacherId: { taken: 'Giáo viên này đang chủ nhiệm lớp khác.' },
  displayName: { length: 'Hãy nhập họ tên, tối đa 100 ký tự.' },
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
