import { DatePipe } from '@angular/common';
import { Component, ElementRef, ViewChild, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../ai-api.service';
import {
  AiChatMessage,
  AiChatSession,
  AiWidgetCommentary,
  ChatContextType,
  EffectiveAiInfo,
  WidgetSnapshot,
} from '../models';

@Component({
  selector: 'fe-ai-chat-panel',
  standalone: true,
  imports: [DatePipe, FormsModule, NzButtonModule, NzIconModule, NzInputModule, NzSpinModule],
  templateUrl: './ai-chat-panel.component.html',
  styleUrl: './ai-chat-panel.component.scss',
  host: {
    '[class.fe-ai-tall-host]': 'variant() === "drawer"',
  },
})
export class AiChatPanelComponent {
  private readonly api = inject(AiApiService);
  private readonly router = inject(Router);

  readonly mode = input<ChatContextType>('widget');

  readonly contextKey = input.required<string>();

  readonly title = input('');

  readonly variant = input<'popover' | 'drawer'>('popover');

  readonly snapshot = input<WidgetSnapshot | null>(null);

  readonly period = input<string>('30d');
  readonly subTenantId = input<string | null>(null);
  readonly departmentCode = input<string | null>(null);

  protected readonly messages = signal<AiChatMessage[]>([]);
  protected readonly commentary = signal<AiWidgetCommentary | null>(null);

  protected readonly aiInfo = signal<EffectiveAiInfo | null>(null);

  protected readonly sessions = signal<AiChatSession[]>([]);

  protected readonly currentThreadId = signal<string | null>(null);

  protected readonly loadingThread = signal(false);
  protected readonly sessionsLoading = signal(false);
  protected readonly commentaryLoading = signal(false);
  protected readonly sending = signal(false);
  protected readonly error = signal<string | null>(null);
  protected draft = '';

  @ViewChild('scrollHost') private scrollHost?: ElementRef<HTMLElement>;

  private loadSeq = 0;

  constructor() {
    effect(() => {
      const mode = this.mode();
      const key = this.contextKey();
      const period = this.period();
      const subTenantId = this.subTenantId();
      const departmentCode = this.departmentCode();
      void this.reload(mode, key, period, subTenantId, departmentCode);
      this.loadAiInfo(subTenantId, departmentCode);
    });
  }

  private loadAiInfo(subTenantId: string | null, departmentCode: string | null): void {
    this.api
      .effectiveConfig({ subTenantId, departmentCode })
      .subscribe({ next: (info) => this.aiInfo.set(info), error: () => this.aiInfo.set(null) });
  }

  protected get suggestions(): string[] {
    return this.mode() === 'dashboard'
      ? ['Tóm tắt tình hình kinh doanh', 'Vấn đề nào nghiêm trọng nhất?', 'Đề xuất ưu tiên tuần này']
      : ['Giải thích chỉ số này', 'Vì sao biến động?', 'Đề xuất hành động'];
  }

  protected get isDashboard(): boolean {
    return this.mode() === 'dashboard';
  }

  protected newChat(): void {
    this.loadSeq++;
    this.currentThreadId.set(null);
    this.messages.set([]);
    this.error.set(null);
  }

  protected selectSession(session: AiChatSession): void {
    if (session.threadId === this.currentThreadId()) return;
    const seq = ++this.loadSeq;
    this.loadingThread.set(true);
    this.error.set(null);
    void this.loadSession(session.threadId, seq).finally(() => {
      if (seq === this.loadSeq) this.loadingThread.set(false);
    });
  }

  protected removeSession(session: AiChatSession, event: Event): void {
    event.stopPropagation();
    this.api.deleteSession(session.threadId).subscribe({
      next: () => {
        this.sessions.update((list) => list.filter((s) => s.threadId !== session.threadId));
        if (this.currentThreadId() !== session.threadId) return;
        const next = this.sessions()[0];
        if (next) this.selectSession(next);
        else this.newChat();
      },
      error: (err: unknown) =>
        this.error.set(err instanceof Error ? err.message : 'Không xóa được cuộc trò chuyện.'),
    });
  }

  protected useSuggestion(text: string): void {
    this.draft = text;
    this.send();
  }

  protected onEnter(event: Event): void {
    const keyboard = event as KeyboardEvent;
    if (keyboard.shiftKey) return;
    event.preventDefault();
    this.send();
  }

  protected send(): void {
    const message = this.draft.trim();
    if (!message || this.sending()) return;

    this.sending.set(true);
    this.error.set(null);

    this.api
      .send({
        contextType: this.mode(),
        contextKey: this.contextKey(),
        threadId: this.currentThreadId(),
        period: this.period(),
        subTenantId: this.subTenantId(),
        departmentCode: this.departmentCode(),
        snapshot: this.snapshot() ?? undefined,
        message,
      })
      .subscribe({
        next: (res) => {
          this.draft = '';
          this.sending.set(false);
          this.currentThreadId.set(res.threadId);
          this.messages.update((list) => [...list, res.userMessage, res.assistantMessage]);
          this.scrollToBottom();
          if (this.isDashboard) void this.refreshSessions();
        },
        error: (err: unknown) => {
          this.sending.set(false);
          this.error.set(err instanceof Error ? err.message : 'Không gửi được câu hỏi — vui lòng thử lại.');
        },
      });
  }

  protected openReport(reportId: string | null | undefined): void {
    if (!reportId) return;
    void this.router.navigate(['/reports'], { queryParams: { open: reportId } });
  }

  private async reload(
    mode: ChatContextType,
    key: string,
    period: string,
    subTenantId: string | null,
    departmentCode: string | null,
  ): Promise<void> {
    const seq = ++this.loadSeq;
    this.error.set(null);

    if (mode === 'dashboard') {
      this.commentary.set(null);
      this.commentaryLoading.set(false);
      await this.reloadSessions(seq);
      return;
    }

    this.loadingThread.set(true);
    this.commentaryLoading.set(true);
    try {
      const thread = await firstValueFrom(
        this.api.getThread({ contextType: mode, contextKey: key, subTenantId, departmentCode }),
      );
      if (seq !== this.loadSeq) return;
      this.messages.set(thread.messages ?? []);
      this.scrollToBottom();
    } catch {
      if (seq === this.loadSeq) this.messages.set([]);
    } finally {
      if (seq === this.loadSeq) this.loadingThread.set(false);
    }

    try {
      const commentary = await firstValueFrom(
        this.api.getCommentary({ widgetKey: key, period, subTenantId, departmentCode }),
      );
      if (seq === this.loadSeq) this.commentary.set(commentary);
    } catch {
      if (seq === this.loadSeq) this.commentary.set(null);
    } finally {
      if (seq === this.loadSeq) this.commentaryLoading.set(false);
    }
  }

  private async reloadSessions(seq: number): Promise<void> {
    this.sessionsLoading.set(true);
    this.loadingThread.set(true);
    try {
      const sessions = await firstValueFrom(this.api.listSessions('dashboard'));
      if (seq !== this.loadSeq) return;
      this.sessions.set(sessions);

      const wanted = this.currentThreadId();
      const target = wanted && sessions.some((s) => s.threadId === wanted)
        ? wanted
        : sessions[0]?.threadId ?? null;

      if (!target) {
        this.currentThreadId.set(null);
        this.messages.set([]);
        return;
      }
      await this.loadSession(target, seq);
    } catch {
      if (seq === this.loadSeq) {
        this.sessions.set([]);
        this.messages.set([]);
      }
    } finally {
      if (seq === this.loadSeq) {
        this.sessionsLoading.set(false);
        this.loadingThread.set(false);
      }
    }
  }

  private async loadSession(threadId: string, seq: number): Promise<void> {
    try {
      const thread = await firstValueFrom(
        this.api.getThread({ contextType: 'dashboard', contextKey: 'dashboard', threadId }),
      );
      if (seq !== this.loadSeq) return;
      this.currentThreadId.set(thread.threadId);
      this.messages.set(thread.messages ?? []);
      this.scrollToBottom();
    } catch {
      if (seq === this.loadSeq) this.messages.set([]);
    }
  }

  private async refreshSessions(): Promise<void> {
    try {
      const sessions = await firstValueFrom(this.api.listSessions('dashboard'));
      this.sessions.set(sessions);
    } catch {
      return;
    }
  }

  private scrollToBottom(): void {
    setTimeout(() => {
      const host = this.scrollHost?.nativeElement;
      if (host) host.scrollTop = host.scrollHeight;
    });
  }
}
