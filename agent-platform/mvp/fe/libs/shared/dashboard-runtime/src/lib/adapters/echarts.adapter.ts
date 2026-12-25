import type { EChartsOption, SeriesOption } from 'echarts';
import { formatValue } from '../format';
import { Cell, TabularColumn, TabularResult, WidgetType, WidgetVisual } from '../models';

export const CHART_PALETTE = ['#1677ff', '#13c2c2', '#52c41a', '#faad14', '#f5222d', '#722ed1', '#eb2f96', '#fa8c16', '#2f54eb', '#a0d911'];

export const ECHART_TYPES: WidgetType[] = ['line', 'area', 'bar', 'combo', 'pie', 'funnel', 'scatter', 'heatmap', 'treemap', 'gauge'];

interface Split {
  groups: { col: TabularColumn; index: number }[];
  measures: { col: TabularColumn; index: number }[];
}

function split(result: TabularResult): Split {
  const groups: Split['groups'] = [];
  const measures: Split['measures'] = [];
  result.columns.forEach((col, index) => (col.role === 'measure' ? measures : groups).push({ col, index }));
  return { groups, measures };
}

const num = (v: Cell | undefined): number | null => (typeof v === 'number' ? v : v === null || v === undefined || v === '' ? null : Number.isNaN(Number(v)) ? null : Number(v));

function label(col: TabularColumn, value: Cell | undefined): string {
  if (value === null || value === undefined || value === '') return '(trống)';
  return formatValue(value, col.type === 'date' || col.type === 'datetime' ? 'date' : null, col.type);
}

function valueFormatter(col: TabularColumn | undefined, visual: WidgetVisual | null | undefined) {
  return (v: unknown) => formatValue(Array.isArray(v) ? v[v.length - 1] : v, visual?.numberFormat ?? col?.format, col?.type);
}

function legend(visual: WidgetVisual | null | undefined, count: number): EChartsOption['legend'] {
  const position = visual?.legend ?? 'bottom';
  if (position === 'none' || count < 2) return { show: false };
  return position === 'right'
    ? { type: 'scroll', orient: 'vertical', right: 0, top: 'middle' }
    : { type: 'scroll', [position]: 0 };
}

export function tabularToEChartsOption(type: WidgetType, result: TabularResult, visual?: WidgetVisual | null): EChartsOption {
  switch (type) {
    case 'line':
    case 'area':
    case 'bar':
    case 'combo':
      return cartesian(type, result, visual);
    case 'pie':
    case 'funnel':
      return proportional(type, result, visual);
    case 'scatter':
      return scatter(result);
    case 'heatmap':
      return heatmap(result, visual);
    case 'treemap':
      return treemap(result, visual);
    case 'gauge':
      return gauge(result, visual);
    default:
      throw new Error(`Loại widget '${type}' không vẽ bằng ECharts.`);
  }
}

