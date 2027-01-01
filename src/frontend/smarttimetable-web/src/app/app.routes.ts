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
      {
        path: 'semesters/:id/classes',
        title: 'Cài đặt lớp | SmartTimetable',
        canActivate: [requirePermission('academic.read')],
        loadComponent: async () =>
          (await import('./features/school-data/class-settings')).ClassSettingsPage,
      },
      {
        path: 'semesters/:id/assignments',
        title: 'Phân công giảng dạy | SmartTimetable',
        canActivate: [requirePermission('academic.read')],
        loadComponent: async () =>
          (await import('./features/teaching-plan/assignments')).Assignments,
      },
      {
        path: 'semesters/:id/pinned-lessons',
        title: 'Ghim tiết cố định | SmartTimetable',
        canActivate: [requirePermission('academic.read')],
        loadComponent: async () =>
          (await import('./features/teaching-plan/pinned-lessons')).PinnedLessons,
      },
      {
        path: 'semesters/:id/rules',
        title: 'Quy tắc xếp lịch | SmartTimetable',
        canActivate: [requirePermission('academic.read')],
        loadComponent: async () => (await import('./features/teaching-plan/rules')).Rules,
      },
      {
        path: 'school-data',
        canActivate: [requirePermission('academic.read')],
        loadComponent: async () => (await import('./features/school-data/school-data')).SchoolData,
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'subjects' },
          {
            path: 'subjects',
            title: 'Môn học | SmartTimetable',
            loadComponent: async () => (await import('./features/school-data/subjects')).Subjects,
          },
          {
            path: 'rooms',
            title: 'Phòng | SmartTimetable',
            loadComponent: async () => (await import('./features/school-data/rooms')).Rooms,
          },
          {
            path: 'teachers',
            title: 'Giáo viên | SmartTimetable',
            loadComponent: async () => (await import('./features/school-data/teachers')).Teachers,
          },
          {
            path: 'classes',
            title: 'Lớp | SmartTimetable',
            loadComponent: async () => (await import('./features/school-data/classes')).Classes,
          },
        ],
      },
      {
        path: 'audit-logs',
        title: 'Nhật ký | SmartTimetable',
        canActivate: [requirePermission('audit.read')],
        loadComponent: async () => (await import('./features/administration/audit-log')).AuditLog,
      },
      {
        path: 'users',
        title: 'Tài khoản | SmartTimetable',
        canActivate: [requirePermission('users.read')],
        loadComponent: async () => (await import('./features/administration/accounts')).Accounts,
      },
      { path: '**', title: 'Không tìm thấy trang | SmartTimetable', component: NotFound },
    ],
  },
];
