import { MenuNode, StudioApp } from '../models';
import { fileNameOf, MyAppGroup } from './viewer-api.service';
import { defaultDepartment, filterMenu, firstDashboard, groupKeys, pathTo, pickApp } from './viewer-menu';

const page = (id: string, title: string, code: string): MenuNode => ({ id, nodeType: 'dashboard', title, targetCode: code, isVisible: true, children: [] });
const group = (id: string, title: string, children: MenuNode[]): MenuNode => ({ id, nodeType: 'group', title, isVisible: true, children });

const menu: MenuNode[] = [
  { id: 'l', nodeType: 'link', title: 'Lark', url: 'https://lark.com', isVisible: true, children: [] },
  group('g1', 'Bán hàng', [group('g2', 'Đơn hàng', [page('p1', 'Doanh thu TikTok', 'tiktok'), page('p2', 'Đơn Shopee', 'shopee')])]),
  page('p3', 'Tổng quan', 'tong-quan'),
];

const app = (code: string): StudioApp => ({ id: code, code, name: code, departmentCodes: [], accessMode: 'sharing', status: 'published', sortOrder: 0, pageCount: 1 });
const groups: MyAppGroup[] = [
  { departmentCode: 'MARKETING', departmentName: 'Marketing', apps: [app('mkt'), app('chung')] },
  { departmentCode: 'SALES_CS', departmentName: 'Kinh doanh', apps: [app('sal-01'), app('chung')] },
];

describe('viewer-menu', () => {
  it('finds the first dashboard page and the groups leading to a page', () => {
    expect(firstDashboard(menu)?.targetCode).toBe('tiktok');
    expect(pathTo(menu, 'shopee')).toEqual(['g1', 'g2']);
    expect(pathTo(menu, 'tong-quan')).toEqual([]);
    expect(pathTo(menu, 'khong-co')).toBeNull();
  });

  it('filters by keyword without diacritics and keeps parent groups', () => {
    const result = filterMenu(menu, 'doanh thu');
    expect(result.map((n) => n.title)).toEqual(['Bán hàng']);
    expect(result[0].children[0].children.map((n) => n.title)).toEqual(['Doanh thu TikTok']);
    expect(filterMenu(menu, 'ban hang')[0].children[0].children).toHaveLength(2);
    expect(groupKeys(result)).toEqual(['g1', 'g2']);
    expect(filterMenu(menu, '  ')).toBe(menu);
  });

  it('defaults to the primary department and a reachable app', () => {
    expect(defaultDepartment(groups, 'SALES_CS')).toBe('SALES_CS');
    expect(defaultDepartment(groups, 'HR_ADMIN')).toBe('MARKETING');
    expect(pickApp(groups, 'SALES_CS', null)?.code).toBe('sal-01');
    expect(pickApp(groups, 'SALES_CS', 'mkt')?.code).toBe('mkt');
    expect(pickApp(groups, 'SALES_CS', 'bi-xoa')?.code).toBe('sal-01');
    expect(pickApp([], null, 'x')).toBeNull();
  });

  it('reads the export file name from Content-Disposition', () => {
    expect(fileNameOf("attachment; filename=a.xlsx; filename*=UTF-8''tong-quan-Doanh%20thu-20261020.xlsx")).toBe('tong-quan-Doanh thu-20261020.xlsx');
    expect(fileNameOf('attachment; filename="b.csv"')).toBe('b.csv');
    expect(fileNameOf(null)).toBeNull();
  });
});
