import { Component, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideNzIconsTesting } from 'ng-zorro-antd/icon/testing';
import { FormlyFieldConfig } from '@ngx-formly/core';
import { EMPTY, of } from 'rxjs';
import { FORM_API, FormApi } from './form-api.service';
import { initialModel, resolveDefault, showIfMatches, submitValues, toFormlyFields, visibleKeys } from './form-logic';
import { FIELD_TYPE_GROUPS, FormDefinition, FormField, FormFieldType } from './form-models';
import { FormRendererComponent } from './form-renderer.component';

const definition: FormDefinition = {
  fields: [
    { key: 'loai', type: 'select', label: 'Loại', required: true, options: [{ value: 'ban', label: 'Bán' }, { value: 'tra', label: 'Trả' }] },
    { key: 'ly_do', type: 'textarea', label: 'Lý do', required: true, showIf: { field: 'loai', op: 'eq', value: 'tra' } },
    { key: 'so_luong', type: 'integer', label: 'Số lượng', min: 1, width: 'half' },
    { key: 'nguoi_nhap', type: 'user', label: 'Người nhập', hidden: true, default: '{{user.id}}' },
    { key: 'shop', type: 'text', label: 'Shop', default: '{{filter.shop}}' },
    { key: 'tieu_de', type: 'section', label: 'Chi tiết' },
    { key: 'dong', type: 'repeater', label: 'Dòng', columns: [{ key: 'sku', type: 'text', label: 'SKU', required: true }] },
  ],
};

const flat = (fields: FormlyFieldConfig[]) => fields[0].fieldGroup ?? [];

