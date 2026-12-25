import {
  datasetKindLabel,
  scheduleLabel,
  sourceTypeLabel,
  syncJobTypeLabel,
  syncTriggerLabel,
} from './models';

describe('data-hub models', () => {
  describe('scheduleLabel', () => {
    it('returns "Không tự động" when sync is disabled', () => {
      expect(scheduleLabel(360, false)).toBe('Không tự động');
    });

    it('uses the preset label for known frequencies', () => {
      expect(scheduleLabel(60, true)).toBe('Mỗi 1 giờ');
    });

    it('falls back to computed labels for custom frequencies', () => {
      expect(scheduleLabel(45, true)).toBe('Mỗi 45 phút');
      expect(scheduleLabel(2880, true)).toBe('Mỗi 2 ngày');
    });
  });

  describe('display labels', () => {
    it('maps source types', () => {
      expect(sourceTypeLabel('tiktok')).toBe('TikTok Shop');
      expect(sourceTypeLabel('lark')).toBe('Lark Base');
      expect(sourceTypeLabel('custom')).toBe('Khác');
    });

    it('maps dataset kinds', () => {
      expect(datasetKindLabel('tiktok_entity')).toBe('Dữ liệu TikTok');
      expect(datasetKindLabel('lark_table')).toBe('Bảng Lark');
      expect(datasetKindLabel('other')).toBe('other');
    });

    it('maps sync trigger and job type', () => {
      expect(syncTriggerLabel('manual')).toBe('Thủ công');
      expect(syncTriggerLabel('schedule')).toBe('Tự động');
      expect(syncJobTypeLabel('incremental_sync')).toBe('Tăng dần');
      expect(syncJobTypeLabel('full_sync')).toBe('Toàn phần');
    });
  });
});
