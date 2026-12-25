import { ChangeDetectionStrategy, Component, EnvironmentInjector, inject, Injectable, Injector, OnInit, signal, viewChild } from '@angular/core';
import { map, Observable } from 'rxjs';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NZ_DRAWER_DATA, NzDrawerRef, NzDrawerService } from 'ng-zorro-antd/drawer';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalService } from 'ng-zorro-antd/modal';
import { NzSkeletonModule } from 'ng-zorro-antd/skeleton';
import { apiErrorOf } from '@fe/core-http';
import { FORM_API, FormApiService, newIdempotencyKey } from './form-api.service';
import { FormContext } from './form-logic';
import { FormDefinition, FormSubmitResult, isInputField, PublicForm } from './form-models';
import { FormRendererComponent } from './form-renderer.component';

export interface FormOpenRequest {
  form: string;
  mode?: 'create' | 'update';
  recordId?: string | null;
  prefill?: Record<string, unknown>;
  context?: FormContext;
  sourceDashboard?: string | null;
}

export function drawerWidth(definition: FormDefinition): number {
  return definition.fields.some((f) => f.type === 'repeater' || (isInputField(f) && f.width && f.width !== 'full')) ? 720 : 480;
}

@Component({
  selector: 'fe-dd-form-drawer',
  standalone: true,
  imports: [FormRendererComponent, NzAlertModule, NzButtonModule, NzSkeletonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="fe-fd">
      <div class="fe-fd__body">
        @if (loading()) {
          <nz-skeleton [nzActive]="true" [nzParagraph]="{ rows: 6 }" />
        } @else if (loadError()) {
          <nz-alert nzType="error" nzShowIcon [nzMessage]="loadError()!" />
        } @else if (form(); as f) {
          @if (f.description) {
            <p class="fe-fd__desc">{{ f.description }}</p>
          }
          @if (!f.canSubmit) {
            <nz-alert class="fe-fd__alert" nzType="warning" nzShowIcon [nzMessage]="f.reason || 'Bạn không gửi được form này.'" />
          }
          @if (formErrors().length > 0) {
            <nz-alert class="fe-fd__alert" nzType="error" nzShowIcon [nzMessage]="formErrors().join(' ')" />
          }
          <fe-dd-form-renderer [definition]="f.definition" [values]="f.values ?? null" [prefill]="request.prefill ?? null"
            [context]="request.context ?? {}" [readonly]="!f.canSubmit" [formCode]="f.code" />
        }
      </div>
      <footer class="fe-fd__foot">
        <button nz-button type="button" (click)="cancel()">Huỷ</button>
        @if (form()?.canSubmit) {
          <button nz-button nzType="primary" type="button" [nzLoading]="saving()" (click)="save()">{{ form()?.submitLabel || 'Lưu' }}</button>
        }
      </footer>
    </div>
  `,
  styles: [`
    :host { display: block; height: 100%; }
    .fe-fd { display: flex; flex-direction: column; height: 100%; }
    .fe-fd__body { flex: 1; overflow-y: auto; padding: 16px 24px; }
    .fe-fd__desc { margin: 0 0 12px; color: var(--fe-ink-muted, #595959); font-size: 13px; }
    .fe-fd__alert { margin-bottom: 12px; }
    .fe-fd__foot { display: flex; justify-content: flex-end; gap: 8px; padding: 10px 24px; border-top: 1px solid var(--fe-border, #f0f0f0);
      background: var(--fe-surface, #fff); }
  `],
})
export class FormDrawerComponent implements OnInit {
  private readonly api = inject(FORM_API, { optional: true }) ?? inject(FormApiService);
  private readonly drawerRef = inject(NzDrawerRef);
  private readonly message = inject(NzMessageService);
  private readonly modal = inject(NzModalService);
  protected readonly request = inject<{ request: FormOpenRequest }>(NZ_DRAWER_DATA).request;
  private readonly idempotencyKey = newIdempotencyKey();

  protected readonly form = signal<PublicForm | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly formErrors = signal<string[]>([]);
  private readonly renderer = viewChild(FormRendererComponent);

  get dirty(): boolean {
    return !this.saving() && !!this.renderer()?.dirty;
  }

  ngOnInit(): void {
    this.api.getForm(this.request.form, this.request.mode ?? 'create', this.request.recordId).subscribe({
      next: (f) => {
        this.form.set(f);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.loadError.set(apiErrorOf(err)?.message || 'Không mở được form.');
      },
    });
  }

  protected cancel(): void {
    if (!this.dirty) {
      this.drawerRef.close();
      return;
    }
    this.modal.confirm({
      nzTitle: 'Bỏ dữ liệu đang nhập?',
      nzContent: 'Form có thay đổi chưa lưu.',
      nzOkText: 'Bỏ thay đổi',
      nzOkDanger: true,
      nzCancelText: 'Tiếp tục nhập',
      nzOnOk: () => this.drawerRef.close(),
    });
  }

  protected save(): void {
    const f = this.form();
    const renderer = this.renderer();
    if (!f || !renderer || this.saving()) return;
    this.formErrors.set([]);
    if (!renderer.validate()) {
      this.message.warning('Kiểm tra lại các trường đánh dấu đỏ.');
      return;
    }
    this.saving.set(true);
    this.api.submit(f.code, {
      mode: f.mode,
      recordId: f.recordId,
      values: renderer.submitValues(),
      sourceDashboard: this.request.sourceDashboard ?? null,
    }, this.idempotencyKey).subscribe({
      next: (result) => {
        this.saving.set(false);
        this.message.success(f.successMessage || (f.mode === 'update' ? 'Đã cập nhật.' : 'Đã lưu.'));
        this.drawerRef.close(result);
      },
      error: (err: unknown) => {
        this.saving.set(false);
        const e = apiErrorOf(err);
        const unplaced = renderer.applyServerErrors(e?.errors ?? []);
        this.formErrors.set(unplaced.length > 0 ? unplaced : e?.errors?.length ? [] : [e?.message || 'Không lưu được.']);
      },
    });
  }
}

@Injectable({ providedIn: 'root' })
export class FormDrawerService {
  private readonly injector = Injector.create({ providers: [NzDrawerService, NzModalService], parent: inject(EnvironmentInjector) });
  private readonly drawer = this.injector.get(NzDrawerService);
  private readonly modal = this.injector.get(NzModalService);

  open(request: FormOpenRequest, title?: string, definition?: FormDefinition): Observable<FormSubmitResult | null> {
    const mobile = typeof window !== 'undefined' && window.innerWidth <= 768;
    let ref: NzDrawerRef<FormDrawerComponent, FormSubmitResult> | null = null;
    ref = this.drawer.create<FormDrawerComponent, { request: FormOpenRequest }, FormSubmitResult>({
      nzTitle: title ?? (request.mode === 'update' ? 'Cập nhật' : 'Nhập dữ liệu'),
      nzContent: FormDrawerComponent,
      nzData: { request },
      nzPlacement: 'right',
      nzWidth: mobile ? '100%' : definition ? drawerWidth(definition) : 560,
      nzBodyStyle: { padding: '0', height: '100%' },
      nzMaskClosable: false,
      nzOnCancel: () => new Promise<boolean>((resolve) => {
        const content = ref?.getContentComponent();
        if (!content?.dirty) return resolve(true);
        this.modal.confirm({
          nzTitle: 'Bỏ dữ liệu đang nhập?',
          nzContent: 'Form có thay đổi chưa lưu.',
          nzOkText: 'Bỏ thay đổi',
          nzOkDanger: true,
          nzCancelText: 'Tiếp tục nhập',
          nzOnOk: () => resolve(true),
          nzOnCancel: () => resolve(false),
        });
      }),
    });
    return ref.afterClose.pipe(map((result) => result ?? null));
  }
}
