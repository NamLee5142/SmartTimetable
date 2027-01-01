export interface RuleText {
  code: string;
  name: string;
  /** What the person should know before using the rule. */
  detail: string;
}

/** The rules a school sets up itself, by code. */
export const schoolRuleTexts: Record<string, Omit<RuleText, 'code'>> = {
  S01: {
    name: 'Toàn trường nghỉ ở các tiết đã chọn',
    detail: 'Không lớp nào học ở những tiết này, ví dụ để họp hội đồng.',
  },
  S02: {
    name: 'Môn không học ở các tiết đã chọn',
    detail: 'Ví dụ: Thể dục không học tiết 5 buổi sáng.',
  },
  S03: {
    name: 'Ưu tiên môn vào các tiết đã chọn',
    detail: 'Ví dụ: Toán nên học ở các tiết đầu buổi.',
  },
  S04: {
    name: 'Giới hạn số tiết dạy mỗi ngày của giáo viên',
    detail: 'Áp dụng cho mọi giáo viên.',
  },
  S05: {
    name: 'Trải đều các tiết của một môn ra nhiều ngày',
    detail: 'Tránh dồn các tiết của môn đã chọn vào một vài ngày.',
  },
  S06: {
    name: 'Hạn chế tiết trống của giáo viên',
    detail: 'Giảm thời gian chờ giữa các tiết dạy trong một buổi.',
  },
};

/** Rules that always apply. Nobody can switch them off. */
export const fixedRuleTexts: readonly RuleText[] = [
  {
    code: 'H01',
    name: 'Giáo viên không có hai tiết cùng lúc',
    detail: 'Tính cả Chào cờ, Sinh hoạt lớp và hoạt động khác.',
  },
  { code: 'H02', name: 'Lớp không có hai tiết cùng lúc', detail: '' },
  { code: 'H03', name: 'Phòng không có hai tiết cùng lúc', detail: '' },
  {
    code: 'H04',
    name: 'Chỉ xếp vào các tiết trường đã cấu hình',
    detail: 'Theo mục Khung tiết học.',
  },
  {
    code: 'H05',
    name: 'Lớp chỉ học trong các buổi được phép',
    detail: 'Theo cài đặt ở mục Lớp.',
  },
  {
    code: 'H06',
    name: 'Tiết đã ghim giữ nguyên chỗ',
    detail: 'Muốn chuyển thì bỏ ghim trước, ở mục Ghim tiết.',
  },
  {
    code: 'H07',
    name: 'Đúng lớp, đúng giáo viên và đúng môn đã phân công',
    detail: 'Giáo viên chỉ dạy môn văn hóa của mình. Hoạt động thì ai cũng phụ trách được.',
  },
  {
    code: 'H08',
    name: 'Phòng phù hợp với tiết học',
    detail:
      'Lớp có phòng cố định thì học ở phòng đó, trừ tiết cần phòng chức năng hoặc không cần phòng.',
  },
  { code: 'H09', name: 'Xếp đủ số tiết mỗi tuần của từng phân công', detail: '' },
  {
    code: 'H10',
    name: 'Lớp không có tiết trống giữa buổi',
    detail: 'Buổi học không bắt buộc bắt đầu từ tiết 1.',
  },
  {
    code: 'H11',
    name: 'Đủ số cặp tiết đôi',
    detail: 'Chỉ áp dụng cho phân công có nhập số cặp tiết đôi.',
  },
  {
    code: 'H12',
    name: 'Không vượt số tiết tối đa mỗi ngày của môn',
    detail: 'Chỉ áp dụng cho phân công có nhập số tiết tối đa mỗi ngày.',
  },
];
