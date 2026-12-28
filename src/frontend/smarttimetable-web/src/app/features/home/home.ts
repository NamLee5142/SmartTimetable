import { Component, computed, inject } from '@angular/core';
import { Session } from '../../core/session';

const roleNames: Record<string, string> = {
  TEACHER: 'Giáo viên',
  ACADEMIC_MANAGER: 'Giáo vụ',
  PRINCIPAL: 'Hiệu trưởng',
  SYSTEM_ADMIN: 'Quản trị viên',
};

@Component({
  selector: 'app-home',
  template: `
    <h1>Xin chào, {{ session.user()?.displayName }}</h1>
    <p>Vai trò: {{ roles() }}</p>
    <p>Menu chỉ hiện những phần bạn có quyền dùng. Các phần ghi “Sắp có” đang được xây dựng.</p>
  `,
})
export class Home {
  protected readonly session = inject(Session);
  protected readonly roles = computed(() =>
    this.session
      .user()
      ?.roles.map((role) => roleNames[role] ?? role)
      .join(', '),
  );
}
