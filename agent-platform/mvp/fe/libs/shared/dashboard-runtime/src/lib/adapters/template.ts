import DOMPurify from 'dompurify';
import Mustache from 'mustache';
import { formatValue } from '../format';
import { TabularResult } from '../models';

export interface TemplateContext {
  value: unknown;
  rows: Record<string, unknown>[];
  total: number;
  [key: string]: unknown;
}

const PIPES = ['money', 'number', 'percent', 'date', 'datetime', 'compact'] as const;
type Pipe = (typeof PIPES)[number];

const FORMAT_OF: Record<Pipe, string> = {
  money: 'money:VND',
  number: 'number:2',
  percent: 'percent:1',
  date: 'date',
  datetime: 'datetime',
  compact: 'money:VND:compact',
};

export const templateKey = (key: string) => key.replace(/[^\p{L}\p{N}_]/gu, '_');

export function buildTemplateContext(result: TabularResult | null, extra: Record<string, unknown> = {}): TemplateContext {
  const columns = result?.columns ?? [];
  const rows = (result?.rows ?? []).map((row) =>
    Object.fromEntries(columns.map((c, i) => [templateKey(c.key), row[i]])),
  );
  return { value: result?.rows[0]?.[0] ?? null, rows, total: result?.total ?? rows.length, ...extra };
}

function expandPipes(template: string): string {
  return template.replace(/\{\{\s*([\p{L}\p{N}_.]+)\s*\|\s*([a-z]+)\s*\}\}/gu, (match, path: string, pipe: string) =>
    (PIPES as readonly string[]).includes(pipe) ? `{{#${pipe}}}{{${path}}}{{/${pipe}}}` : match,
  );
}

function withHelpers(context: TemplateContext): TemplateContext {
  const helpers = Object.fromEntries(
    PIPES.map((pipe) => [
      pipe,
      () => (text: string, render: (t: string) => string) => {
        const raw = render(text).trim();
        const n = Number(raw);
        return formatValue(raw === '' ? null : Number.isNaN(n) ? raw : n, FORMAT_OF[pipe]);
      },
    ]),
  );
  return { ...context, ...helpers };
}

export function renderTemplate(template: string, context: TemplateContext): string {
  const html = Mustache.render(expandPipes(template ?? ''), withHelpers(context));
  return sanitizeHtml(html);
}

let hooked = false;

function ensureHooks(): void {
  if (hooked) return;
  hooked = true;
  DOMPurify.addHook('afterSanitizeAttributes', (node) => {
    if (node.tagName === 'A' && node.getAttribute('target')) {
      if (node.getAttribute('target') !== '_blank') node.removeAttribute('target');
      else node.setAttribute('rel', 'noopener noreferrer');
    }
  });
}

export function sanitizeHtml(html: string): string {
  ensureHooks();
  return DOMPurify.sanitize(html, {
    FORBID_TAGS: ['script', 'style', 'iframe', 'object', 'embed', 'form', 'input', 'button', 'textarea', 'select', 'link', 'meta', 'base'],
    FORBID_ATTR: ['srcdoc', 'formaction'],
    ADD_ATTR: ['target'],
    ADD_URI_SAFE_ATTR: ['target'],
    ALLOW_DATA_ATTR: false,
    ALLOWED_URI_REGEXP: /^(?:https?:|mailto:|tel:|\/(?!\/)|#)/i,
  });
}
