import assert from 'node:assert/strict';
import test from 'node:test';
import { isTabAllowedForRole, defaultTabForRole } from '../src/services/roleAccess.ts';

test('un supervisor solo puede ver cuadrillas, indicadores y mapa', () => {
  assert.equal(isTabAllowedForRole('cuadrillas', 'Supervisor'), true);
  assert.equal(isTabAllowedForRole('indicadores', 'Supervisor'), true);
  assert.equal(isTabAllowedForRole('mapa', 'Supervisor'), true);
  assert.equal(isTabAllowedForRole('dashboard', 'Supervisor'), false);
  assert.equal(isTabAllowedForRole('reportes', 'Supervisor'), false);
  assert.equal(isTabAllowedForRole('seguimiento', 'Supervisor'), false);
});

test('un administrador puede ver cualquier pestaña', () => {
  assert.equal(isTabAllowedForRole('dashboard', 'Administrador'), true);
  assert.equal(isTabAllowedForRole('reportes', 'Administrador'), true);
});

test('la pestaña por defecto es cuadrillas para supervisor y dashboard para los demás', () => {
  assert.equal(defaultTabForRole('Supervisor'), 'cuadrillas');
  assert.equal(defaultTabForRole('Administrador'), 'dashboard');
  assert.equal(defaultTabForRole(undefined), 'dashboard');
});
