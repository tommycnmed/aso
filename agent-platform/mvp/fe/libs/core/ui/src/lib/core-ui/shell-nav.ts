import { InjectionToken } from '@angular/core';
import { Role } from '@fe/core-models';

export interface ShellNavItem {
  label: string;
  icon: string;
  routerLink: string;
  roles?: Role[];
}

export const SHELL_NAV = new InjectionToken<ShellNavItem[]>('SHELL_NAV');

export const SHELL_TITLE = new InjectionToken<string>('SHELL_TITLE');

export const SHELL_LOGO = new InjectionToken<string>('SHELL_LOGO');
