export type ChatContextType = 'widget' | 'dashboard';

export interface WidgetSnapshotScope {
  tenantId?: string;
  subTenantId?: string | null;
  departmentCode?: string | null;
}

export interface WidgetSnapshot {
  widgetKey: string;
  title: string;
  widgetType: 'kpi' | 'line' | 'bar' | 'doughnut' | 'table' | 'list' | 'panel';
  period: string;
  scope: WidgetSnapshotScope;
  generatedAt: string;
  data: unknown;
}

export interface AiChatMessage {
  id: string;
  role: string;
  content: string;
  snapshotAtUtc?: string | null;
  model?: string | null;
  providerCode?: string | null;
  reportId?: string | null;
  createdAt: string;
}

export interface AiChatThread {
  threadId: string | null;
  contextType: ChatContextType;
  contextKey: string;
  subTenantId?: string | null;
  departmentCode?: string | null;
  lastMessageAtUtc?: string | null;
  messages: AiChatMessage[];
}

export interface AiChatSendResult {
  threadId: string;
  userMessage: AiChatMessage;
  assistantMessage: AiChatMessage;
}

export interface AiWidgetCommentary {
  widgetKey: string;
  subTenantId?: string | null;
  departmentCode?: string | null;
  periodType: string;
  commentary: string;
  model?: string | null;
  snapshotAtUtc?: string | null;
  generatedAtUtc: string;
}

export interface EffectiveAiInfo {
  isConfigured: boolean;
  source: string;
  sourceLabel: string;
  providerCode?: string | null;
  providerName?: string | null;
  protocol?: string | null;
  model?: string | null;
  connectionId?: string | null;
  connectionLabel?: string | null;
  subTenantId?: string | null;
  departmentCode?: string | null;
  departmentLabel?: string | null;
}

export interface AiChatSession {
  threadId: string;
  title?: string | null;
  contextType: ChatContextType;
  contextKey: string;
  subTenantId?: string | null;
  departmentCode?: string | null;
  lastMessageAtUtc?: string | null;
  messageCount: number;
  createdAt: string;
}

export interface AiChatSendRequest {
  contextType: ChatContextType;
  contextKey: string;
  threadId?: string | null;
  period?: string;
  subTenantId?: string | null;
  departmentCode?: string | null;
  snapshot?: unknown;
  message: string;
}
