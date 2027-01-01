export interface NavigationItem {
  label: string;
  /** Without a permission everybody who is signed in sees the item. */
  permission?: string;
  /** Missing while the page has not been built. */
  path?: string;
}

export const navigation: readonly NavigationItem[] = [
  { label: 'Trang chủ', path: '/' },
  { label: 'Năm học và tiết học', permission: 'academic.read', path: '/school-years' },
  { label: 'Dữ liệu trường', permission: 'academic.read', path: '/school-data' },
  { label: 'Xếp thời khóa biểu', permission: 'scheduling.read' },
  { label: 'Thời khóa biểu', permission: 'timetable.read_published' },
  { label: 'Yêu cầu của tôi', permission: 'teacher_requests.read_own' },
  { label: 'Yêu cầu giáo viên', permission: 'teacher_requests.read_all' },
  { label: 'Báo cáo', permission: 'reports.read' },
  { label: 'Nhật ký', permission: 'audit.read', path: '/audit-logs' },
  { label: 'Tài khoản', permission: 'users.read', path: '/users' },
  { label: 'Sao lưu', permission: 'backup.create' },
];
