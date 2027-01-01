import { AppHarness, manager } from '../../../../testing/app-harness';
import { describeSlots, parseSlot, slotKey } from '../school-calendar/week';
import { fixedRuleTexts } from './rule-texts';
import { SchoolRule } from './teaching-plan.api';
import { semester, subjects } from './teaching-plan.fixtures';

const unused = (
  code: string,
  parameterKind: SchoolRule['parameterKind'],
  allowedTypes: SchoolRule['allowedTypes'],
): SchoolRule => ({
  code,
  parameterKind,
  allowedTypes,
  type: null,
  weight: null,
  isActive: false,
  parameters: null,
  version: 0,
});
const rules: SchoolRule[] = [
  unused('S01', 'SLOTS', ['HARD']),
  unused('S02', 'SUBJECT_SLOTS', ['HARD', 'SOFT']),
  unused('S03', 'SUBJECT_SLOTS', ['SOFT']),
  unused('S04', 'MAX_LESSONS_PER_DAY', ['HARD', 'SOFT']),
  unused('S05', 'SUBJECT_IDS', ['SOFT']),
  unused('S06', 'NONE', ['SOFT']),
];

describe('Rules', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => app.api.verify());

  async function answerAll(list: SchoolRule[]): Promise<void> {
    await app.answer('/api/semesters/7', semester);
    await app.answer('/api/subjects', subjects);
    await app.answer('/api/semesters/7/school-rules', list);
  }

  async function open(...changed: SchoolRule[]): Promise<void> {
    await app.openAs(manager, '/semesters/7/rules');
    await answerAll(rules.map((rule) => changed.find(({ code }) => code === rule.code) ?? rule));
    await app.shows('Quy tắc xếp lịch, Học kỳ I');
  }

  const box = (label: string) =>
    app.page.querySelector<HTMLInputElement>(`dialog input[aria-label="${label}"]`)!;
  const submit = () =>
    app.page
      .querySelector('dialog form')!
      .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
  const save = async (code: string) => {
    submit();
    const body = await app.answer(`/api/semesters/7/school-rules/${code}`, null, 204, 'PUT');
    await answerAll(rules);
    await app.shows(`Đã lưu quy tắc ${code}.`);
    return body;
  };

  it('shows the rules of the school and, without buttons, those that always apply', async () => {
    await open(
      {
        ...rules[1],
        type: 'SOFT',
        weight: 70,
        isActive: true,
        version: 1,
        parameters: {
          subjectSlots: [
            {
              subjectId: 1,
              slots: [
                { dayOfWeek: 1, session: 'MORNING', period: 1 },
                { dayOfWeek: 1, session: 'MORNING', period: 2 },
              ],
            },
          ],
        },
      },
      {
        ...rules[3],
        type: 'HARD',
        isActive: true,
        version: 1,
        parameters: { maxLessonsPerDay: 5 },
      },
    );

    await app.shows('Ưu tiên, mức 70');
    await app.shows('Toán: Thứ Hai sáng, tiết 1, 2');
    await app.shows('Bắt buộc');
    await app.shows('Tối đa 5 tiết mỗi ngày');
    expect(fixedRuleTexts.map(({ code }) => code)).toEqual(
      Array.from({ length: 12 }, (_, index) => `H${String(index + 1).padStart(2, '0')}`),
    );
    const fixed = app.page.querySelectorAll('table')[1];
    expect(fixed.querySelectorAll('tbody tr').length).toBe(12);
    expect(fixed.querySelector('button, input')).toBeNull();
  });

  it('keeps periods free for the whole school', async () => {
    await open();
    app.press('Cài đặt quy tắc S01');
    // Always mandatory, so there is neither a choice nor a weight
    expect(app.field('type')).toBeNull();
    expect(app.field('weight')).toBeNull();
    submit();
    await app.problem('/api/semesters/7/school-rules/S01', 400, 'validation_failed', {
      'parameters.slots': ['required'],
    });
    await app.shows('Hãy chọn ít nhất một tiết.');

    expect(box('Thứ Ba chiều, tiết 2')).toBeNull();
    box('Thứ Ba chiều, tiết 1').click();
    expect(await save('S01')).toEqual({
      type: 'HARD',
      weight: null,
      isActive: true,
      parameters: { slots: [{ dayOfWeek: 2, session: 'AFTERNOON', period: 1 }] },
      version: 0,
    });
  });

  it('sets periods for several subjects', async () => {
    await open();
    app.press('Cài đặt quy tắc S03');
    box('Thứ Hai sáng, tiết 1').click();
    await app.shows('Toán (1 tiết)');
    const subject = app.field<HTMLSelectElement>('gridSubject');
    subject.value = '3';
    subject.dispatchEvent(new Event('change'));
    await app.until(() => expect(box('Thứ Hai sáng, tiết 1').checked).toBe(false));
    box('Thứ Hai sáng, tiết 2').click();

    expect(await save('S03')).toMatchObject({
      type: 'SOFT',
      weight: 50,
      parameters: {
        subjectSlots: [
          { subjectId: 1, slots: [{ dayOfWeek: 1, session: 'MORNING', period: 1 }] },
          { subjectId: 3, slots: [{ dayOfWeek: 1, session: 'MORNING', period: 2 }] },
        ],
      },
    });
  });

  it('sends a weight only for wishes', async () => {
    await open();
    app.press('Cài đặt quy tắc S04');
    expect(app.field('weight')).toBeNull();
    const type = app.field<HTMLSelectElement>('type');
    type.value = 'SOFT';
    type.dispatchEvent(new Event('change'));
    await app.until(() => expect(app.field('weight').value).toBe('50'));
    type.value = 'HARD';
    type.dispatchEvent(new Event('change'));
    app.field('maxLessonsPerDay').value = '5';
    app.field('maxLessonsPerDay').dispatchEvent(new Event('input'));

    expect(await save('S04')).toEqual({
      type: 'HARD',
      weight: null,
      isActive: true,
      parameters: { maxLessonsPerDay: 5 },
      version: 0,
    });
  });

  it('spreads the chosen subjects, and switches a rule off', async () => {
    await open({
      ...rules[4],
      type: 'SOFT',
      weight: 30,
      isActive: true,
      parameters: { subjectIds: [1] },
      version: 3,
    });
    app.press('Cài đặt quy tắc S05');
    const boxes = app.page.querySelectorAll<HTMLInputElement>('dialog input[type="checkbox"]');
    expect([...boxes].map((item) => item.checked)).toEqual([true, true, false, false]);
    boxes[0].click();
    boxes[3].click();

    expect(await save('S05')).toEqual({
      type: 'SOFT',
      weight: 30,
      isActive: false,
      parameters: { subjectIds: [1, 3] },
      version: 3,
    });
  });

  it('leaves out periods that the semester no longer has', async () => {
    await open({
      ...rules[0],
      type: 'HARD',
      isActive: true,
      version: 1,
      parameters: {
        slots: [
          { dayOfWeek: 1, session: 'MORNING', period: 1 },
          { dayOfWeek: 1, session: 'MORNING', period: 5 },
        ],
      },
    });
    app.press('Cài đặt quy tắc S01');
    await app.shows('Một số tiết của quy tắc không còn trong khung tiết học.');

    expect(await save('S01')).toMatchObject({
      parameters: { slots: [{ dayOfWeek: 1, session: 'MORNING', period: 1 }] },
    });
  });

  it('describes and restores periods', () => {
    const slot = { dayOfWeek: 7, session: 'AFTERNOON', period: 3 } as const;
    expect(parseSlot(slotKey(slot))).toEqual(slot);
    expect(describeSlots([slot, { ...slot, dayOfWeek: 1 }])).toBe(
      'Chủ nhật chiều, tiết 3; Thứ Hai chiều, tiết 3',
    );
  });
});
