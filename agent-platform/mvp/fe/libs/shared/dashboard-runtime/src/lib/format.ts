const LOCALE = 'vi-VN';
const TIME_ZONE = 'Asia/Ho_Chi_Minh';

const numberCache = new Map<string, Intl.NumberFormat>();

function nf(key: string, options: Intl.NumberFormatOptions): Intl.NumberFormat {
  let f = numberCache.get(key);
  if (!f) {
    f = new Intl.NumberFormat(LOCALE, options);
    numberCache.set(key, f);
  }
  return f;
}

function compactVi(value: number): string {
  const abs = Math.abs(value);
  const units: [number, string][] = [[1e9, ' tỷ'], [1e6, ' tr'], [1e3, ' N']];
  for (const [size, suffix] of units) {
    if (abs >= size) {
      const scaled = value / size;
      return nf(`c${abs / size >= 100 ? 0 : 1}`, { maximumFractionDigits: abs / size >= 100 ? 0 : 1 }).format(scaled) + suffix;
    }
  }
  return nf('c0', { maximumFractionDigits: 0 }).format(value);
}

function toNumber(value: unknown): number | null {
  if (typeof value === 'number') return Number.isFinite(value) ? value : null;
  if (typeof value === 'string' && value.trim() !== '' && !Number.isNaN(Number(value))) return Number(value);
  return null;
}

function toDate(value: unknown): Date | null {
  if (value instanceof Date) return value;
  if (typeof value === 'string' || typeof value === 'number') {
    const d = typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value) ? new Date(`${value}T00:00:00+07:00`) : new Date(value);
    return Number.isNaN(d.getTime()) ? null : d;
  }
  return null;
}

export function defaultFormat(type: string | null | undefined): string {
  switch (type) {
    case 'money': return 'money:VND';
    case 'percent': return 'percent:1';
    case 'integer': return 'number:0';
    case 'decimal': return 'number:2';
    case 'date': return 'date';
    case 'datetime': return 'datetime';
    default: return 'text';
  }
}

export function formatValue(value: unknown, format?: string | null, type?: string | null): string {
  if (value === null || value === undefined || value === '') return '';
  const [kind, arg, style] = (format || defaultFormat(type)).split(':');

  switch (kind) {
    case 'money': {
      const n = toNumber(value);
      if (n === null) return String(value);
      const currency = (arg || 'VND').toUpperCase();
      if (style === 'compact') return currency === 'VND' ? `${compactVi(n)} ₫` : nf(`m${currency}c`, { style: 'currency', currency, notation: 'compact' }).format(n);
      return nf(`m${currency}`, { style: 'currency', currency, maximumFractionDigits: currency === 'VND' ? 0 : 2 }).format(n);
    }
    case 'number': {
      const n = toNumber(value);
      if (n === null) return String(value);
      if (arg === 'compact') return compactVi(n);
      const digits = arg === undefined ? 2 : Math.min(Math.max(Number(arg) || 0, 0), 6);
      return nf(`n${digits}`, { maximumFractionDigits: digits, minimumFractionDigits: 0 }).format(n);
    }
    case 'percent': {
      const n = toNumber(value);
      if (n === null) return String(value);
      const digits = arg === undefined ? 1 : Math.min(Math.max(Number(arg) || 0, 0), 4);
      return nf(`p${digits}`, { style: 'percent', maximumFractionDigits: digits }).format(n);
    }
    case 'date':
    case 'datetime':
    case 'month':
    case 'year': {
      const d = toDate(value);
      if (!d) return String(value);
      const parts = Object.fromEntries(
        new Intl.DateTimeFormat(LOCALE, { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', hourCycle: 'h23', timeZone: TIME_ZONE })
          .formatToParts(d)
          .map((p) => [p.type, p.value]),
      );
      const date = `${parts['day']}/${parts['month']}/${parts['year']}`;
      if (kind === 'datetime') return `${date} ${parts['hour']}:${parts['minute']}`;
      if (kind === 'month') return `${parts['month']}/${parts['year']}`;
      if (kind === 'year') return parts['year'];
      return date;
    }
    default:
      if (typeof value === 'boolean') return value ? 'Có' : 'Không';
      if (Array.isArray(value)) return value.map((v) => displayText(v)).join(', ');
      return displayText(value);
  }
}

export function displayText(value: unknown): string {
  if (value === null || value === undefined) return '';
  if (typeof value === 'object' && !Array.isArray(value)) {
    const o = value as Record<string, unknown>;
    const text = o['name'] ?? o['text'] ?? o['label'] ?? o['title'];
    if (typeof text === 'string') return text;
    return JSON.stringify(value);
  }
  return String(value);
}

export function percentChange(current: unknown, previous: unknown): number | null {
  const c = toNumber(current);
  const p = toNumber(previous);
  if (c === null || p === null || p === 0) return null;
  return (c - p) / Math.abs(p);
}
