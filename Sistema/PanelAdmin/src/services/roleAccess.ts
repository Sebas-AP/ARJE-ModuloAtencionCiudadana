import type { ScreenTab } from '../components/Sidebar';

export const SUPERVISOR_ALLOWED_TABS: ScreenTab[] = ['cuadrillas', 'indicadores', 'mapa'];

export function isTabAllowedForRole(tab: ScreenTab, rol?: string | null): boolean {
  // Fail-closed: solo el Administrador ve todo; cualquier otro rol (o ninguno) queda restringido.
  if (rol === 'Administrador') return true;
  // "seguimiento" (detalle de un reporte) solo se habilita para el Supervisor real,
  // nunca por el mismo fail-open que aplica a mapa/cuadrillas/indicadores para cualquier rol no-admin.
  if (tab === 'seguimiento') return rol === 'Supervisor';
  return SUPERVISOR_ALLOWED_TABS.includes(tab);
}

export function defaultTabForRole(rol?: string | null): ScreenTab {
  return rol === 'Supervisor' ? 'cuadrillas' : 'dashboard';
}