function cartesian(type: 'line' | 'area' | 'bar' | 'combo', result: TabularResult, visual?: WidgetVisual | null): EChartsOption {
  const { groups, measures } = split(result);
  const x = groups[0];
  const breakdown = groups[1];
  const categoryKeys: string[] = [];
  const categoryLabels: string[] = [];
  const indexOf = new Map<string, number>();
  const categoryOf = (row: Cell[]) => indexOf.get(JSON.stringify(x ? row[x.index] : '')) ?? 0;
  for (const row of result.rows) {
    const key = JSON.stringify(x ? row[x.index] : '');
    if (!indexOf.has(key)) {
      indexOf.set(key, categoryKeys.length);
      categoryKeys.push(key);
      categoryLabels.push(x ? label(x.col, row[x.index]) : '');
    }
  }

  type Line = { name: string; data: (number | null)[]; measure: number };
  const lines: Line[] = [];
  if (breakdown && measures.length > 0) {
    const byName = new Map<string, Line>();
    for (const row of result.rows) {
      const name = label(breakdown.col, row[breakdown.index]);
      let line = byName.get(name);
      if (!line) {
        line = { name, data: categoryKeys.map(() => null), measure: 0 };
        byName.set(name, line);
        lines.push(line);
      }
      const ci = categoryOf(row);
      line.data[ci] = (line.data[ci] ?? 0) + (num(row[measures[0].index]) ?? 0);
    }
  } else {
    measures.forEach((m, mi) => {
      const data: (number | null)[] = categoryKeys.map(() => null);
      for (const row of result.rows) data[categoryOf(row)] = num(row[m.index]);
      lines.push({ name: m.col.label, data, measure: mi });
    });
  }

  const stack = visual?.stack ?? 'none';
  if (stack === 'percent') {
    for (let ci = 0; ci < categoryKeys.length; ci++) {
      const total = lines.reduce((s, l) => s + Math.abs(l.data[ci] ?? 0), 0);
      for (const l of lines) l.data[ci] = total === 0 || l.data[ci] === null ? l.data[ci] : ((l.data[ci] as number) / total) * 100;
    }
  }

  const useSecondary = !breakdown && measures.length > 1 && (type === 'combo' ? visual?.secondaryAxis !== false : !!visual?.secondaryAxis);
  const horizontal = type === 'bar' && !!visual?.horizontal;
  const series: SeriesOption[] = lines.map((l, i) => {
    const isBar = type === 'bar' || (type === 'combo' && l.measure === 0);
    const base = {
      name: l.name,
      data: l.data,
      ...(stack !== 'none' && (type === 'bar' || type === 'area') ? { stack: 'total' } : {}),
      ...(useSecondary && l.measure > 0 ? { yAxisIndex: 1 } : {}),
    };
    return isBar
      ? { ...base, type: 'bar', barMaxWidth: 48 }
      : { ...base, type: 'line', smooth: !!visual?.smooth, showSymbol: categoryKeys.length <= 31, ...(type === 'area' ? { areaStyle: { opacity: 0.25 } } : {}), z: 10 + i };
  });

  const measureCol = measures[0]?.col;
  const fmt = stack === 'percent' ? (v: unknown) => `${formatValue(v, 'number:1')}%` : valueFormatter(measureCol, visual);
  const valueAxis = (col: TabularColumn | undefined) => ({
    type: 'value' as const,
    ...(stack === 'percent' ? { max: 100 } : {}),
    axisLabel: { formatter: stack === 'percent' ? '{value}%' : (v: number) => formatValue(v, 'number:compact') },
    name: col && useSecondary ? col.label : undefined,
  });
  const categoryAxis = { type: 'category' as const, data: categoryLabels, axisTick: { alignWithLabel: true } };

  return {
    color: CHART_PALETTE,
    grid: { left: 8, right: useSecondary ? 8 : 16, top: 24, bottom: lines.length > 1 && visual?.legend !== 'none' ? 40 : 8, containLabel: true },
    tooltip: { trigger: 'axis', valueFormatter: fmt as never },
    legend: legend(visual, lines.length),
    xAxis: horizontal ? valueAxis(measureCol) : categoryAxis,
    yAxis: horizontal ? categoryAxis : useSecondary ? [valueAxis(measures[0]?.col), { ...valueAxis(measures[1]?.col), splitLine: { show: false } }] : valueAxis(measureCol),
    series,
  };
}

function proportional(type: 'pie' | 'funnel', result: TabularResult, visual?: WidgetVisual | null): EChartsOption {
  const { groups, measures } = split(result);
  const dim = groups[0];
  const m = measures[0];
  const data = result.rows.map((row) => ({ name: dim ? label(dim.col, row[dim.index]) : '', value: m ? num(row[m.index]) ?? 0 : 0 }));
  const fmt = valueFormatter(m?.col, visual);
  const series: SeriesOption = type === 'pie'
    ? { type: 'pie', radius: visual?.donut ? ['45%', '70%'] : '70%', data, label: { formatter: '{b}: {d}%' } }
    : { type: 'funnel', data: [...data].sort((a, b) => b.value - a.value), label: { position: 'inside' } };
  return {
    color: CHART_PALETTE,
    tooltip: { trigger: 'item', valueFormatter: fmt as never },
    legend: legend(visual, data.length),
    series: [series],
  };
}

function scatter(result: TabularResult): EChartsOption {
  const { groups, measures } = split(result);
  const [mx, my, size] = measures;
  const name = groups[0];
  const values = size ? result.rows.map((r) => num(r[size.index]) ?? 0) : [];
  const maxSize = Math.max(1, ...values);
  return {
    color: CHART_PALETTE,
    grid: { left: 8, right: 16, top: 24, bottom: 8, containLabel: true },
    tooltip: { trigger: 'item' },
    xAxis: { type: 'value', name: mx?.col.label, axisLabel: { formatter: (v: number) => formatValue(v, 'number:compact') } },
    yAxis: { type: 'value', name: my?.col.label, axisLabel: { formatter: (v: number) => formatValue(v, 'number:compact') } },
    series: [{
      type: 'scatter',
      data: result.rows.map((r) => ({
        name: name ? label(name.col, r[name.index]) : undefined,
        value: [num(r[mx?.index ?? 0]) ?? 0, num(r[my?.index ?? 1]) ?? 0, ...(size ? [num(r[size.index]) ?? 0] : [])],
      })),
      ...(size ? { symbolSize: (v: number[]) => 8 + 32 * Math.sqrt(Math.max(v[2], 0) / maxSize) } : { symbolSize: 10 }),
    }],
  };
}

