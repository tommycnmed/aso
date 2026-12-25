import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideNzIconsTesting } from 'ng-zorro-antd/icon/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { getWidget, listByGroup, missingSlots, registerWidget } from './registry';
import { TabularResult, WidgetConfig } from './models';
import { WIDGET_DATA_LOADER, WidgetDataRequest } from './widget-data.service';
import { WidgetHostComponent } from './widget-host.component';
import { BUILT_IN_WIDGETS } from './registry';

describe('widget registry', () => {
  it('có đủ 17 loại, nhóm theo thứ tự KPI → Nội dung', () => {
    expect(BUILT_IN_WIDGETS).toHaveLength(17);
    expect(listByGroup().map((g) => g.group)).toEqual(['kpi', 'chart', 'table', 'list', 'content']);
    expect(getWidget('bar')?.component).toBeDefined();
  });

  it('đăng ký loại mới / ghi đè', () => {
    const kpi = getWidget('kpi');
    if (!kpi) throw new Error('missing kpi');
    registerWidget({ ...kpi, label: 'KPI mới' });
    expect(getWidget('kpi')?.label).toBe('KPI mới');
  });

  it('missingSlots: slot bắt buộc trống / vượt số lượng', () => {
    expect(missingSlots('pie', { dimensions: [{}], measures: [] })).toEqual(['Ô "Chỉ số" cần ít nhất 1 trường.']);
    expect(missingSlots('pie', { dimensions: [{}], measures: [{}, {}] })).toEqual(['Ô "Chỉ số" tối đa 1 trường.']);
    expect(missingSlots('pivot', { dimensions: [{}], measures: [{}], breakdown: null })).toHaveLength(1);
    expect(missingSlots('bar', { dimensions: [{}], measures: [{}] })).toEqual([]);
  });
});

@Component({
  standalone: true,
  imports: [WidgetHostComponent],
  template: `<fe-dd-widget-host [widget]="widget()" [lazy]="false" />`,
})
class HostTestComponent {
  readonly widget = signal<WidgetConfig>({
    type: 'list',
    modelId: 'm1',
    query: { mode: 'rows', dimensions: [{ field: 'ten' }] },
    visual: { title: 'Danh sách KOC', emptyText: 'Không có KOC' },
  });
}

describe('WidgetHostComponent', () => {
  let respond: (req: WidgetDataRequest) => Observable<TabularResult | null>;
  const requests: WidgetDataRequest[] = [];

  beforeEach(() => {
    requests.length = 0;
    TestBed.configureTestingModule({
      imports: [HostTestComponent],
      providers: [
        provideNoopAnimations(),
        provideNzIconsTesting(),
        { provide: WIDGET_DATA_LOADER, useValue: { load: (req: WidgetDataRequest) => { requests.push(req); return respond(req); } } },
      ],
    });
  });

  const text = (f: { nativeElement: HTMLElement }) => f.nativeElement.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  it('loading → ready: hiển thị skeleton rồi dữ liệu', () => {
    const subject = new Subject<TabularResult>();
    respond = () => subject;
    const fixture = TestBed.createComponent(HostTestComponent);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('nz-skeleton')).not.toBeNull();
    expect(text(fixture)).toContain('Danh sách KOC');

    subject.next({ columns: [{ key: 'ten', label: 'Tên', type: 'text', role: 'dimension' }], rows: [['Vy Thế'], ['Phương Anh']] });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('nz-skeleton')).toBeNull();
    expect(text(fixture)).toContain('Vy Thế');
    expect(text(fixture)).toContain('Phương Anh');
    expect(requests[0].mode).toBe('view');
  });

  it('empty: không có dòng → chữ trống tuỳ chỉnh', () => {
    respond = () => of({ columns: [{ key: 'ten', label: 'Tên', type: 'text', role: 'dimension' }], rows: [] });
    const fixture = TestBed.createComponent(HostTestComponent);
    fixture.detectChanges();
    expect(text(fixture)).toContain('Không có KOC');
  });

  it('error → Thử lại tải lại', () => {
    let fail = true;
    respond = () => (fail ? throwError(() => new Error('Truy vấn vượt quá 10 giây')) : of({ columns: [{ key: 'ten', label: 'Tên', type: 'text', role: 'dimension' }], rows: [['OK']] }));
    const fixture = TestBed.createComponent(HostTestComponent);
    fixture.detectChanges();
    expect(text(fixture)).toContain('Truy vấn vượt quá 10 giây');

    fail = false;
    (fixture.nativeElement.querySelector('button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(requests).toHaveLength(2);
    expect(text(fixture)).toContain('OK');
  });

  it('đổi widget → tải lại; HTML tĩnh không gọi API', () => {
    respond = () => of({ columns: [{ key: 'ten', label: 'Tên', type: 'text', role: 'dimension' }], rows: [['A']] });
    const fixture = TestBed.createComponent(HostTestComponent);
    fixture.detectChanges();
    fixture.componentInstance.widget.set({ type: 'html', visual: { template: '<b>Xin chào</b><img src=x onerror=alert(1)>' } });
    fixture.detectChanges();
    expect(requests).toHaveLength(1);
    const html = fixture.nativeElement.querySelector('.fe-dd-html') as HTMLElement;
    expect(html.innerHTML).toBe('<b>Xin chào</b><img>');
  });
});
