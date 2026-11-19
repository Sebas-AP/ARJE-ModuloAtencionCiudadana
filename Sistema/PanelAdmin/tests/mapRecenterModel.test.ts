import assert from 'node:assert/strict';
import test from 'node:test';
import { shouldAutoRecenter } from '../src/services/mapRecenterModel.ts';

test('el mapa se centra automáticamente la primera vez', () => {
  assert.equal(shouldAutoRecenter(false, false), true);
});

test('el mapa no se vuelve a centrar automáticamente una vez que ya lo hizo', () => {
  assert.equal(shouldAutoRecenter(true, false), false);
});

test('no se centra automáticamente mientras el centro sigue siendo el valor por defecto (sin datos reales aún)', () => {
  assert.equal(shouldAutoRecenter(false, true), false);
});

test('se centra automáticamente la primera vez que hay un centro real', () => {
  assert.equal(shouldAutoRecenter(false, false), true);
});

test('no se vuelve a centrar aunque el centro real cambie después de la primera vez', () => {
  assert.equal(shouldAutoRecenter(true, false), false);
});
