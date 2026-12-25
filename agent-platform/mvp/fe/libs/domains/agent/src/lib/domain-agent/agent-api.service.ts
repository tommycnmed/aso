import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BaseApiService } from '@fe/core-http';
import {
  Agent,
  AgentStatus,
  AgentTeam,
  AgentTeamUpsert,
  AgentUpsert,
  AiConnection,
  AiConnectionTestResult,
  AiConnectionUpsert,
  AiProviderPreset,
  EffectiveAiConfig,
  SubTenantLite,
} from './models';

@Injectable({ providedIn: 'root' })
export class AgentApiService extends BaseApiService {
  protected readonly basePath = '';

  catalog(): Observable<AiProviderPreset[]> {
    return this.get<AiProviderPreset[]>('/api/agents/catalog');
  }

  listConnections(params: { subTenantId?: string | null; departmentCode?: string | null } = {}): Observable<AiConnection[]> {
    return this.get<AiConnection[]>('/api/agents/connections', {
      subTenantId: params.subTenantId ?? undefined,
      departmentCode: params.departmentCode ?? undefined,
    });
  }

  createConnection(body: AiConnectionUpsert): Observable<string> {
    return this.post<string>('/api/agents/connections', body);
  }

  updateConnection(id: string, body: AiConnectionUpsert): Observable<boolean> {
    return this.put<boolean>(`/api/agents/connections/${id}`, body);
  }

  deleteConnection(id: string): Observable<boolean> {
    return this.delete<boolean>(`/api/agents/connections/${id}`);
  }

  testConnection(id: string): Observable<AiConnectionTestResult> {
    return this.post<AiConnectionTestResult>(`/api/agents/connections/${id}/test`);
  }

  listTeams(params: { subTenantId?: string | null; departmentCode?: string | null } = {}): Observable<AgentTeam[]> {
    return this.get<AgentTeam[]>('/api/agents/teams', {
      subTenantId: params.subTenantId ?? undefined,
      departmentCode: params.departmentCode ?? undefined,
    });
  }

  createTeam(body: AgentTeamUpsert): Observable<string> {
    return this.post<string>('/api/agents/teams', body);
  }

  updateTeam(id: string, body: AgentTeamUpsert): Observable<boolean> {
    return this.put<boolean>(`/api/agents/teams/${id}`, body);
  }

  deleteTeam(id: string): Observable<boolean> {
    return this.delete<boolean>(`/api/agents/teams/${id}`);
  }

  listAgents(params: { teamId?: string | null; subTenantId?: string | null; departmentCode?: string | null } = {}): Observable<Agent[]> {
    return this.get<Agent[]>('/api/agents', {
      teamId: params.teamId ?? undefined,
      subTenantId: params.subTenantId ?? undefined,
      departmentCode: params.departmentCode ?? undefined,
    });
  }

  createAgent(body: AgentUpsert): Observable<string> {
    return this.post<string>('/api/agents', body);
  }

  updateAgent(id: string, body: AgentUpsert): Observable<boolean> {
    return this.put<boolean>(`/api/agents/${id}`, body);
  }

  deleteAgent(id: string): Observable<boolean> {
    return this.delete<boolean>(`/api/agents/${id}`);
  }

  setAgentStatus(id: string, status: AgentStatus): Observable<boolean> {
    return this.post<boolean>(`/api/agents/${id}/status`, { status });
  }

  getEffective(params: { subTenantId?: string | null; departmentCode?: string | null } = {}): Observable<EffectiveAiConfig> {
    return this.get<EffectiveAiConfig>('/api/agents/effective', {
      subTenantId: params.subTenantId ?? undefined,
      departmentCode: params.departmentCode ?? undefined,
    });
  }

  listSubTenants(): Observable<SubTenantLite[]> {
    return this.getPaged<SubTenantLite>('/api/sub-tenants', { pageNumber: 1, pageSize: 100 }).pipe(
      map((result) => result.items),
    );
  }
}