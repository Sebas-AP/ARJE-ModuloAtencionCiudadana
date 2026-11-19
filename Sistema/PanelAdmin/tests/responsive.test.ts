import assert from 'node:assert/strict';
import test from 'node:test';
import { isMobileWidth } from '../src/services/responsive.ts';

test('un viewport angosto cuenta como móvil', () => {
  assert.equal(isMobileWidth(600), true);
});

test('un viewport de escritorio no cuenta como móvil', () => {
  assert.equal(isMobileWidth(1280), false);
});

test('el breakpoint por defecto es 880px (límite exclusivo)', () => {
  assert.equal(isMobileWidth(880), false);
  assert.equal(isMobileWidth(879), true);
});
