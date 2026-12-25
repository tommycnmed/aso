import { MenuNode, StudioApp } from '../models';
import { MyAppGroup } from './viewer-api.service';

export function nodeKey(node: MenuNode): string {
  return node.id ?? `${node.nodeType}:${node.title}`;
}

export function firstDashboard(nodes: MenuNode[]): MenuNode | null {
  for (const node of nodes) {
    if (node.nodeType === 'dashboard' && node.targetCode) return node;
    const child = firstDashboard(node.children ?? []);
    if (child) return child;
  }
  return null;
}

export function pathTo(nodes: MenuNode[], slug: string, trail: string[] = []): string[] | null {
  for (const node of nodes) {
    if (node.nodeType === 'dashboard' && node.targetCode === slug) return trail;
    if (node.nodeType === 'group') {
      const found = pathTo(node.children ?? [], slug, [...trail, nodeKey(node)]);
      if (found) return found;
    }
  }
  return null;
}

function normalize(text: string): string {
  return text.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
}

export function filterMenu(nodes: MenuNode[], term: string): MenuNode[] {
  const q = normalize(term.trim());
  if (!q) return nodes;
  return nodes.flatMap((node) => {
    if (normalize(node.title).includes(q)) return [node];
    if (node.nodeType !== 'group') return [];
    const children = filterMenu(node.children ?? [], term);
    return children.length > 0 ? [{ ...node, children }] : [];
  });
}

export function groupKeys(nodes: MenuNode[]): string[] {
  return nodes.flatMap((n) => (n.nodeType === 'group' ? [nodeKey(n), ...groupKeys(n.children ?? [])] : []));
}

export function defaultDepartment(groups: MyAppGroup[], primary: string | null | undefined): string | null {
  if (primary && groups.some((g) => g.departmentCode === primary)) return primary;
  return groups[0]?.departmentCode ?? null;
}

export function pickApp(groups: MyAppGroup[], department: string | null, wanted: string | null): StudioApp | null {
  const all = groups.flatMap((g) => g.apps);
  if (wanted) {
    const match = all.find((a) => a.code === wanted);
    if (match) return match;
  }
  return groups.find((g) => g.departmentCode === department)?.apps[0] ?? all[0] ?? null;
}
