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
};

const passwordMessages: Record<string, string> = {
  length: 'Mật khẩu cần có từ 8 đến 128 ký tự.',
  blank: 'Mật khẩu không được chỉ gồm khoảng trắng.',
  same_as_username: 'Mật khẩu không được trùng với tên đăng nhập.',
  same_as_current: 'Mật khẩu mới phải khác mật khẩu hiện tại.',
};

const fieldMessages: Record<string, Record<string, string>> = {
  username: {
    length: 'Tên đăng nhập cần có từ 3 đến 50 ký tự.',
    characters: 'Tên đăng nhập không được có khoảng trắng.',
  },
  displayName: { length: 'Hãy nhập họ tên, tối đa 100 ký tự.' },
  password: passwordMessages,
  newPassword: passwordMessages,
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
    fieldMessages[field]?.[codes[0]] ?? 'Giá trị không hợp lệ.',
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
