import { Component, computed, inject } from '@angular/core';
import { describeRoles } from '../../core/roles';
import { Session } from '../../core/session';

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
  protected readonly roles = computed(() => describeRoles(this.session.user()?.roles ?? []));
}
