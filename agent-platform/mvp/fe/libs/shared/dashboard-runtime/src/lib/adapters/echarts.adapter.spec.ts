import { tabularToEChartsOption } from './echarts.adapter';
import { TabularColumn, TabularResult } from '../models';

const col = (key: string, role: TabularColumn['role'], type = 'text'): TabularColumn => ({ key, label: key.toUpperCase(), role, type });

/* eslint-disable @typescript-eslint/no-explicit-any */
const series = (o: any) => o.series as any[];

describe('tabularToEChartsOption', () => {
  const byDay: TabularResult = {
    columns: [col('ngay', 'time', 'date'), col('doanh_thu', 'measure', 'money'), col('don', 'measure', 'integer')],
    rows: [['2026-10-01', 100, 2], ['2026-10-02', 150, 3]],
  };

  it('line: mỗi measure một series, trục X là ngày định dạng vi', () => {
    const o: any = tabularToEChartsOption('line', byDay, {});
    expect(o.xAxis.data).toEqual(['01/10/2026', '02/10/2026']);
    expect(series(o).map((s) => [s.type, s.name, s.data])).toEqual([
      ['line', 'DOANH_THU', [100, 150]],
      ['line', 'DON', [2, 3]],
    ]);
    expect(Array.isArray(o.yAxis)).toBe(false);
  });

  it('line có trục Y phụ cho measure thứ 2', () => {
    const o: any = tabularToEChartsOption('line', byDay, { secondaryAxis: true });
    expect(o.yAxis).toHaveLength(2);
    expect(series(o)[1].yAxisIndex).toBe(1);
    expect(series(o)[0].yAxisIndex).toBeUndefined();
  });

  it('area thêm areaStyle', () => {
    expect(series(tabularToEChartsOption('area', byDay, {}))[0].areaStyle).toBeDefined();
  });

  it('bar có breakdown: mỗi giá trị breakdown một series, ô thiếu = null, gồm cả nhóm "Khác"', () => {
    const r: TabularResult = {
      columns: [col('thang', 'time', 'date'), col('shop', 'dimension'), col('doanh_thu', 'measure', 'money')],
      rows: [['2026-09-01', 'A', 10], ['2026-09-01', 'Khác', 5], ['2026-10-01', 'A', 20], ['2026-10-01', 'B', 7]],
    };
    const o: any = tabularToEChartsOption('bar', r, { stack: 'stacked' });
    expect(series(o).map((s) => [s.name, s.data, s.stack])).toEqual([
      ['A', [10, 20], 'total'],
      ['Khác', [5, null], 'total'],
      ['B', [null, 7], 'total'],
    ]);
  });

  it('bar 100%: chuẩn hoá mỗi cột về 100', () => {
    const r: TabularResult = {
      columns: [col('kenh', 'dimension'), col('loai', 'dimension'), col('so', 'measure', 'integer')],
      rows: [['X', 'a', 1], ['X', 'b', 3]],
    };
    const o: any = tabularToEChartsOption('bar', r, { stack: 'percent' });
    expect(series(o).map((s) => s.data[0])).toEqual([25, 75]);
    expect(o.yAxis.max).toBe(100);
  });

  it('bar ngang đổi trục', () => {
    const o: any = tabularToEChartsOption('bar', byDay, { horizontal: true });
    expect(o.yAxis.type).toBe('category');
    expect(o.xAxis.type).toBe('value');
  });

  it('combo: measure đầu là cột, còn lại là đường trên trục phụ', () => {
    const o: any = tabularToEChartsOption('combo', byDay, {});
    expect(series(o).map((s) => [s.type, s.yAxisIndex])).toEqual([['bar', undefined], ['line', 1]]);
  });

  it('pie / donut / funnel', () => {
    const r: TabularResult = { columns: [col('kenh', 'dimension'), col('so', 'measure', 'integer')], rows: [['TikTok', 3], ['Shopee', 7]] };
    const pie: any = tabularToEChartsOption('pie', r, { donut: true });
    expect(series(pie)[0].data).toEqual([{ name: 'TikTok', value: 3 }, { name: 'Shopee', value: 7 }]);
    expect(series(pie)[0].radius).toEqual(['45%', '70%']);
    const funnel: any = tabularToEChartsOption('funnel', r, {});
    expect(series(funnel)[0].data.map((d: any) => d.name)).toEqual(['Shopee', 'TikTok']);
  });

  it('scatter / heatmap / treemap', () => {
    const sc: any = tabularToEChartsOption('scatter', {
      columns: [col('sp', 'dimension'), col('x', 'measure', 'integer'), col('y', 'measure', 'integer')],
      rows: [['A', 1, 2]],
    });
    expect(series(sc)[0].data[0]).toEqual({ name: 'A', value: [1, 2] });

    const hm: any = tabularToEChartsOption('heatmap', {
      columns: [col('thu', 'dimension'), col('gio', 'dimension'), col('so', 'measure', 'integer')],
      rows: [['T2', '9h', 5], ['T3', '9h', 8]],
    });
    expect(hm.xAxis.data).toEqual(['T2', 'T3']);
    expect(series(hm)[0].data).toEqual([[0, 0, 5], [1, 0, 8]]);
    expect(hm.visualMap.max).toBe(8);

    const tm: any = tabularToEChartsOption('treemap', {
      columns: [col('nganh', 'dimension'), col('sp', 'dimension'), col('so', 'measure', 'integer')],
      rows: [['Mỹ phẩm', 'Son', 3], ['Mỹ phẩm', 'Kem', 2], ['TPCN', 'Vitamin', 4]],
    });
    expect(series(tm)[0].data.map((d: any) => [d.name, d.value, d.children.length])).toEqual([['Mỹ phẩm', 5, 2], ['TPCN', 4, 1]]);
  });

  it('gauge tính % so với mục tiêu', () => {
    const o: any = tabularToEChartsOption('gauge', { columns: [col('dt', 'measure', 'money'), col('mt', 'measure', 'money')], rows: [[80, 100]] });
    expect(series(o)[0].data[0].value).toBe(80);
    const fixed: any = tabularToEChartsOption('gauge', { columns: [col('dt', 'measure', 'money')], rows: [[150]] }, { target: 100 });
    expect(series(fixed)[0].data[0].value).toBe(150);
    expect(series(fixed)[0].max).toBe(150);
  });

  it('loại không phải biểu đồ báo lỗi', () => {
    expect(() => tabularToEChartsOption('table', byDay)).toThrow();
  });
});
