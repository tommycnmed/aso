import { DashboardActionHandler, interpolate, isSafeUrl, runAction } from './actions';
import { DashboardFilterDef, DashboardItem } from './dashboard-models';
import { getElement, isAllowedIframe } from './elements';
import { decodeFilterValue, encodeFilterValue, FilterStateStore } from './filter-state';
import { autoLayout, breakpointFor, isVisible, layoutAt, minSize } from './layout';

const item = (id: string, x: number, y: number, w: number, h: number, extra: Partial<DashboardItem> = {}): DashboardItem =>
  ({ id, type: 'element', elementType: 'label', layout: { lg: { x, y, w, h } }, ...extra });

describe('layout', () => {
  const items = [item('b', 12, 0, 12, 4), item('a', 0, 0, 12, 4), item('c', 0, 4, 24, 6)];

  it('tablet: giữ thứ tự đọc, chia đôi bề rộng, xếp skyline', () => {
    const md = autoLayout(items, 'md');
    expect(md.get('a')).toEqual({ x: 0, y: 0, w: 6, h: 4 });
    expect(md.get('b')).toEqual({ x: 6, y: 0, w: 6, h: 4 });
    expect(md.get('c')).toEqual({ x: 0, y: 4, w: 12, h: 6 });
  });

  it('điện thoại: một cột, xếp chồng theo thứ tự đọc', () => {
    const sm = autoLayout(items, 'sm');
    expect(['a', 'b', 'c'].map((id) => sm.get(id)?.y)).toEqual([0, 4, 8]);
    expect(sm.get('c')?.w).toBe(1);
  });

  it('override của breakpoint được giữ, desktop không đổi', () => {
    const withOverride = [items[0], { ...items[1], layout: { ...items[1].layout, md: { x: 3, y: 9, w: 3, h: 2 } } }, items[2]];
    expect(layoutAt(withOverride, 'md').get('a')).toEqual({ x: 3, y: 9, w: 3, h: 2 });
    expect(layoutAt(withOverride, 'lg').get('a')).toEqual({ x: 0, y: 0, w: 12, h: 4 });
  });

  it('kích thước tối thiểu theo loại khớp BE', () => {
    expect(minSize({ type: 'widget' }, 'kpi')).toEqual({ w: 4, h: 3 });
    expect(minSize({ type: 'widget' }, 'pivot')).toEqual({ w: 8, h: 6 });
    expect(minSize({ type: 'element', elementType: 'banner' })).toEqual({ w: 12, h: 4 });
    expect(minSize({ type: 'element', elementType: 'button' })).toEqual({ w: 1, h: 1 });
  });

  it('breakpoint theo bề rộng', () => {
    expect([1280, 800, 390].map(breakpointFor)).toEqual(['lg', 'md', 'sm']);
  });

  it('điều kiện hiển thị', () => {
    const lg = { breakpoint: 'lg' as const };
    expect(isVisible({ hidden: true }, lg)).toBe(false);
    expect(isVisible({ hideOn: ['sm'] }, { breakpoint: 'sm' })).toBe(false);
    expect(isVisible({ hideOn: ['sm'] }, lg)).toBe(true);
    expect(isVisible({ departments: ['BOD'] }, { ...lg, departments: ['MARKETING'] })).toBe(false);
    expect(isVisible({ departments: ['BOD'] }, { ...lg, departments: ['BOD', 'MARKETING'] })).toBe(true);
    expect(isVisible({ from: '2026-12-01T00:00:00Z' }, { ...lg, now: new Date('2026-10-20') })).toBe(false);
    expect(isVisible({ to: '2026-10-01T00:00:00Z' }, { ...lg, now: new Date('2026-10-20') })).toBe(false);
    const single = { filterCondition: { filter: 'shop', op: 'single' as const } };
    expect(isVisible(single, { ...lg, filters: { shop: ['A'] } })).toBe(true);
    expect(isVisible(single, { ...lg, filters: { shop: ['A', 'B'] } })).toBe(false);
    expect(isVisible({ filterCondition: { filter: 'kenh', op: 'eq', value: 'TikTok' } }, { ...lg, filters: { kenh: 'TikTok' } })).toBe(true);
  });
});

