import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SkillHubApiService } from './skill-hub-api.service';

describe('SkillHubApiService', () => {
  let api: SkillHubApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(SkillHubApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const ok = <T>(data: T) => ({ success: true, data });

  it('unwraps the backend envelope for list()', () => {
    let result: unknown;
    api.list().subscribe((r) => (result = r));

    const req = http.expectOne('/api/skills');
    expect(req.request.method).toBe('GET');
    req.flush(ok([{ code: 'bao-cao-tuan' }]));

    expect(result).toEqual([{ code: 'bao-cao-tuan' }]);
  });

  it('surfaces business errors as Error with the server description', () => {
    let error: Error | undefined;
    api.publish('id', 2).subscribe({ error: (e) => (error = e) });

    http.expectOne('/api/skills/id/versions/2/publish').flush({
      success: false,
      data: null,
      errors: [{ description: 'Phiên bản 2 đã được xuất bản.' }],
    });

    expect(error?.message).toContain('đã được xuất bản');
  });

  describe('importZip', () => {
    it('sends the raw file as application/zip with optional query params', () => {
      const file = new File(['PK'], 'skill.zip', { type: 'application/zip' });
      api.importZip(file, 'abc', 'bản mới').subscribe();

      const req = http.expectOne((r) => r.url === '/api/skills/import');
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toBe(file);
      expect(req.request.headers.get('Content-Type')).toBe('application/zip');
      expect(req.request.params.get('skillId')).toBe('abc');
      expect(req.request.params.get('changelog')).toBe('bản mới');
      req.flush(ok({ version: 1 }));
    });

    it('omits params that are not provided and rejects failed envelopes', () => {
      let error: Error | undefined;
      api.importZip(new File(['x'], 'a.zip')).subscribe({ error: (e) => (error = e) });

      const req = http.expectOne((r) => r.url === '/api/skills/import');
      expect(req.request.params.keys()).toEqual([]);
      req.flush({ success: false, errors: [{ description: 'Thiếu SKILL.md ở thư mục gốc của gói.' }] });

      expect(error?.message).toContain('SKILL.md');
    });
  });

  it('sends departments as repeated query params, not a comma-joined string', () => {
    api.preview('id', ['MARKETING', 'SALES_CS'], 'sub-1').subscribe();

    const req = http.expectOne((r) => r.url === '/api/skills/id/preview');
    expect(req.request.params.getAll('departments')).toEqual(['MARKETING', 'SALES_CS']);
    expect(req.request.params.get('subTenantId')).toBe('sub-1');
    req.flush(ok({ skillMd: '' }));
  });

  it('wraps assignments in the command body and uses the right verbs', () => {
    api.saveAssignments('id', [{ targetType: 'tenant', targetValue: '', enabled: true, pinnedVersion: null }]).subscribe();
    const put = http.expectOne('/api/skills/id/assignments');
    expect(put.request.method).toBe('PUT');
    expect(put.request.body).toEqual({ assignments: [{ targetType: 'tenant', targetValue: '', enabled: true, pinnedVersion: null }] });
    put.flush(ok([]));

    api.reviewCustomization('c1', false, 'thiếu số liệu').subscribe();
    const review = http.expectOne('/api/skills/customizations/c1/review');
    expect(review.request.method).toBe('POST');
    expect(review.request.body).toEqual({ approve: false, note: 'thiếu số liệu' });
    review.flush(ok({}));

    api.deleteCustomization('c1').subscribe();
    expect(http.expectOne('/api/skills/customizations/c1').request.method).toBe('DELETE');

    api.remove('id').subscribe();
    expect(http.expectOne('/api/skills/id').request.method).toBe('DELETE');
  });

  it('marks web reads of a skill with channel=web and url-encodes the code', () => {
    api.mineByCode('bao cao').subscribe();

    const req = http.expectOne((r) => r.url === '/api/skills/mine/bao%20cao');
    expect(req.request.params.get('channel')).toBe('web');
    req.flush(ok({}));
  });

  it('downloads the export as a blob', () => {
    let blob: Blob | undefined;
    api.exportMine('bao-cao-tuan').subscribe((b) => (blob = b));

    const req = http.expectOne('/api/skills/mine/bao-cao-tuan/export');
    expect(req.request.responseType).toBe('blob');
    req.flush(new Blob(['zip']));

    expect(blob?.size).toBe(3);
  });
});
