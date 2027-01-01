/** The roles of a person, by code. */
export const roleNames: Record<string, string> = {
  TEACHER: 'Giáo viên',
  ACADEMIC_MANAGER: 'Giáo vụ',
  PRINCIPAL: 'Hiệu trưởng',
  SYSTEM_ADMIN: 'Quản trị viên',
};

export function describeRoles(roles: readonly string[]): string {
  return roles.map((role) => roleNames[role] ?? role).join(', ');
}
