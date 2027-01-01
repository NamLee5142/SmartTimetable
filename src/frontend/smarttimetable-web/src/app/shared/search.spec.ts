import { contains } from './search';

describe('contains', () => {
  it('ignores accents and capital letters', () => {
    expect(contains('Nguyễn Đức Ánh', 'duc anh')).toBe(true);
    expect(contains('Nguyễn Đức Ánh', ' ĐỨC ')).toBe(true);
    expect(contains('Nguyen Duc Anh', 'Đức')).toBe(true);
    expect(contains('Nguyễn Đức Ánh', 'binh')).toBe(false);
  });

  it('finds everything without a search text', () => {
    expect(contains('Toán', '')).toBe(true);
  });
});
