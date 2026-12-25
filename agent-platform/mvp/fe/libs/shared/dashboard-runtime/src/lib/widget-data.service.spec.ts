import { applyPaging, exportFormatsOf } from './widget-data.service';

describe('widget-data.service helpers', () => {
  it('reads allowed export formats from widget interactions (default: both)', () => {
    expect(exportFormatsOf(null)).toEqual(['xlsx', 'csv']);
    expect(exportFormatsOf({ export: ['xlsx'] })).toEqual(['xlsx']);
    expect(exportFormatsOf({ export: [] })).toEqual([]);
    expect(exportFormatsOf({ export: ['pdf', 'csv'] })).toEqual(['csv']);
  });

  it('merges table paging into the query spec', () => {
    expect(applyPaging({ mode: 'rows', dimensions: [{ field: 'a' }] }, { offset: 50, limit: 50, sort: [{ field: 'a', dir: 'desc' }] }))
      .toEqual({ mode: 'rows', dimensions: [{ field: 'a' }], offset: 50, limit: 50, sort: [{ field: 'a', dir: 'desc' }] });
  });
});
