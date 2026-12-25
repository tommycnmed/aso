export interface AiProviderModel {
  id: string;
  label: string;
}

export interface AiProviderPreset {
  code: string;
  displayName: string;
  protocol: string;
  baseUrl: string;
  docsUrl?: string | null;
  defaultModel?: string | null;
  apiKeyHint?: string | null;
  keyOptional: boolean;
  note?: string | null;
  models: AiProviderModel[];
}

export interface AiConnection {
  id: string;
  label: string;
  providerCode: string;
  providerName: string;
  subTenantId?: string | null;
  departmentCode?: string | null;
  scopeLabel: string;
  baseUrl: string;
  baseUrlOverride?: string | null;
  defaultModel?: string | null;
  apiKeyHint?: string | null;
  hasApiKey: boolean;
  isEnabled: boolean;
  isManageable: boolean;
  isInherited: boolean;
  lastTestedAtUtc?: string | null;
  lastTestStatus?: string | null;
  lastTestMessage?: string | null;
  createdAt: string;
}

export interface AiConnectionTestResult {
  success: boolean;
  latencyMs: number;
  model?: string | null;
  message: string;
}

export interface AiConnectionUpsert {
  label: string;
  providerCode: string;
  baseUrl?: string | null;
  apiKey?: string | null;
  defaultModel?: string | null;
  subTenantId?: string | null;
  departmentCode?: string | null;
  isEnabled?: boolean;
}

export type AgentStatus = 'active' | 'paused' | 'draft';

export interface AgentTeam {
  id: string;
  name: string;
  description?: string | null;
  subTenantId?: string | null;
  departmentCode?: string | null;
  departmentLabel: string;
  scopeLabel: string;
  providerConnectionId?: string | null;
  providerConnectionLabel?: string | null;
  model?: string | null;
  systemInstruction?: string | null;
  status: AgentStatus;
  agentCount: number;
  isManageable: boolean;
  createdAt: string;
}

export interface Agent {
  id: string;
  teamId: string;
  teamName: string;
  name: string;
  role: string;
  agentType: string;
  systemInstruction?: string | null;
  providerConnectionId?: string | null;
  providerConnectionLabel?: string | null;
  model?: string | null;
  status: AgentStatus;
  createdAt: string;
}

export interface AgentTeamUpsert {
  name: string;
  description?: string | null;
  subTenantId?: string | null;
  departmentCode?: string | null;
  providerConnectionId?: string | null;
  model?: string | null;
  systemInstruction?: string | null;
  status?: AgentStatus;
}

export interface AgentUpsert {
  teamId?: string;
  name: string;
  role?: string | null;
  agentType?: string | null;
  systemInstruction?: string | null;
  providerConnectionId?: string | null;
  model?: string | null;
  status?: AgentStatus;
}

export interface EffectiveAiConfig {
  isConfigured: boolean;
  source: string;
  sourceLabel: string;
  providerCode?: string | null;
  providerName?: string | null;
  protocol?: string | null;
  model?: string | null;
  connectionId?: string | null;
  connectionLabel?: string | null;
  teamId?: string | null;
  teamName?: string | null;
  agentId?: string | null;
  agentName?: string | null;
  subTenantId?: string | null;
  departmentCode?: string | null;
  departmentLabel?: string | null;
}

export interface SubTenantLite {
  id: string;
  name: string;
}

export const AGENT_STATUS_OPTIONS: { value: AgentStatus; label: string }[] = [
  { value: 'active', label: 'Hoạt động' },
  { value: 'paused', label: 'Tạm dừng' },
  { value: 'draft', label: 'Nháp' },
];

export const AGENT_TYPE_OPTIONS: { value: string; label: string }[] = [
  { value: 'assistant', label: 'Trợ lý hỏi đáp (ưu tiên trên dashboard)' },
  { value: 'department', label: 'Agent phòng ban' },
  { value: 'custom', label: 'Tùy chỉnh' },
];