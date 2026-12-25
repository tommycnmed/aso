import {
  MockHttpError,
  mockPaginate,
  nextMockId,
  nowIso,
  pathParams,
  registerMockEndpoint,
} from '@fe/core-http';
import { Agent, AgentStatus, AgentTeamNode } from './models';

export const MOCK_AGENTS: Agent[] = [
  {
    id: 'agent-ceo',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
    name: 'CEO Agent',
    role: 'CEO',
    provider: 'openai',
    model: 'gpt-4o',
    status: 'active',
    scope: 'Toàn bộ tổ chức',
    systemInstruction: 'Điều phối toàn bộ đội agent, tổng hợp báo cáo điều hành, phát hiện bất thường.',
    tools: ['report_builder', 'exception_detector', 'approval_router'],
    dataSources: ['dashboard_kpis', 'all_departments'],
    knowledgeBaseIds: ['kb-policy'],
    schedule: '06:00 hằng ngày',
    createdAt: '2026-02-01T08:00:00Z',
  },
  {
    id: 'agent-mkt',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
    name: 'Agent Marketing',
    role: 'Marketing',
    departmentId: 'dept-marketing',
    provider: 'openai',
    model: 'gpt-4o-mini',
    status: 'active',
    scope: 'Phòng Marketing',
    systemInstruction: 'Phân tích hiệu quả campaign, đề xuất tối ưu ngân sách, cảnh báo ROAS thấp.',
    tools: ['campaign_manager', 'tiktok_analytics', 'content_planner'],
    dataSources: ['campaigns', 'products'],
    knowledgeBaseIds: ['kb-marketing'],
    schedule: '07:00 hằng ngày',
    createdAt: '2026-02-05T08:00:00Z',
  },
  {
    id: 'agent-sales',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
    name: 'Agent Sales/Affiliate',
    role: 'Sales / Affiliate',
    departmentId: 'dept-sales',
    provider: 'openai',
    model: 'gpt-4o-mini',
    status: 'paused',
    scope: 'Phòng Sales',
    systemInstruction: 'Theo dõi creator/affiliate, tính hoa hồng, cảnh báo creator lỗ.',
    tools: ['affiliate_tracker', 'creator_db', 'commission_calc'],
    dataSources: ['creators', 'orders'],
    knowledgeBaseIds: ['kb-sales'],
    createdAt: '2026-02-08T08:00:00Z',
  },
  {
    id: 'agent-ops',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
    name: 'Agent Vận hành',
    role: 'Vận hành',
    departmentId: 'dept-operations',
    provider: 'anthropic',
    model: 'claude-sonnet',
    status: 'active',
    scope: 'Phòng Vận hành',
    systemInstruction: 'Giám sát đồng bộ dữ liệu, xử lý exception, đề xuất task.',
    tools: ['order_sync', 'inventory', 'exception_detector'],
    dataSources: ['connections', 'orders'],
    knowledgeBaseIds: ['kb-ops'],
    schedule: '08:00 hằng ngày',
    createdAt: '2026-02-10T08:00:00Z',
  },
  {
    id: 'agent-fin',
    tenantId: 'tenant-cn',
    subTenantId: 'sub-cn-a',
    name: 'Agent Tài chính',
    role: 'Tài chính',
    departmentId: 'dept-finance',
    provider: 'anthropic',
    model: 'claude-sonnet',
    status: 'draft',
    scope: 'Phòng Tài chính',
    systemInstruction: 'Tính toán chi phí, phân bổ ngân sách, báo cáo lợi nhuận.',
    tools: ['payout_calc', 'cost_allocator'],
    dataSources: ['campaigns', 'orders'],
    knowledgeBaseIds: ['kb-finance'],
    createdAt: '2026-03-01T08:00:00Z',
  },
];

function buildTeamTree(): AgentTeamNode[] {
  const ceo = MOCK_AGENTS.find((a) => a.role === 'CEO');
  const deptAgents = MOCK_AGENTS.filter((a) => a.role !== 'CEO');
  const byDept = new Map<string, AgentTeamNode>();
  for (const a of deptAgents) {
    const key = a.departmentId ?? a.role;
    if (!byDept.has(key)) {
      byDept.set(key, { id: `dept-${key}`, name: a.role, type: 'department', children: [] });
    }
    byDept.get(key)?.children?.push({ id: a.id, name: a.name, type: 'department' });
  }
  return [
    {
      id: 'ceo',
      name: ceo?.name ?? 'CEO Agent',
      type: 'ceo',
      children: [...byDept.values()],
    },
  ];
}

let registered = false;

export function registerAgentMockApi(): void {
  if (registered) return;
  registered = true;

  registerMockEndpoint('GET', '/api/tenant/agents', (req) => {
    const filter = (a: Agent, search: string) =>
      a.name.toLowerCase().includes(search) || a.role.toLowerCase().includes(search);
    return mockPaginate(MOCK_AGENTS, req.params, filter);
  });

  registerMockEndpoint('GET', '/api/tenant/agents/tree', () => buildTeamTree());

  registerMockEndpoint('POST', '/api/tenant/agents', (req) => {
    const body = req.body as Partial<Agent>;
    if (!body?.name) throw new MockHttpError('Tên agent là bắt buộc');
    const agent: Agent = {
      id: nextMockId('agent'),
      tenantId: 'tenant-cn',
      subTenantId: body.subTenantId ?? 'sub-cn-a',
      name: body.name,
      role: body.role ?? 'Marketing',
      departmentId: body.departmentId,
      provider: body.provider ?? 'openai',
      model: body.model ?? 'gpt-4o-mini',
      status: 'active',
      scope: body.scope ?? 'Phòng ban',
      systemInstruction: body.systemInstruction ?? '',
      tools: body.tools ?? [],
      dataSources: body.dataSources ?? [],
      knowledgeBaseIds: body.knowledgeBaseIds ?? [],
      schedule: body.schedule,
      createdAt: nowIso(),
    };
    MOCK_AGENTS.unshift(agent);
    return agent;
  });

  registerMockEndpoint('PUT', '/api/tenant/agents/:id', (req) => {
    const { id } = pathParams('/api/tenant/agents/:id', req.url);
    const idx = MOCK_AGENTS.findIndex((a) => a.id === id);
    if (idx < 0) throw new MockHttpError('Không tìm thấy agent', 404, 'NOT_FOUND');
    MOCK_AGENTS[idx] = { ...MOCK_AGENTS[idx], ...(req.body as Partial<Agent>) };
    return MOCK_AGENTS[idx];
  });

  registerMockEndpoint('PATCH', '/api/tenant/agents/:id/status', (req) => {
    const { id } = pathParams('/api/tenant/agents/:id/status', req.url);
    const agent = MOCK_AGENTS.find((a) => a.id === id);
    if (!agent) throw new MockHttpError('Không tìm thấy agent', 404, 'NOT_FOUND');
    agent.status = (req.body as { status: AgentStatus }).status;
    return agent;
  });
}

registerAgentMockApi();