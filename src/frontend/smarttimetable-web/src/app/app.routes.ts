import { Routes } from '@angular/router';
import { allowDuring, confirmLeaving, requirePermission } from './core/session.guard';
import { ChangePassword } from './features/auth/change-password';
import { Login } from './features/auth/login';
import { Setup } from './features/auth/setup';
import { Home } from './features/home/home';
import { NotFound } from './layout/not-found';
import { Shell } from './layout/shell';
import { Unavailable } from './layout/unavailable';

export const routes: Routes = [
  {
    path: 'setup',
    title: 'Thiết lập lần đầu | SmartTimetable',
    component: Setup,
    canActivate: [allowDuring('setup')],
  },
  {
    path: 'login',
    title: 'Đăng nhập | SmartTimetable',
    component: Login,
    canActivate: [allowDuring('signed-out')],
  },
  {
    path: 'change-password',
    title: 'Đổi mật khẩu | SmartTimetable',
    component: ChangePassword,
    canActivate: [allowDuring('password-change', 'ready')],
  },
  {
    path: 'unavailable',
    title: 'Không kết nối được | SmartTimetable',
    component: Unavailable,
  },
  {
    path: '',
    component: Shell,
    canActivate: [allowDuring('ready')],
    children: [
      { path: '', pathMatch: 'full', title: 'Trang chủ | SmartTimetable', component: Home },
      {
        path: 'school-years',
        title: 'Năm học | SmartTimetable',
        canActivate: [requirePermission('academic.read')],
        loadComponent: async () =>
          (await import('./features/school-calendar/school-years')).SchoolYears,
      },
      {
        path: 'school-years/:id',
        title: 'Năm học | SmartTimetable',
        canActivate: [requirePermission('academic.read')],
        loadComponent: async () =>
          (await import('./features/school-calendar/school-year-page')).SchoolYearPage,
      },
      {
        path: 'semesters/:id',
        title: 'Học kỳ | SmartTimetable',
        canActivate: [requirePermission('academic.read')],
        canDeactivate: [confirmLeaving],
        loadComponent: async () =>
          (await import('./features/school-calendar/semester-page')).SemesterPage,
      },
      { path: '**', title: 'Không tìm thấy trang | SmartTimetable', component: NotFound },
    ],
  },
];
