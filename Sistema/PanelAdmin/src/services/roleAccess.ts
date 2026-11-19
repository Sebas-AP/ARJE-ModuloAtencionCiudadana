import type { ScreenTab } from '../components/Sidebar';

export const SUPERVISOR_ALLOWED_TABS: ScreenTab[] = ['cuadrillas', 'indicadores', 'mapa'];

export function isTabAllowedForRole(tab: ScreenTab, rol?: string | null): boolean {
  if (rol !== 'Supervisor') return true;
  return SUPERVISOR_ALLOWED_TABS.includes(tab);
}

export function defaultTabForRole(rol?: string | null): ScreenTab {
  return rol === 'Supervisor' ? 'cuadrillas' : 'dashboard';
}
