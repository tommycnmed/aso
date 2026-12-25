import { defaultFormat, displayText, formatValue, percentChange } from './format';

const n = (s: string) => s.replace(/[\u00a0\u202f]/g, ' ');

describe('formatValue', () => {
  it('money VND đầy đủ và thu gọn', () => {
    expect(n(formatValue(15200000, 'money:VND'))).toBe('15.200.000 ₫');
    expect(n(formatValue(1_250_000_000, 'money:VND:compact'))).toBe('1,3 tỷ ₫');
    expect(n(formatValue(350_000_000, 'money:VND:compact'))).toBe('350 tr ₫');
    expect(n(formatValue(12_500, 'money:VND:compact'))).toBe('12,5 N ₫');
  });

  it('number theo số chữ số và compact', () => {
    expect(formatValue(1234.567, 'number:2')).toBe('1.234,57');
    expect(formatValue(1234.567, 'number:0')).toBe('1.235');
    expect(formatValue(2_400_000, 'number:compact')).toBe('2,4 tr');
  });

  it('percent nhận tỷ lệ', () => {
    expect(n(formatValue(0.125, 'percent:1'))).toMatch(/^12,5 ?%$/);
    expect(n(formatValue(0.5, 'percent:0'))).toMatch(/^50 ?%$/);
  });

  it('ngày theo giờ Việt Nam, không lệch múi giờ', () => {
    expect(formatValue('2026-10-01', 'date')).toBe('01/10/2026');
    expect(formatValue('2026-09-30T17:30:00Z', 'date')).toBe('01/10/2026');
    expect(formatValue('2026-10-01', 'month')).toBe('10/2026');
  });

  it('suy ra format theo kiểu cột khi không có format', () => {
    expect(defaultFormat('money')).toBe('money:VND');
    expect(n(formatValue(1000, null, 'money'))).toBe('1.000 ₫');
    expect(formatValue(true, null, 'boolean')).toBe('Có');
    expect(formatValue(null, 'money')).toBe('');
  });

  it('kiểu Lark: person / option / mảng', () => {
    expect(displayText({ id: 'ou_1', name: 'Vy Thế' })).toBe('Vy Thế');
    expect(formatValue([{ name: 'A' }, { name: 'B' }], null, 'array')).toBe('A, B');
    expect(formatValue(['TikTok', 'Shopee'], null, 'array')).toBe('TikTok, Shopee');
  });

  it('giá trị không phải số giữ nguyên', () => {
    expect(formatValue('chưa chốt', 'money')).toBe('chưa chốt');
  });

  it('percentChange', () => {
    expect(percentChange(120, 100)).toBeCloseTo(0.2);
    expect(percentChange(80, 100)).toBeCloseTo(-0.2);
    expect(percentChange(5, 0)).toBeNull();
    expect(percentChange(5, null)).toBeNull();
  });
});
