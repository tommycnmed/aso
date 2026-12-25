import { mockPaginate, registerMockEndpoint } from '@fe/core-http';
import { AuditLog } from './models';

export const MOCK_TENANT_AUDIT: AuditLog[] = [
  { id: 'ta-1', tenantId: 'tenant-cn', subTenantId: 'sub-cn-a', actor: 'lan.nguyen@cnmed.example', actorRole: 'department_manager', action: 'user.create', target: 'u-2', result: 'success', detail: 'Thêm thành viên Marketing', createdAt: '2026-09-05T09:00:00Z' },
  { id: 'ta-2', tenantId: 'tenant-cn', subTenantId: 'sub-cn-a', actor: 'admin@cnmed.example', actorRole: 'tenant_admin', action: 'connection.sync', target: 'conn-tiktok-hn', result: 'success', detail: 'Đồng bộ TikTok Hà Nội', createdAt: '2026-09-05T06:00:00Z' },
  { id: 'ta-3', tenantId: 'tenant-cn', subTenantId: 'sub-cn-b', actor: 'admin@cnmed.example', actorRole: 'tenant_admin', action: 'connection.error', target: 'conn-tiktok-hcm', result: 'failed', detail: 'Token hết hạn', createdAt: '2026-09-04T18:00:00Z' },
  { id: 'ta-4', tenantId: 'tenant-cn', subTenantId: 'sub-cn-a', actor: 'agent-mkt', actorRole: 'agent', action: 'approval.request', target: 'appr-001', result: 'success', detail: 'Đề xuất tăng ngân sách campaign', createdAt: '2026-09-04T09:30:00Z' },
  { id: 'ta-5', tenantId: 'tenant-cn', subTenantId: 'sub-cn-a', actor: 'hoa.le@cnmed.example', actorRole: 'department_manager', action: 'annotation.create', target: 'prod-101', result: 'success', detail: 'Nhận xét dữ liệu sản phẩm', createdAt: '2026-09-03T16:45:00Z' },
  { id: 'ta-6', tenantId: 'tenant-cn', subTenantId: 'sub-cn-a', actor: 'admin@cnmed.example', actorRole: 'tenant_admin', action: 'report.schedule.update', target: 'rep-1', result: 'success', detail: 'Đổi giờ gửi báo cáo', createdAt: '2026-09-02T08:15:00Z' },
];

let registered = false;

export function registerAuditMockApi(): void {
  if (registered) return;
  registered = true;

  registerMockEndpoint('GET', '/api/audit-logs', (req) => {
    const filter = (l: AuditLog, search: string) =>
      l.actor.toLowerCase().includes(search) ||
      l.action.toLowerCase().includes(search) ||
      l.target.toLowerCase().includes(search);
    return mockPaginate(MOCK_TENANT_AUDIT, req.params, filter);
  });
}

registerAuditMockApi();