import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  imports: [RouterLink],
  selector: 'app-not-found',
  template: `
    <h1>Không tìm thấy trang</h1>
    <p>Địa chỉ này không tồn tại hoặc đã thay đổi.</p>
    <a routerLink="/">Về trang chủ</a>
  `,
})
export class NotFound {}