describe('form-logic', () => {
  it('maps every field type of the palette to a registered Formly type', () => {
    const allTypes = FIELD_TYPE_GROUPS.flatMap((g) => g.types.map((t) => t.type));
    const fields: FormField[] = allTypes.map((type: FormFieldType, i) => ({
      key: `f${i}`, type, label: type, options: [{ value: 'a', label: 'A' }], columns: [{ key: 'c', type: 'text', label: 'C' }],
    }));
    const expected: Record<FormFieldType, string> = {
      text: 'input', textarea: 'textarea', email: 'input', phone: 'input', url: 'input',
      integer: 'fe-number', decimal: 'fe-number', money: 'fe-number', percent: 'fe-number',
      date: 'fe-date', datetime: 'fe-date', date_range: 'fe-date-range',
      select: 'fe-choice', multi_select: 'fe-choice', radio: 'radio', checkbox: 'fe-checkbox-group', switch: 'fe-switch',
      user: 'fe-choice', department: 'fe-choice', sub_tenant: 'fe-choice',
      file: 'fe-file', rating: 'fe-rating', repeater: 'fe-repeater',
      section: 'fe-static', description: 'fe-static', divider: 'fe-static',
    };
    const types = flat(toFormlyFields({ fields }));
    expect(types).toHaveLength(allTypes.length);
    types.forEach((t, i) => expect(t.type).toBe(expected[allTypes[i]]));
  });

  it('carries validation, width, patterns, remote options and repeater columns', () => {
    const fields = flat(toFormlyFields({
      fields: [
        ...definition.fields,
        { key: 'email', type: 'email', label: 'Email' },
        { key: 'sp', type: 'select', label: 'Sản phẩm', optionsSource: { modelId: 'm1', field: 'p.ten' } },
      ],
    }, { formCode: 'phieu' }));
    const byKey = Object.fromEntries(fields.map((f) => [String(f.key ?? f.props?.['kind']), f]));
    expect(byKey['loai'].props?.required).toBe(true);
    expect(byKey['so_luong'].className).toContain('fe-ff-col--half');
    expect(byKey['so_luong'].props?.min).toBe(1);
    expect(byKey['email'].props?.pattern).toContain('@');
    expect(byKey['nguoi_nhap'].hide).toBe(true);
    expect(byKey['nguoi_nhap'].props?.required).toBe(false);
    expect(byKey['sp'].props?.['remote']).toBe(true);
    expect(byKey['sp'].props?.['formCode']).toBe('phieu');
    expect(byKey['dong'].fieldArray && (byKey['dong'].fieldArray as FormlyFieldConfig).fieldGroup?.[0].props?.['fieldKey']).toBe('dong.sku');
    expect(byKey['section'].props?.label).toBe('Chi tiết');
    expect(byKey['loai'].validation?.messages?.['required']).toBe('Loại là bắt buộc.');
  });

  it('evaluates show-if like the backend', () => {
    expect(showIfMatches({ field: 'x', op: 'eq', value: 'tra' }, 'tra')).toBe(true);
    expect(showIfMatches({ field: 'x', op: 'eq', value: 'tiktok' }, ['shopee', 'tiktok'])).toBe(true);
    expect(showIfMatches({ field: 'x', op: 'neq', value: 'a' }, undefined)).toBe(true);
    expect(showIfMatches({ field: 'x', op: 'in', value: [1, 2] }, '2')).toBe(true);
    expect(showIfMatches({ field: 'x', op: 'not_empty' }, [])).toBe(false);
    expect(showIfMatches({ field: 'x', op: 'empty' }, '')).toBe(true);
    expect([...visibleKeys(definition, { loai: 'ban' })]).not.toContain('ly_do');
    expect([...visibleKeys(definition, { loai: 'tra' })]).toContain('ly_do');
  });

  it('resolves defaults from context and builds submit values', () => {
    const ctx = { user: { id: 'u1' }, filter: { shop: ['S1', 'S2'] }, now: new Date(2026, 9, 21, 9, 30) };
    expect(resolveDefault('{{today}}', ctx)).toBe('2026-10-21');
    expect(resolveDefault('Shop {{filter.shop}}', ctx)).toBe('Shop S1,S2');
    const model = initialModel(definition, ctx, null, { so_luong: 3 });
    expect(model).toEqual({ nguoi_nhap: 'u1', shop: ['S1', 'S2'], so_luong: 3 });
    expect(initialModel(definition, ctx, { shop: 'S9' })['shop']).toBe('S9');
    expect(submitValues(definition, { loai: 'ban', ly_do: 'cũ', so_luong: 2, shop: '', dong: [{ sku: 'A', ghi_chu: '' }] }))
      .toEqual({ loai: 'ban', so_luong: 2, dong: [{ sku: 'A' }] });
  });
});

@Component({
  standalone: true,
  imports: [FormRendererComponent],
  template: `<fe-dd-form-renderer [definition]="definition" />`,
})
class HostComponent {
  readonly definition = definition;
  readonly renderer = viewChild.required(FormRendererComponent);
}

describe('FormRendererComponent', () => {
  const api: FormApi = {
    getForm: () => EMPTY,
    submit: () => EMPTY,
    fieldOptions: () => of([]),
    uploadFile: () => EMPTY,
    downloadFile: () => of(new Blob()),
  };

  it('validates required fields, hides conditional fields and maps server errors', async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent], providers: [provideNoopAnimations(), provideNzIconsTesting(), { provide: FORM_API, useValue: api }] }).compileComponents();
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    const renderer = fixture.componentInstance.renderer();

    expect(renderer.validate()).toBe(false);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('textarea')).toBeNull();

    renderer.form.get('loai')?.setValue('tra');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.querySelector('textarea')).not.toBeNull();

    const unplaced = renderer.applyServerErrors([{ fieldName: 'so_luong', description: 'Số lượng tối thiểu 1.' }, { fieldName: null, description: 'Form đã đóng.' }]);
    expect(renderer.form.get('so_luong')?.errors?.['server']).toBe('Số lượng tối thiểu 1.');
    expect(unplaced).toEqual(['Form đã đóng.']);
  });
});
