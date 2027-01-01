import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Tabs } from '../../shared/tabs';
import { Semester } from './school-calendar.api';

/** The title of a page about one semester, with links to the other pages of the semester. */
@Component({
  imports: [RouterLink, Tabs],
  selector: 'app-semester-header',
  template: `
    <p><a [routerLink]="['/school-years', semester().schoolYearId]">← Quay lại năm học</a></p>
    <h1>{{ title() ? title() + ', ' + semester().name : semester().name }}</h1>
    <app-tabs label="Học kỳ" [tabs]="tabs()" />
  `,
})
export class SemesterHeader {
  readonly semester = input.required<Semester>();
  readonly title = input('');

  protected readonly tabs = computed(() => {
    const home = `/semesters/${this.semester().id}`;
    return [
      { path: home, label: 'Khung tiết học' },
      { path: `${home}/classes`, label: 'Lớp' },
      { path: `${home}/assignments`, label: 'Phân công' },
      { path: `${home}/pinned-lessons`, label: 'Ghim tiết' },
      { path: `${home}/rules`, label: 'Quy tắc' },
    ];
  });
}
