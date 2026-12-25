import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseApiService } from '@fe/core-http';
import {
  AiChatSendRequest,
  AiChatSendResult,
  AiChatSession,
  AiChatThread,
  AiWidgetCommentary,
  ChatContextType,
  EffectiveAiInfo,
} from './models';

@Injectable({ providedIn: 'root' })
export class AiApiService extends BaseApiService {
  protected readonly basePath = '';

  getThread(params: {
    contextType: ChatContextType;
    contextKey: string;
    threadId?: string | null;
    subTenantId?: string | null;
    departmentCode?: string | null;
  }): Observable<AiChatThread> {
    return this.get<AiChatThread>('/api/ai/chat/thread', {
      contextType: params.contextType,
      contextKey: params.contextKey,
      threadId: params.threadId ?? undefined,
      subTenantId: params.subTenantId ?? undefined,
      departmentCode: params.departmentCode ?? undefined,
    });
  }

  listSessions(contextType: ChatContextType = 'dashboard'): Observable<AiChatSession[]> {
    return this.get<AiChatSession[]>('/api/ai/chat/sessions', { contextType });
  }

  deleteSession(threadId: string): Observable<boolean> {
    return this.delete<boolean>(`/api/ai/chat/sessions/${threadId}`);
  }

  send(body: AiChatSendRequest): Observable<AiChatSendResult> {
    return this.post<AiChatSendResult>('/api/ai/chat', body);
  }

  getCommentary(params: {
    widgetKey: string;
    period?: string;
    subTenantId?: string | null;
    departmentCode?: string | null;
  }): Observable<AiWidgetCommentary | null> {
    return this.get<AiWidgetCommentary | null>('/api/ai/commentary', {
      widgetKey: params.widgetKey,
      period: params.period ?? undefined,
      subTenantId: params.subTenantId ?? undefined,
      departmentCode: params.departmentCode ?? undefined,
    });
  }

  effectiveConfig(params: { subTenantId?: string | null; departmentCode?: string | null } = {}): Observable<EffectiveAiInfo> {
    return this.get<EffectiveAiInfo>('/api/agents/effective', {
      subTenantId: params.subTenantId ?? undefined,
      departmentCode: params.departmentCode ?? undefined,
    });
  }
}
