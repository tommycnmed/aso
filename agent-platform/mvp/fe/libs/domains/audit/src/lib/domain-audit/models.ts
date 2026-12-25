export interface AuditLog {
  id: string;
  tenantId?: string;
  subTenantId?: string;
  actor: string;
  actorRole?: string;
  action: string;
  target: string;
  result: 'success' | 'failed';
  detail?: string;
  createdAt: string;
}

export interface AuditLogDetail extends AuditLog {
  plane: string;
  actorType: string;
  actorId: string;
  resourceType?: string;
  resourceId?: string;
  ipAddress?: string;
  userAgent?: string;
  requestId?: string;
  correlationId?: string;
  inputData?: Record<string, unknown>;
  outputData?: Record<string, unknown>;
  changes?: Record<string, unknown>;
  occurredAt: string;
}