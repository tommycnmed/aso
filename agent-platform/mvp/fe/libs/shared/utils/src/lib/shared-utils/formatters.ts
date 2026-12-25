const VND_COMPACT_UNITS = [
  { threshold: 1_000_000_000_000, unit: 'nghìn tỷ', divisor: 1_000_000_000_000 },
  { threshold: 1_000_000_000, unit: 'tỷ', divisor: 1_000_000_000 },
  { threshold: 1_000_000, unit: 'triệu', divisor: 1_000_000 },
  { threshold: 1_000, unit: 'nghìn', divisor: 1_000 },
];

export function formatCurrencyVnd(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '-';
  const abs = Math.abs(value);
  const sign = value < 0 ? '-' : '';
  const unit = VND_COMPACT_UNITS.find((u) => abs >= u.threshold);
  if (!unit) return `${sign}${Math.round(abs).toLocaleString('vi-VN')} ₫`;
  const scaled = abs / unit.divisor;
  const formatted = scaled.toLocaleString('vi-VN', { maximumFractionDigits: 2 });
  return `${sign}${formatted} ${unit.unit}`;
}

export function formatNumber(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '-';
  return value.toLocaleString('vi-VN', { maximumFractionDigits: 2 });
}

export function formatPercent(value: number | null | undefined, digits = 1): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '-';
  return `${(value * 100).toLocaleString('vi-VN', { maximumFractionDigits: digits })}%`;
}

export function formatDate(value: string | Date | null | undefined): string {
  if (!value) return '-';
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return String(value);
  return d.toLocaleDateString('vi-VN');
}

export function formatDateTime(value: string | Date | null | undefined): string {
  if (!value) return '-';
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return String(value);
  return d.toLocaleString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export function formatChange(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '-';
  return value > 0 ? `+${value}` : `${value}`;
}
