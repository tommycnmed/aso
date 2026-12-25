import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideNzIconsTesting } from 'ng-zorro-antd/icon/testing';
import { of } from 'rxjs';
import { FORM_API, FormApi } from './form-api.service';
import { FormDrawerService } from './form-drawer';
import { PublicForm } from './form-models';

const form: PublicForm = {
  id: 'f1',
  code: 'phieu-tra-hang',
  name: 'Phiếu trả hàng',
  version: 1,
  definition: {
    fields: [
      { key: 'so_luong_tra', type: 'integer', label: 'Số lượng trả', required: true },
      { key: 'chon_mot', type: 'select', label: 'Chọn một', options: [{ value: 'a', label: 'A' }] },
    ],
  },
  submitLabel: 'Lưu',
  allowUpdate: true,
  mode: 'create',
  canSubmit: true,
};

describe('FormDrawerService', () => {
  it('opens the drawer and renders the form without looping', async () => {
    const submit = jest.fn(() => of({ recordId: 's-1', created: true, duplicate: false, revision: 1 }));
    const api: FormApi = {
      getForm: () => of(form),
      submit,
      fieldOptions: () => of([]),
      uploadFile: () => of({ id: 'x', name: 'x' }),
      downloadFile: () => of(new Blob()),
    };
    TestBed.configureTestingModule({ providers: [provideNoopAnimations(), provideNzIconsTesting(), { provide: FORM_API, useValue: api }] });
    const service = TestBed.inject(FormDrawerService);
    let result: unknown = undefined;
    service.open({ form: 'phieu-tra-hang', context: { user: { id: 'u1' } } }).subscribe((r) => (result = r));

    await settle();
    const drawer = document.querySelector('.fe-fd') as HTMLElement;
    expect(drawer).not.toBeNull();
    expect(drawer.textContent).toContain('Số lượng trả');
    expect(result).toBeUndefined();

    const save = () => Array.from(drawer.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Lưu') as HTMLButtonElement;
    save().click();
    await settle();
    expect(submit).not.toHaveBeenCalled();

    const input = drawer.querySelector('input.ant-input-number-input') as HTMLInputElement;
    input.value = '3';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    await settle();
    save().click();
    await settle();
    expect(submit).toHaveBeenCalledTimes(1);
    const [code, body, key] = submit.mock.calls[0] as unknown as [string, { values: Record<string, unknown>; mode: string }, string];
    expect(code).toBe('phieu-tra-hang');
    expect(body.mode).toBe('create');
    expect(body.values).toEqual({ so_luong_tra: 3 });
    expect(key).toMatch(/^[A-Za-z0-9_-]{8,64}$/);
    await new Promise((r) => setTimeout(r, 400));
    await settle();
    expect(result).toEqual({ recordId: 's-1', created: true, duplicate: false, revision: 1 });
  });

  async function settle(): Promise<void> {
    for (let i = 0; i < 4; i++) {
      TestBed.tick();
      await new Promise((r) => setTimeout(r, 20));
    }
  }
});
