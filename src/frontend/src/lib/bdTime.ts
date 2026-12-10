/**
 * Every date and time on screen is Bangladesh time (Asia/Dhaka, UTC+6), whatever timezone the
 * cashier's computer is set to. The browser's own locale is deliberately never used.
 */
const TIME_ZONE = 'Asia/Dhaka';

const dateTimeFormat = new Intl.DateTimeFormat('en-GB', {
  timeZone: TIME_ZONE,
  year: 'numeric',
  month: 'short',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hour12: true,
});

const dateFormat = new Intl.DateTimeFormat('en-CA', {
  timeZone: TIME_ZONE,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
});

/** "10 Dec 2026, 11:16 pm" in Bangladesh time. */
export function formatBdDateTime(iso: string | null | undefined): string {
  if (!iso) return '-';
  const value = new Date(iso);
  if (Number.isNaN(value.getTime())) return '-';
  return `${dateTimeFormat.format(value)} BST`;
}

/** "2026-12-10" in Bangladesh time. */
export function formatBdDate(iso: string | null | undefined): string {
  if (!iso) return '-';
  const value = new Date(iso);
  if (Number.isNaN(value.getTime())) return '-';
  return dateFormat.format(value);
}

/** Today's date in Bangladesh, as YYYY-MM-DD. */
export function todayInBd(): string {
  return dateFormat.format(new Date());
}

/** Now in Bangladesh, shaped for a datetime-local input (YYYY-MM-DDTHH:mm). */
export function nowForBdInput(): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: TIME_ZONE,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).formatToParts(new Date());

  const get = (type: string) => parts.find((p) => p.type === type)?.value ?? '00';
  const hour = get('hour') === '24' ? '00' : get('hour');

  return `${get('year')}-${get('month')}-${get('day')}T${hour}:${get('minute')}`;
}

/**
 * A datetime-local input holds a wall-clock reading with no timezone. The cashier is typing
 * Bangladesh time, so it is converted to the matching UTC instant by subtracting the +06:00
 * offset -- never by letting the browser apply its own local offset.
 */
export function bdInputToUtcIso(value: string): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(value);

  if (!match) {
    throw new Error('Please enter a valid date and time.');
  }

  const [, year, month, day, hour, minute] = match.map(Number) as unknown as number[];
  const asUtc = Date.UTC(year, month - 1, day, hour, minute);

  return new Date(asUtc - 6 * 60 * 60 * 1000).toISOString();
}

/** Whole taka, grouped: 29750 -> "৳29,750". */
export function formatTaka(amount: number): string {
  return `৳${amount.toLocaleString('en-US')}`;
}
