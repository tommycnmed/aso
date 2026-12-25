export type BadgeColor = 'success' | 'processing' | 'warning' | 'error' | 'default';

export interface StatusMeta {
  color: BadgeColor;
  labelKey: string;
  fallback: string;
}

const META: Record<string, StatusMeta> = {
  active: { color: 'success', labelKey: 'status.active', fallback: 'Hoạt động' },
  running: { color: 'success', labelKey: 'status.running', fallback: 'Đang chạy' },
  success: { color: 'success', labelKey: 'status.success', fallback: 'Thành công' },
  approved: { color: 'success', labelKey: 'status.approved', fallback: 'Đã duyệt' },
  connected: { color: 'success', labelKey: 'status.connected', fallback: 'Đã kết nối' },
  published: { color: 'success', labelKey: 'status.published', fallback: 'Đã xuất bản' },

  inactive: { color: 'default', labelKey: 'status.inactive', fallback: 'Không hoạt động' },
  ended: { color: 'default', labelKey: 'status.ended', fallback: 'Đã kết thúc' },
  draft: { color: 'default', labelKey: 'status.draft', fallback: 'Nháp' },
  locked: { color: 'default', labelKey: 'status.locked', fallback: 'Đã khóa' },
  paused: { color: 'default', labelKey: 'status.paused', fallback: 'Tạm dừng' },
  disabled: { color: 'default', labelKey: 'status.disabled', fallback: 'Tắt' },
  rejected: { color: 'error', labelKey: 'status.rejected', fallback: 'Từ chối' },

  not_connected: { color: 'warning', labelKey: 'status.not_connected', fallback: 'Chưa kết nối' },

  push: { color: 'processing', labelKey: 'status.push', fallback: 'Nhận qua API' },

  pending: { color: 'processing', labelKey: 'status.pending', fallback: 'Chờ duyệt' },
  syncing: { color: 'processing', labelKey: 'status.syncing', fallback: 'Đang đồng bộ' },
  processing: { color: 'processing', labelKey: 'status.processing', fallback: 'Đang xử lý' },
  completed: { color: 'success', labelKey: 'status.completed', fallback: 'Hoàn thành' },
  cancelled: { color: 'default', labelKey: 'status.cancelled', fallback: 'Đã hủy' },

  warning: { color: 'warning', labelKey: 'status.warning', fallback: 'Cảnh báo' },
  error: { color: 'error', labelKey: 'status.error', fallback: 'Lỗi' },
  failed: { color: 'error', labelKey: 'status.failed', fallback: 'Thất bại' },
  exception: { color: 'error', labelKey: 'status.exception', fallback: 'Ngoại lệ' },
  disconnected: { color: 'error', labelKey: 'status.disconnected', fallback: 'Mất kết nối' },
};

export function getStatusMeta(status: string | null | undefined): StatusMeta {
  if (!status) return { color: 'default', labelKey: '', fallback: '-' };
  const key = status.toLowerCase();
  return META[key] ?? { color: 'default', labelKey: '', fallback: status };
}
