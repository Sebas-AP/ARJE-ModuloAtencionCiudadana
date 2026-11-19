import assert from 'node:assert/strict';
import test from 'node:test';
import { groupCuadrillasBySector } from '../src/services/cuadrillasSectorModel.ts';
import { Sector, EstatusCuadrilla, type CuadrillaDTO } from '../src/types/index.ts';

function cuadrilla(id: number, nombre: string, sector?: Sector): CuadrillaDTO {
  return { id, nombre, usuarioApp: `user${id}`, estatusDisponibilidad: EstatusCuadrilla.Disponible, sector };
}

test('agrupa por sector en el orden Norte, Centro, Sur y omite sectores vacíos', () => {
  const grupos = groupCuadrillasBySector([
    cuadrilla(1, 'Sur 1', Sector.Sur),
    cuadrilla(2, 'Norte 1', Sector.Norte),
    cuadrilla(3, 'Norte 2', Sector.Norte),
  ]);

  assert.deepEqual(grupos.map((g) => g.sector), [Sector.Norte, Sector.Sur]);
  assert.equal(grupos[0].cuadrillas.length, 2);
  assert.equal(grupos[1].cuadrillas.length, 1);
});

test('las cuadrillas sin sector van en un grupo aparte al final', () => {
  const grupos = groupCuadrillasBySector([
    cuadrilla(1, 'Norte 1', Sector.Norte),
    cuadrilla(2, 'Sin sector'),
  ]);

  assert.equal(grupos.at(-1)!.sector, null);
  assert.equal(grupos.at(-1)!.titulo, 'Sin sector asignado');
  assert.equal(grupos.at(-1)!.cuadrillas[0].nombre, 'Sin sector');
});

test('una lista de una sola cuadrilla de un supervisor produce un único grupo', () => {
  const grupos = groupCuadrillasBySector([cuadrilla(1, 'Norte 1', Sector.Norte)]);
  assert.equal(grupos.length, 1);
  assert.equal(grupos[0].titulo, 'Sector Norte');
});
