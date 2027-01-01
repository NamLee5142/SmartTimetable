/** A moment in the time of this computer, for example "07:05 31/01/2027". */
export function formatDateTime(moment: string): string {
  const date = new Date(moment);
  const pad = (value: number) => String(value).padStart(2, '0');
  const time = `${pad(date.getHours())}:${pad(date.getMinutes())}`;
  return `${time} ${pad(date.getDate())}/${pad(date.getMonth() + 1)}/${date.getFullYear()}`;
}

/** The moment a day begins on this computer. The day is typed as YYYY-MM-DD. */
export function startOfDay(day: string, daysLater = 0): string {
  const [year, month, date] = day.split('-').map(Number);
  return new Date(year, month - 1, date + daysLater).toISOString();
}