function heatmap(result: TabularResult, visual?: WidgetVisual | null): EChartsOption {
  const { groups, measures } = split(result);
  const [gx, gy] = groups;
  const m = measures[0];
  const xs: string[] = [];
  const ys: string[] = [];
  const data: [number, number, number | null][] = [];
  for (const row of result.rows) {
    const xl = gx ? label(gx.col, row[gx.index]) : '';
    const yl = gy ? label(gy.col, row[gy.index]) : '';
    if (!xs.includes(xl)) xs.push(xl);
    if (!ys.includes(yl)) ys.push(yl);
    data.push([xs.indexOf(xl), ys.indexOf(yl), m ? num(row[m.index]) : null]);
  }
  const values = data.map((d) => d[2] ?? 0);
  return {
    tooltip: { position: 'top', valueFormatter: valueFormatter(m?.col, visual) as never },
    grid: { left: 8, right: 16, top: 16, bottom: 48, containLabel: true },
    xAxis: { type: 'category', data: xs, splitArea: { show: true } },
    yAxis: { type: 'category', data: ys, splitArea: { show: true } },
    visualMap: { min: Math.min(0, ...values), max: Math.max(1, ...values), calculable: true, orient: 'horizontal', left: 'center', bottom: 0, inRange: { color: ['#e6f4ff', '#1677ff'] } },
    series: [{ type: 'heatmap', data, label: { show: data.length <= 60 } }],
  };
}

function treemap(result: TabularResult, visual?: WidgetVisual | null): EChartsOption {
  const { groups, measures } = split(result);
  const [g1, g2] = groups;
  const m = measures[0];
  type Node = { name: string; value: number; children?: Node[] };
  const roots: Node[] = [];
  for (const row of result.rows) {
    const value = m ? num(row[m.index]) ?? 0 : 0;
    const name1 = g1 ? label(g1.col, row[g1.index]) : '';
    let parent = roots.find((n) => n.name === name1);
    if (!parent) {
      parent = { name: name1, value: 0, ...(g2 ? { children: [] } : {}) };
      roots.push(parent);
    }
    parent.value += value;
    if (g2) parent.children?.push({ name: label(g2.col, row[g2.index]), value });
  }
  return {
    color: CHART_PALETTE,
    tooltip: { valueFormatter: valueFormatter(m?.col, visual) as never },
    series: [{ type: 'treemap', data: roots, roam: false, breadcrumb: { show: !!g2 }, leafDepth: g2 ? 1 : undefined }],
  };
}

function gauge(result: TabularResult, visual?: WidgetVisual | null): EChartsOption {
  const { measures } = split(result);
  const row = result.rows[0] ?? [];
  const value = measures[0] ? num(row[measures[0].index]) ?? 0 : 0;
  const target = (measures[1] ? num(row[measures[1].index]) : null) ?? visual?.target ?? null;
  const percent = target ? (value / target) * 100 : value;
  return {
    series: [{
      type: 'gauge',
      min: 0,
      max: target ? Math.max(100, Math.ceil(percent / 10) * 10) : Math.max(100, value),
      progress: { show: true, width: 14 },
      axisLine: { lineStyle: { width: 14 } },
      pointer: { show: false },
      axisTick: { show: false },
      splitLine: { show: false },
      axisLabel: { show: false },
      detail: {
        valueAnimation: true,
        offsetCenter: [0, '10%'],
        fontSize: 22,
        formatter: () => (target ? `${formatValue(percent / 100, 'percent:0')}` : formatValue(value, visual?.numberFormat ?? measures[0]?.col.format, measures[0]?.col.type)),
      },
      title: { offsetCenter: [0, '45%'] },
      data: [{ value: Math.round(percent * 10) / 10, name: target ? `${formatValue(value, visual?.numberFormat ?? measures[0]?.col.format, measures[0]?.col.type)} / ${formatValue(target, visual?.numberFormat ?? measures[0]?.col.format, measures[0]?.col.type)}` : '' }],
    }],
  };
}
