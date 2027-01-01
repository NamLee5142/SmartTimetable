/** Finds "Nguyễn Đức" when a person types "nguyen duc", or only a part of it. */
export function contains(text: string, search: string): boolean {
  return simplify(text).includes(simplify(search.trim()));
}

function simplify(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().replaceAll('đ', 'd');
}
