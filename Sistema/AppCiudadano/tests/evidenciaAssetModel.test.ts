import assert from 'node:assert/strict';
import test from 'node:test';
import { evidenciaAttachmentFromAsset } from '../src/services/evidenciaAssetModel.ts';

test('usa el nombre y tipo MIME reales del archivo elegido', () => {
  assert.deepEqual(
    evidenciaAttachmentFromAsset({ uri: 'blob:x', mimeType: 'image/png', fileName: 'foto.png' }),
    { name: 'foto.png', mimeType: 'image/png' },
  );
  assert.deepEqual(
    evidenciaAttachmentFromAsset({ uri: 'blob:x', mimeType: 'image/webp', fileName: 'captura.webp' }),
    { name: 'captura.webp', mimeType: 'image/webp' },
  );
});

test('deriva un nombre a partir del tipo MIME cuando el picker no da uno (típico en web)', () => {
  const result = evidenciaAttachmentFromAsset({ uri: 'blob:x', mimeType: 'image/png', fileName: null });
  assert.equal(result.mimeType, 'image/png');
  assert.match(result.name, /^evidencia_\d+\.png$/);
});

test('cae en jpg/jpeg solo cuando no hay mimeType ni nombre de archivo', () => {
  const result = evidenciaAttachmentFromAsset({ uri: 'blob:x' });
  assert.equal(result.mimeType, 'image/jpeg');
  assert.match(result.name, /^evidencia_\d+\.jpg$/);
});
