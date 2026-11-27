import assert from 'node:assert/strict';
import test from 'node:test';
import { isTabAllowedForRole, defaultTabForRole } from '../src/services/roleAccess.ts';

test('un supervisor puede ver cuadrillas, indicadores, mapa y el detalle de un reporte', () => {
  assert.equal(isTabAllowedForRole('cuadrillas', 'Supervisor'), true);
  assert.equal(isTabAllowedForRole('indicadores', 'Supervisor'), true);
  assert.equal(isTabAllowedForRole('mapa', 'Supervisor'), true);
  assert.equal(isTabAllowedForRole('seguimiento', 'Supervisor'), true);
  assert.equal(isTabAllowedForRole('dashboard', 'Supervisor'), false);
  assert.equal(isTabAllowedForRole('reportes', 'Supervisor'), false);
});

test('un administrador puede ver cualquier pestaña', () => {
  assert.equal(isTabAllowedForRole('dashboard', 'Administrador'), true);
  assert.equal(isTabAllowedForRole('reportes', 'Administrador'), true);
});

test('un rol desconocido o ausente queda restringido (fail-closed)', () => {
  for (const rol of [undefined, null, '', 'Cuadrilla', 'administrador', '1']) {
    assert.equal(isTabAllowedForRole('dashboard', rol), false);
    assert.equal(isTabAllowedForRole('reportes', rol), false);
    assert.equal(isTabAllowedForRole('seguimiento', rol), false);
    assert.equal(isTabAllowedForRole('mapa', rol), true);
  }
});

test('la pestaña por defecto es cuadrillas para supervisor y dashboard para los demás', () => {
  assert.equal(defaultTabForRole('Supervisor'), 'cuadrillas');
  assert.equal(defaultTabForRole('Administrador'), 'dashboard');
  assert.equal(defaultTabForRole(undefined), 'dashboard');
});
