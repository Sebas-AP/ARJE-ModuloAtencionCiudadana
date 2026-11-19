import assert from 'node:assert/strict';
import test from 'node:test';
import { shouldAutoRecenter } from '../src/services/mapRecenterModel.ts';

test('el mapa se centra automáticamente la primera vez', () => {
  assert.equal(shouldAutoRecenter(false), true);
});

test('el mapa no se vuelve a centrar automáticamente una vez que ya lo hizo', () => {
  assert.equal(shouldAutoRecenter(true), false);
});
