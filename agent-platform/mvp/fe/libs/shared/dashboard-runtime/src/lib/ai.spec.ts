import { firstValueFrom, of } from 'rxjs';
import { aiChatEnabled, DashboardAiRegistry, MAX_SNAPSHOT_ROWS, widgetAiSnapshot } from './ai';
import { TabularResult, WidgetConfig } from './models';

const result: TabularResult = {
  columns: [
    { key: 'r.staff', label: 'Nhân sự', role: 'dimension', type: 'text' },
    { key: 'r.revenue', label: 'Doanh thu', role: 'measure', type: 'money', format: 'money:VND' },
  ],
  rows: Array.from({ length: 80 }, (_, i) => [`NV ${i}`, i * 1000]),
  total: 80,
};

const widget = (type: WidgetConfig['type']): WidgetConfig => ({ id: 'w', type, modelId: 'm', query: {}, visual: {} } as WidgetConfig);

describe('AI chat của dashboard', () => {
  it('mặc định bật, chỉ tắt khi aiChat = false', () => {
    expect(aiChatEnabled(null)).toBe(true);
    expect(aiChatEnabled({})).toBe(true);
    expect(aiChatEnabled({ aiChat: true })).toBe(true);
    expect(aiChatEnabled({ aiChat: false })).toBe(false);
  });

  it('snapshot widget: mô tả cột + mỗi dòng là object theo nhãn cột, cắt bớt dòng thừa', () => {
    const snap = widgetAiSnapshot('dd:sal01:i1', 'Doanh thu theo nhân sự', 'bar', { Tháng: 10 }, result);
    expect(snap.widgetType).toBe('bar');
    expect(snap.period).toBe('filter');
    expect(snap.scope).toEqual({ filters: { Tháng: 10 } });
    const data = snap.data as { columns: { label: string; format?: string }[]; rows: Record<string, unknown>[]; totalRows: number; truncated: boolean };
    expect(data.columns.map((c) => c.label)).toEqual(['Nhân sự', 'Doanh thu']);
    expect(data.columns[1].format).toBe('money:VND');
    expect(data.rows).toHaveLength(MAX_SNAPSHOT_ROWS);
    expect(data.rows[2]).toEqual({ 'Nhân sự': 'NV 2', 'Doanh thu': 2000 });
    expect(data.totalRows).toBe(80);
    expect(data.truncated).toBe(true);
  });

  it('registry mô tả filter bằng nhãn, bỏ filter trống', () => {
    const registry = new DashboardAiRegistry();
    registry.filterLabels.set({ thang: 'Tháng', nhan_su: 'Nhân sự' });
    expect(registry.describeFilters({ thang: 10, nhan_su: null, brand: [] })).toEqual({ Tháng: 10 });
  });

  it('registry tải bù widget chưa có hoặc đã cũ theo bộ lọc', async () => {
    const registry = new DashboardAiRegistry();
    registry.report('i1', 'Doanh thu', 'kpi', result, { thang: 10 });
    const loaded: string[] = [];
    const sources = [
      { itemId: 'i1', title: 'Doanh thu', widget: widget('kpi') },
      { itemId: 'i2', title: 'Đơn hàng', widget: widget('line') },
    ];
    await firstValueFrom(registry.ensureAll(sources, { thang: 10 }, (s) => { loaded.push(s.itemId); return of(result); }));
    expect(loaded).toEqual(['i2']);
    expect(registry.widgets().map((w) => w.title)).toEqual(['Doanh thu', 'Đơn hàng']);

    loaded.length = 0;
    await firstValueFrom(registry.ensureAll(sources, { thang: 9 }, (s) => { loaded.push(s.itemId); return of(null); }));
    expect(loaded).toEqual(['i1', 'i2']);
  });
});
