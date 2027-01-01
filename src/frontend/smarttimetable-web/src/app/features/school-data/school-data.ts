import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Tabs } from '../../shared/tabs';

/** The frame around the lists of school data. */
@Component({
  imports: [RouterOutlet, Tabs],
  selector: 'app-school-data',
  template: `
    <app-tabs label="Dữ liệu trường" [tabs]="tabs" />
    <router-outlet />
  `,
})
export class SchoolData {
  protected readonly tabs = [
    { path: '/school-data/subjects', label: 'Môn học' },
    { path: '/school-data/rooms', label: 'Phòng' },
    { path: '/school-data/teachers', label: 'Giáo viên' },
    { path: '/school-data/classes', label: 'Lớp' },
  ];
}
