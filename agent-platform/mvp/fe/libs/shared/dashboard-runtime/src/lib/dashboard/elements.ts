import { ElementType } from './dashboard-models';

export type ElementGroup = 'content' | 'layout' | 'control';

export type ElementPropertyKind = 'text' | 'textarea' | 'html' | 'number' | 'boolean' | 'select' | 'color' | 'image' | 'icon' | 'action' | 'tabs' | 'buttons';

export interface ElementProperty {
  key: string;
  label: string;
  kind: ElementPropertyKind;
  options?: { value: string; label: string }[];
  default?: unknown;
  hint?: string;
}

export interface ElementDefinition {
  type: ElementType;
  label: string;
  icon: string;
  group: ElementGroup;
  defaultSize: { w: number; h: number };
  defaults: Record<string, unknown>;
  properties: ElementProperty[];
}

const ALIGN = { key: 'align', label: 'Căn lề', kind: 'select' as const, default: 'left', options: [{ value: 'left', label: 'Trái' }, { value: 'center', label: 'Giữa' }, { value: 'right', label: 'Phải' }] };

export const ELEMENT_DEFINITIONS: ElementDefinition[] = [
  {
    type: 'label', label: 'Tiêu đề / Nhãn', icon: 'font-size', group: 'content', defaultSize: { w: 12, h: 2 },
    defaults: { text: 'Tiêu đề', level: 'h2' },
    properties: [
      { key: 'text', label: 'Nội dung', kind: 'text' },
      { key: 'level', label: 'Cỡ chữ', kind: 'select', default: 'h2', options: [{ value: 'h1', label: 'H1' }, { value: 'h2', label: 'H2' }, { value: 'h3', label: 'H3' }, { value: 'h4', label: 'H4' }, { value: 'body', label: 'Thường' }] },
      { key: 'color', label: 'Màu chữ', kind: 'color' },
      ALIGN,
    ],
  },
  {
    type: 'rich_text', label: 'Văn bản', icon: 'align-left', group: 'content', defaultSize: { w: 12, h: 4 },
    defaults: { html: '<p>Nội dung…</p>' },
    properties: [{ key: 'html', label: 'Nội dung', kind: 'html', hint: 'Đậm, nghiêng, danh sách, liên kết. Script bị loại bỏ.' }],
  },
  {
    type: 'banner', label: 'Banner', icon: 'picture', group: 'content', defaultSize: { w: 24, h: 5 },
    defaults: { title: 'Tiêu đề banner', description: '', overlayColor: '#0b2a5b', overlayOpacity: 0.45, align: 'left', buttons: [] },
    properties: [
      { key: 'imageUrl', label: 'Ảnh nền', kind: 'image' },
      { key: 'title', label: 'Tiêu đề', kind: 'text' },
      { key: 'description', label: 'Mô tả', kind: 'textarea' },
      { key: 'overlayColor', label: 'Màu lớp phủ', kind: 'color' },
      { key: 'overlayOpacity', label: 'Độ đậm lớp phủ (0–1)', kind: 'number', default: 0.45 },
      ALIGN,
      { key: 'buttons', label: 'Nút (tối đa 2)', kind: 'buttons' },
    ],
  },
  {
    type: 'image', label: 'Ảnh', icon: 'file-image', group: 'content', defaultSize: { w: 8, h: 6 },
    defaults: { fit: 'cover' },
    properties: [
      { key: 'url', label: 'Ảnh', kind: 'image' },
      { key: 'alt', label: 'Mô tả ảnh', kind: 'text' },
      { key: 'fit', label: 'Cách hiển thị', kind: 'select', default: 'cover', options: [{ value: 'cover', label: 'Lấp đầy' }, { value: 'contain', label: 'Vừa khung' }] },
      { key: 'action', label: 'Khi bấm', kind: 'action' },
    ],
  },
  {
    type: 'button', label: 'Nút bấm', icon: 'select', group: 'control', defaultSize: { w: 4, h: 2 },
    defaults: { label: 'Nút bấm', style: 'primary' },
    properties: [
      { key: 'label', label: 'Nhãn', kind: 'text' },
      { key: 'icon', label: 'Icon', kind: 'icon' },
      { key: 'style', label: 'Kiểu', kind: 'select', default: 'primary', options: [{ value: 'primary', label: 'Chính' }, { value: 'default', label: 'Thường' }, { value: 'dashed', label: 'Viền đứt' }, { value: 'link', label: 'Liên kết' }] },
      { key: 'block', label: 'Rộng hết khung', kind: 'boolean' },
      { key: 'action', label: 'Hành động', kind: 'action' },
    ],
  },
  {
    type: 'link', label: 'Liên kết', icon: 'link', group: 'control', defaultSize: { w: 4, h: 1 },
    defaults: { text: 'Xem chi tiết' },
    properties: [{ key: 'text', label: 'Chữ', kind: 'text' }, { key: 'action', label: 'Đích', kind: 'action' }],
  },
  {
    type: 'html', label: 'HTML tĩnh', icon: 'code', group: 'content', defaultSize: { w: 8, h: 4 },
    defaults: { html: '<div style="padding:8px">HTML</div>' },
    properties: [{ key: 'html', label: 'Mã HTML', kind: 'textarea', hint: 'Không chạy script; thuộc tính on* và javascript: bị loại bỏ.' }],
  },
  {
    type: 'iframe', label: 'Nhúng trang', icon: 'global', group: 'content', defaultSize: { w: 12, h: 10 },
    defaults: {},
    properties: [
      { key: 'url', label: 'Địa chỉ (https)', kind: 'text', hint: 'Chỉ domain trong danh sách cho phép (Lark, Google Docs/Sheets/Looker Studio, YouTube…).' },
      { key: 'title', label: 'Tiêu đề', kind: 'text' },
    ],
  },
  {
    type: 'icon', label: 'Icon', icon: 'smile', group: 'content', defaultSize: { w: 2, h: 2 },
    defaults: { icon: 'star', size: 32 },
    properties: [{ key: 'icon', label: 'Icon', kind: 'icon' }, { key: 'size', label: 'Cỡ (px)', kind: 'number', default: 32 }, { key: 'color', label: 'Màu', kind: 'color' }, ALIGN],
  },
  {
    type: 'divider', label: 'Đường kẻ', icon: 'line', group: 'layout', defaultSize: { w: 24, h: 1 },
    defaults: {},
    properties: [{ key: 'text', label: 'Chữ giữa đường kẻ', kind: 'text' }, { key: 'dashed', label: 'Nét đứt', kind: 'boolean' }],
  },
  {
    type: 'spacer', label: 'Khoảng trống', icon: 'column-height', group: 'layout', defaultSize: { w: 24, h: 1 },
    defaults: {},
    properties: [],
  },
  {
    type: 'section', label: 'Vùng (section)', icon: 'border-outer', group: 'layout', defaultSize: { w: 24, h: 8 },
    defaults: { title: 'Vùng', background: '' },
    properties: [{ key: 'title', label: 'Tiêu đề', kind: 'text' }, { key: 'background', label: 'Màu nền', kind: 'color' }, { key: 'collapsible', label: 'Thu gọn được', kind: 'boolean' }],
  },
  {
    type: 'tabs', label: 'Tabs', icon: 'folder', group: 'layout', defaultSize: { w: 24, h: 10 },
    defaults: { tabs: [{ key: 't1', title: 'Tab 1' }, { key: 't2', title: 'Tab 2' }] },
    properties: [{ key: 'tabs', label: 'Các tab', kind: 'tabs' }],
  },
];

export const ELEMENT_GROUP_LABELS: Record<ElementGroup, string> = { content: 'Nội dung', layout: 'Bố cục', control: 'Điều khiển' };

export function getElement(type: string | null | undefined): ElementDefinition | undefined {
  return ELEMENT_DEFINITIONS.find((e) => e.type === type);
}

export const DEFAULT_IFRAME_DOMAINS = [
  'larksuite.com', 'larkoffice.com', 'feishu.cn', 'docs.google.com', 'lookerstudio.google.com', 'datastudio.google.com',
  'www.google.com', 'youtube.com', 'www.youtube.com', 'player.vimeo.com',
];

export function isAllowedIframe(url: string | null | undefined, extraDomains: string[] = []): boolean {
  if (!url) return false;
  try {
    const u = new URL(url);
    if (u.protocol !== 'https:') return false;
    const host = u.hostname.toLowerCase();
    return [...DEFAULT_IFRAME_DOMAINS, ...extraDomains].some((d) => host === d || host.endsWith(`.${d}`));
  } catch {
    return false;
  }
}