describe('actions', () => {
  const calls: unknown[][] = [];
  const handler: DashboardActionHandler = {
    openUrl: (...a) => calls.push(['url', ...a]),
    openDashboard: (...a) => calls.push(['dashboard', ...a]),
    openForm: (...a) => calls.push(['form', ...a]),
    setFilter: (...a) => calls.push(['filter', ...a]),
    crossFilter: (...a) => calls.push(['cross', ...a]),
    drilldown: (...a) => calls.push(['drill', ...a]),
    refresh: (...a) => calls.push(['refresh', ...a]),
    exportData: (...a) => calls.push(['export', ...a]),
    notify: (...a) => calls.push(['notify', ...a]),
  };
  beforeEach(() => (calls.length = 0));

  it('interpolate: biến trong chuỗi, biến đơn giữ kiểu, key cột có dấu chấm', () => {
    const vars = { row: { 'o.order_id': 'DH01', qty: 3 }, filter: { shop: ['A', 'B'] }, user: { id: 'u1' } };
    expect(interpolate('/orders/{{row.o.order_id}}?u={{user.id}}', vars)).toBe('/orders/DH01?u=u1');
    expect(interpolate('{{filter.shop}}', vars)).toEqual(['A', 'B']);
    expect(interpolate('{{row.qty}}', vars)).toBe(3);
    expect(interpolate('x{{row.khong_co}}y', vars)).toBe('xy');
  });

  it('URL chỉ https / nội bộ', () => {
    expect(['https://lark.vn', '/d/sales', 'mailto:a@b.c'].every(isSafeUrl)).toBe(true);
    expect(['javascript:alert(1)', 'http://x', '//evil.com', 'data:text/html,x', ''].some(isSafeUrl)).toBe(false);
  });

  it('runAction gọi handler với tham số đã thay biến; chặn URL không an toàn', () => {
    const vars = { row: { id: 'DH01', shop: 'A' } };
    expect(runAction({ type: 'open_url', url: 'https://x.vn/{{row.id}}' }, vars, handler)).toBeNull();
    expect(runAction({ type: 'open_dashboard', dashboard: 'chi-tiet', passFilters: { shop: '{{row.shop}}' } }, vars, handler)).toBeNull();
    expect(runAction({ type: 'set_filter', filter: 'shop', value: '{{row.shop}}' }, vars, handler)).toBeNull();
    expect(runAction({ type: 'open_url', url: 'javascript:alert(1)' }, vars, handler)).toContain('https://');
    expect(calls).toEqual([
      ['url', 'https://x.vn/DH01', '_blank'],
      ['dashboard', 'chi-tiet', { shop: 'A' }],
      ['filter', 'shop', 'A'],
    ]);
  });

  it('cross_filter lấy giá trị từ điểm bấm; drilldown chuyển cấp', () => {
    expect(runAction({ type: 'cross_filter', filter: 'shop' }, { point: { field: 'kenh', value: 'TikTok' } }, handler)).toBeNull();
    expect(calls[calls.length - 1]).toEqual(['cross', 'shop', 'TikTok']);

    expect(runAction({ type: 'drilldown', levels: ['kenh', 'shop'] }, { point: { value: 'TikTok' } }, handler)).toBeNull();
    expect(calls[calls.length - 1][0]).toBe('drill');

    expect(runAction({ type: 'cross_filter', filter: 'shop' }, { point: {} }, handler)).toContain('giá trị');
    expect(runAction({ type: 'drilldown' }, {}, handler)).toContain('cấp đi sâu');
  });
});

describe('elements', () => {
  it('định nghĩa đủ 13 loại phần tử', () => {
    expect(['label', 'rich_text', 'banner', 'image', 'button', 'link', 'html', 'iframe', 'icon', 'divider', 'spacer', 'section', 'tabs']
      .every((t) => !!getElement(t))).toBe(true);
  });

  it('iframe chỉ domain cho phép, https', () => {
    expect(isAllowedIframe('https://cnmedgroup.sg.larksuite.com/base/x')).toBe(true);
    expect(isAllowedIframe('https://docs.google.com/spreadsheets/d/1')).toBe(true);
    expect(isAllowedIframe('http://docs.google.com/x')).toBe(false);
    expect(isAllowedIframe('https://evil-larksuite.com/x')).toBe(false);
    expect(isAllowedIframe('https://intranet.cnmed.vn/x', ['cnmed.vn'])).toBe(true);
  });
});

describe('filter state', () => {
  const defs: DashboardFilterDef[] = [
    { key: 'ngay', label: 'Ngày', type: 'date_range', default: 'last_30_days', mappings: [] },
    { key: 'shop', label: 'Shop', type: 'multi_select', mappings: [] },
    { key: 'sp', label: 'Sản phẩm', type: 'select', dependsOn: ['shop'], mappings: [] },
    { key: 'tien', label: 'Tiền', type: 'number_range', mappings: [] },
  ];

  it('mặc định, chọn, filter con bị xoá khi đổi filter cha', () => {
    const store = new FilterStateStore();
    store.setDefinitions(defs);
    expect(store.values()['ngay']).toBe('last_30_days');
    store.set('sp', 'SP1');
    store.set('shop', ['A, B', 'C']);
    expect(store.values()['sp']).toBeNull();
    expect(store.requestValues()).toEqual({ ngay: 'last_30_days', shop: ['A, B', 'C'] });
  });

  it('đồng bộ URL hai chiều (dấu phẩy trong giá trị được escape)', () => {
    const store = new FilterStateStore();
    store.setDefinitions(defs);
    store.set('shop', ['A, B', 'C']);
    store.set('tien', [100, null]);
    store.set('ngay', ['2026-10-01', '2026-10-31']);
    const params = store.toQueryParams();
    expect(params).toEqual({ 'f.ngay': '2026-10-01~2026-10-31', 'f.shop': 'A\\, B,C', 'f.sp': null, 'f.tien': '100~' });

    const restored = new FilterStateStore();
    restored.setDefinitions(defs);
    restored.fromQueryParams(params);
    expect(restored.values()).toEqual(store.values());
  });

  it('xoá filter có mặc định được ghi lên URL là chuỗi rỗng', () => {
    const store = new FilterStateStore();
    store.setDefinitions(defs);
    store.set('ngay', null);
    expect(store.toQueryParams()['f.ngay']).toBe('');
    const restored = new FilterStateStore();
    restored.setDefinitions(defs);
    restored.fromQueryParams({ 'f.ngay': '' });
    expect(restored.values()['ngay']).toBeNull();
  });

  it('encode / decode theo loại', () => {
    expect(encodeFilterValue(defs[0], 'this_month')).toBe('this_month');
    expect(decodeFilterValue(defs[3], '~500')).toEqual([null, 500]);
    expect(decodeFilterValue({ key: 'b', label: 'b', type: 'boolean', mappings: [] }, 'false')).toBe(false);
  });
});
