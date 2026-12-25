import { buildTemplateContext, renderTemplate, sanitizeHtml } from './template';
import { TabularResult } from '../models';

const result: TabularResult = {
  columns: [
    { key: 'o.shop', label: 'Shop', type: 'text', role: 'dimension' },
    { key: 'doanh_thu', label: 'Doanh thu', type: 'money', role: 'measure' },
  ],
  rows: [['Shop A', 15200000], ['Shop <b>B</b>', 8300000]],
};

const n = (s: string) => s.replace(/[\u00a0\u202f]|&nbsp;/g, ' ');

describe('renderTemplate', () => {
  it('biến, vòng lặp, key có dấu chấm và helper định dạng', () => {
    const html = renderTemplate('<ul>{{#rows}}<li>{{o_shop}}: {{doanh_thu | money}}</li>{{/rows}}</ul>', buildTemplateContext(result));
    expect(n(html)).toBe('<ul><li>Shop A: 15.200.000 ₫</li><li>Shop &lt;b&gt;B&lt;/b&gt;: 8.300.000 ₫</li></ul>');
  });

  it('{{value}} là ô đầu của dòng đầu; section helper', () => {
    const ctx = buildTemplateContext({ columns: [{ key: 'v', label: 'v', type: 'money', role: 'measure' }], rows: [[1250000000]] });
    expect(n(renderTemplate('Doanh thu hôm nay: <b>{{#compact}}{{value}}{{/compact}}</b>', ctx))).toBe('Doanh thu hôm nay: <b>1,3 tỷ ₫</b>');
    expect(renderTemplate('{{rows.0.v}} / {{total}}', ctx)).toBe('1250000000 / 1');
  });

  it('không có dữ liệu vẫn render nội dung tĩnh', () => {
    expect(renderTemplate('<h2 class="x" style="color:red">Xin chào</h2>', buildTemplateContext(null)))
      .toBe('<h2 class="x" style="color:red">Xin chào</h2>');
  });
});

describe('sanitizeHtml (chống XSS)', () => {
  it.each([
    ['<img src="https://cdn.x/a.png" onerror="alert(1)">', '<img src="https://cdn.x/a.png">'],
    ['<img src="x" onerror="alert(1)">', '<img>'],
    ['<script>alert(1)</script><p>ok</p>', '<p>ok</p>'],
    ['<a href="javascript:alert(1)">x</a>', '<a>x</a>'],
    ['<a href="JaVaScRiPt:alert(1)">x</a>', '<a>x</a>'],
    ['<a href="data:text/html,<script>alert(1)</script>">x</a>', '<a>x</a>'],
    ['<a href="https://lark.vn" target="_blank">x</a>', '<a href="https://lark.vn" target="_blank" rel="noopener noreferrer">x</a>'],
    ['<a href="/dashboards/a" target="top">x</a>', '<a href="/dashboards/a">x</a>'],
    ['<iframe src="https://evil"></iframe>', ''],
    ['<svg><script>alert(1)</script></svg>', '<svg></svg>'],
    ['<div onclick="steal()">x</div>', '<div>x</div>'],
    ['<form action="https://evil"><input name="p"></form>', ''],
    ['<style>body{display:none}</style>t', 't'],
  ])('%s', (input, expected) => {
    expect(sanitizeHtml(input)).toBe(expected);
  });

  it('dữ liệu chứa mã độc không chạy được qua template', () => {
    const evil: TabularResult = { columns: [{ key: 'x', label: 'x', type: 'text', role: 'dimension' }], rows: [['<img src=x onerror=alert(1)>']] };
    expect(renderTemplate('{{#rows}}{{x}}{{/rows}}', buildTemplateContext(evil))).toBe('&lt;img src&#x3D;x onerror&#x3D;alert(1)&gt;');
    expect(renderTemplate('{{#rows}}{{{x}}}{{/rows}}', buildTemplateContext(evil))).toBe('<img>');
  });
});
