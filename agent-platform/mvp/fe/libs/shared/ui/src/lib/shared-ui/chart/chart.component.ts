import {
  AfterViewInit,
  Component,
  effect,
  ElementRef,
  inject,
  Input,
  OnChanges,
  OnDestroy,
  ViewChild,
} from '@angular/core';
import Chart, { ChartOptions } from 'chart.js/auto';
import { ThemeService } from '@fe/core-ui';

export interface ChartDataset {
  label: string;
  data: number[];
  borderColor?: string;
  backgroundColor?: string | string[];
  fill?: boolean;
}

const SLICE_PALETTE = [
  '#4f46e5',
  '#0ea5e9',
  '#059669',
  '#f59e0b',
  '#8b5cf6',
  '#ef4444',
  '#14b8a6',
];

@Component({
  selector: 'fe-chart',
  standalone: true,
  imports: [],
  templateUrl: './chart.component.html',
  styleUrl: './chart.component.scss',
})
export class ChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @ViewChild('canvas', { static: true }) canvas!: ElementRef<HTMLCanvasElement>;

  @Input() type: 'line' | 'bar' | 'doughnut' = 'line';
  @Input() labels: string[] = [];
  @Input() datasets: ChartDataset[] = [];
  @Input() height = 260;
  @Input() horizontal = false;

  private readonly theme = inject(ThemeService);
  private chart?: Chart;

  constructor() {
    effect(() => {
      this.theme.isDark();
      if (this.canvas) this.render();
    });
  }

  ngAfterViewInit(): void {
    this.render();
  }

  ngOnChanges(): void {
    if (this.canvas) this.render();
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }

  private render(): void {
    if (!this.canvas) return;
    this.chart?.destroy();

    const styles = getComputedStyle(document.documentElement);
    const cssVar = (name: string, fallback: string): string =>
      styles.getPropertyValue(name).trim() || fallback;

    const primary = cssVar('--fe-primary', '#4f46e5');
    const chartFill = cssVar('--fe-chart-fill', 'rgba(79, 70, 229, 0.12)');
    const chartBar = cssVar('--fe-chart-bar', '#6366f1');
    const chartBarAlt = cssVar('--fe-chart-bar-alt', '#10b981');
    const gridColor = cssVar('--fe-chart-grid', '#e2e8f0');
    const tickColor = cssVar('--fe-chart-tick', '#64748b');
    const legendColor = cssVar('--fe-chart-legend', '#334155');
    const isSliceChart = this.type === 'doughnut';

    const data = {
      labels: this.labels,
      datasets: this.datasets.map((d, i) => ({
        label: d.label,
        data: d.data,
        borderColor: d.borderColor ?? primary,
        backgroundColor:
          d.backgroundColor ??
          (isSliceChart ? SLICE_PALETTE : this.type === 'line' ? chartFill : i === 0 ? chartBar : chartBarAlt),
        fill: d.fill ?? this.type === 'line',
        tension: 0.3,
      })),
    };

    const valueAxis = {
      beginAtZero: true,
      ticks: { precision: 0, color: tickColor },
      grid: { color: gridColor },
    };
    const categoryAxis = { ticks: { color: tickColor }, grid: { color: gridColor } };

    const options: ChartOptions = {
      responsive: true,
      maintainAspectRatio: false,
      plugins: {
        legend: { position: 'bottom', labels: { color: legendColor } },
      },
      scales: isSliceChart
        ? undefined
        : this.horizontal
          ? { x: valueAxis, y: categoryAxis }
          : { x: categoryAxis, y: valueAxis },
    };

    if (this.horizontal && !isSliceChart) {
      (options as { indexAxis?: 'x' | 'y' }).indexAxis = 'y';
    }

    this.chart = new Chart(this.canvas.nativeElement, {
      type: this.type,
      data,
      options,
    });
  }
}
