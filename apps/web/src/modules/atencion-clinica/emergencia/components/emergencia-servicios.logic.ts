import type { RegistrarEmergenciaServiciosLoteRequest } from "../types/emergencia.types";

/** Fila del carrito de servicios; precio y cantidad se editan como texto. */
export interface ServicioCarritoItem {
  servicioId: number;
  nombre: string;
  precio: string;
  cantidad: string;
  /** "" = sin médico asignado. */
  medicoId: string;
}

function aNumero(texto: string): number {
  return Number(texto.replace(",", "."));
}

/** Importe de una fila (0 si cantidad o precio no son números válidos). */
export function totalFila(item: Pick<ServicioCarritoItem, "precio" | "cantidad">): number {
  const p = aNumero(item.precio);
  const c = aNumero(item.cantidad);
  return Number.isFinite(p) && Number.isFinite(c) && p >= 0 && c > 0 ? Math.round(p * c * 100) / 100 : 0;
}

export function totalCarrito(items: readonly ServicioCarritoItem[]): number {
  return Math.round(items.reduce((acc, i) => acc + totalFila(i), 0) * 100) / 100;
}

export type ResultadoServicios =
  | { ok: true; payload: RegistrarEmergenciaServiciosLoteRequest }
  | { ok: false; mensaje: string; servicioId?: number };

/** Valida el carrito y arma el payload del lote; señala el servicio con el problema. */
export function construirPayloadServicios(items: readonly ServicioCarritoItem[]): ResultadoServicios {
  if (items.length === 0) return { ok: false, mensaje: "Agregue al menos un servicio" };

  const servicios = [];
  for (const i of items) {
    const cantidad = aNumero(i.cantidad);
    if (!Number.isFinite(cantidad) || cantidad <= 0) {
      return { ok: false, servicioId: i.servicioId, mensaje: `${i.nombre}: la cantidad debe ser mayor que cero` };
    }
    const precio = aNumero(i.precio);
    if (!Number.isFinite(precio) || precio < 0) {
      return { ok: false, servicioId: i.servicioId, mensaje: `${i.nombre}: el precio no es válido` };
    }
    servicios.push({
      servicioId: i.servicioId,
      medicoId: i.medicoId ? Number(i.medicoId) : null,
      cantidad,
      precioUnitario: precio,
    });
  }
  return { ok: true, payload: { servicios } };
}
