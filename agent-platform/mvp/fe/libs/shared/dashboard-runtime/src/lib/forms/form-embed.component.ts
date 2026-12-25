import { ChangeDetectionStrategy, Component, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { NzAlertModule } from 'ng-zorro-antd/alert';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzSkeletonModule } from 'ng-zorro-antd/skeleton';
import { apiErrorOf } from '@fe/core-http';
import { FORM_API, FormApiService, newIdempotencyKey } from './form-api.service';
import { FormContext } from './form-logic';
import { FormSubmitResult, PublicForm } from './form-models';
import { FormRendererComponent } from './form-renderer.component';

@Component({
  selector: 'fe-dd-form-embed',
  standalone: true,
  imports: [FormRendererComponent, NzAlertModule, NzButtonModule, NzSkeletonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="fe-fe">
      @if (loading()) {
        <nz-skeleton [nzActive]="true" [nzParagraph]="{ rows: 4 }" />
      } @else if (error()) {
        <nz-alert nzType="warning" nzShowIcon [nzMessage]="error()!" />
      } @else if (form(); as f) {
        @if (showTitle()) {
          <h3 class="fe-fe__title">{{ f.name }}</h3>
        }
        @if (!f.canSubmit) {
          <nz-alert class="fe-fe__alert" nzType="info" nzShowIcon [nzMessage]="f.reason || 'Bạn không gửi được form này.'" />
        }
        @if (formErrors().length > 0) {
          <nz-alert class="fe-fe__alert" nzType="error" nzShowIcon [nzMessage]="formErrors().join(' ')" />
        }
        @for (k of [resetToken()]; track k) {
          <fe-dd-form-renderer [definition]="f.definition" [context]="context()" [readonly]="!f.canSubmit || preview()" [formCode]="f.code" />
        }
        @if (f.canSubmit && !preview()) {
          <div class="fe-fe__actions">
            <button nz-button nzType="primary" [nzLoading]="saving()" (click)="save()">{{ f.submitLabel || 'Gửi' }}</button>
          </div>
        }
      }
    </section>
  `,
  styles: [`
    :host { display: block; height: 100%; }
    .fe-fe { height: 100%; overflow-y: auto; padding: 12px 16px; background: var(--fe-surface, #fff); border: 1px solid var(--fe-border, #f0f0f0);
      border-radius: 8px; box-sizing: border-box; }
    .fe-fe__title { margin: 0 0 8px; font-size: 14px; font-weight: 600; }
    .fe-fe__alert { margin-bottom: 10px; }
    .fe-fe__actions { display: flex; justify-content: flex-end; }
  `],
})
export class FormEmbedComponent {
  private readonly api = inject(FORM_API, { optional: true }) ?? inject(FormApiService);
  private readonly message = inject(NzMessageService);

  readonly formRef = input.required<string>();
  readonly context = input<FormContext>({});
  readonly showTitle = input(true);
  readonly preview = input(false);
  readonly sourceDashboard = input<string | null>(null);
  readonly submitted = output<FormSubmitResult>();

  protected readonly form = signal<PublicForm | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly formErrors = signal<string[]>([]);
  protected readonly resetToken = signal(0);
  private idempotencyKey = newIdempotencyKey();
  private readonly renderer = viewChild(FormRendererComponent);

  constructor() {
    effect(() => {
      const ref = this.formRef();
      untracked(() => this.load(ref));
    });
  }

  private load(ref: string): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.getForm(ref).subscribe({
      next: (f) => {
        this.form.set(f);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(apiErrorOf(err)?.message || 'Không mở được form.');
      },
    });
  }

  protected save(): void {
    const f = this.form();
    const renderer = this.renderer();
    if (!f || !renderer || this.saving()) return;
    this.formErrors.set([]);
    if (!renderer.validate()) return;
    this.saving.set(true);
    this.api.submit(f.code, { mode: 'create', values: renderer.submitValues(), sourceDashboard: this.sourceDashboard() }, this.idempotencyKey).subscribe({
      next: (result) => {
        this.saving.set(false);
        this.message.success(f.successMessage || 'Đã gửi.');
        this.idempotencyKey = newIdempotencyKey();
        this.resetToken.update((k) => k + 1);
        this.submitted.emit(result);
      },
      error: (err: unknown) => {
        this.saving.set(false);
        const e = apiErrorOf(err);
        const unplaced = renderer.applyServerErrors(e?.errors ?? []);
        this.formErrors.set(unplaced.length > 0 ? unplaced : e?.errors?.length ? [] : [e?.message || 'Không gửi được.']);
      },
    });
  }
}
