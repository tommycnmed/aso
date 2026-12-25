import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideNzIconsTesting } from 'ng-zorro-antd/icon/testing';
import { of } from 'rxjs';
import { WIDGET_DATA_LOADER, WidgetDataRequest } from '../widget-data.service';
import { DASHBOARD_ACTION_HANDLER } from './actions';
import { DashboardDraft, ResolvedWidget } from './dashboard-models';
import { DashboardViewComponent } from './dashboard-view.component';
import { FilterStateStore } from './filter-state';

const draft: DashboardDraft = {
  items: [
    { id: 'banner', type: 'element', elementType: 'banner', config: { title: 'Kinh doanh', buttons: [{ label: 'Mở Lark', action: { type: 'open_url', url: 'https://lark.vn' } }] }, layout: { lg: { x: 0, y: 0, w: 24, h: 4 } } },
    { id: 'list', type: 'widget', widgetId: 'w1', layout: { lg: { x: 0, y: 4, w: 12, h: 6 } } },
    { id: 'secret', type: 'element', elementType: 'label', config: { text: 'Chỉ BOD' }, visibility: { departments: ['BOD'] }, layout: { lg: { x: 12, y: 4, w: 12, h: 2 } } },
    { id: 'tabs', type: 'element', elementType: 'tabs', config: { tabs: [{ key: 'a', title: 'Tab A' }, { key: 'b', title: 'Tab B' }] }, layout: { lg: { x: 0, y: 10, w: 24, h: 6 } } },
    { id: 'in-a', type: 'element', elementType: 'label', parentId: 'tabs', tabKey: 'a', config: { text: 'Nội dung A' }, layout: { lg: { x: 0, y: 0, w: 12, h: 2 } } },
    { id: 'in-b', type: 'element', elementType: 'label', parentId: 'tabs', tabKey: 'b', config: { text: 'Nội dung B' }, layout: { lg: { x: 0, y: 0, w: 12, h: 2 } } },
  ],
  filters: [{ key: 'kenh', label: 'Kênh', type: 'select', optionsSource: { options: [{ value: 'TikTok', label: 'TikTok' }] }, mappings: [{ itemId: 'list', field: 'o.kenh' }] }],
};

const widgets: Record<string, ResolvedWidget> = {
  w1: { id: 'w1', name: 'KOC', widgetType: 'list', version: 1, modelId: 'm1', query: { mode: 'rows', dimensions: [{ field: 'ten' }] }, visual: { title: 'KOC nổi bật' } },
};

@Component({
  standalone: true,
  imports: [DashboardViewComponent],
  template: `<fe-dd-dashboard-view [draft]="draft" [widgets]="widgets" [store]="store" [departments]="departments()" breakpoint="lg" />`,
})
class HostComponent {
  draft = draft;
  widgets = widgets;
  store = new FilterStateStore();
  departments = signal<string[] | null>(['MARKETING']);
  constructor() {
    this.store.setDefinitions(draft.filters);
  }
}

describe('DashboardViewComponent', () => {
  const requests: WidgetDataRequest[] = [];
  const opened: string[] = [];

  beforeEach(() => {
    requests.length = 0;
    opened.length = 0;
    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [
        provideNoopAnimations(),
        provideNzIconsTesting(),
        { provide: WIDGET_DATA_LOADER, useValue: { load: (r: WidgetDataRequest) => { requests.push(r); return of({ columns: [{ key: 'ten', label: 'Tên', type: 'text', role: 'dimension' }], rows: [['Vy Thế']] }); } } },
        {
          provide: DASHBOARD_ACTION_HANDLER,
          useValue: { openUrl: (u: string) => opened.push(u), openDashboard: jest.fn(), openForm: jest.fn(), setFilter: jest.fn(), crossFilter: jest.fn(), drilldown: jest.fn(), refresh: jest.fn(), exportData: jest.fn(), notify: jest.fn() },
        },
      ],
    });
  });

  const text = (el: HTMLElement) => el.textContent?.replace(/\s+/g, ' ') ?? '';

  it('render banner, widget (dữ liệu + filter + item id), ẩn item theo phòng ban, Tabs chỉ hiện tab đang mở', () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(text(el)).toContain('Kinh doanh');
    expect(text(el)).toContain('KOC nổi bật');
    expect(text(el)).toContain('Vy Thế');
    expect(text(el)).not.toContain('Chỉ BOD');
    expect(text(el)).toContain('Nội dung A');
    expect(text(el)).not.toContain('Nội dung B');
    expect(requests[0]).toMatchObject({ itemId: 'list', mode: 'view', filters: {} });

    fixture.componentInstance.store.set('kenh', 'TikTok');
    fixture.detectChanges();
    expect(requests.at(-1)?.filters).toEqual({ kenh: 'TikTok' });

    (Array.from(el.querySelectorAll('.fe-el-tabs__tab')).find((t) => t.textContent?.includes('Tab B')) as HTMLElement).click();
    fixture.detectChanges();
    expect(text(el)).toContain('Nội dung B');

    (el.querySelector('.fe-el-banner__actions button') as HTMLButtonElement).click();
    expect(opened).toEqual(['https://lark.vn']);
  });

  it('phòng ban được phép thì thấy item', () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.departments.set(['BOD']);
    fixture.detectChanges();
    expect(text(fixture.nativeElement)).toContain('Chỉ BOD');
  });
});
