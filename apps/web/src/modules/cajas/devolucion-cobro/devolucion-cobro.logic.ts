import type { CobroDetalleResponse } from "../cobro/types/cobro.types";
import type { DevolucionCobroResponse } from "./types/devolucion-cobro.types";

export interface PagoDevolvible {
  key: string;
  metodoPagoId: number;
  monedaId: number;
  etiqueta: string;
  pagado: number;
  devuelto: number;
  restante: number;
}

/**
 * Lo que se pagó por cada método y moneda, menos lo ya devuelto. Las devoluciones anuladas no cuentan:
 * el dinero no salió de la caja.
 */
export function calcularPagosDevolvibles(
  detalles: readonly CobroDetalleResponse[],
  devoluciones: readonly DevolucionCobroResponse[]
): PagoDevolvible[] {
  const map = new Map<string, PagoDevolvible>();

  for (const d of detalles) {
    const key = `${d.metodoPagoId}-${d.monedaId}`;
    const actual = map.get(key) ?? {
      key,
      metodoPagoId: d.metodoPagoId,
      monedaId: d.monedaId,
      etiqueta: `${d.metodoPago?.nombre ?? "Método"} · ${d.moneda?.codigo ?? ""}`.trim(),
      pagado: 0,
      devuelto: 0,
      restante: 0,
    };
    actual.pagado += Number(d.monto);
    map.set(key, actual);
  }

  for (const dev of devoluciones) {
    if (!dev.activo || !dev.metodoPago || !dev.moneda) continue;
    const actual = map.get(`${dev.metodoPago.id}-${dev.moneda.id}`);
    if (actual) actual.devuelto += Number(dev.monto);
  }

  return Array.from(map.values()).map((p) => ({
    ...p,
    restante: Math.max(0, Math.round((p.pagado - p.devuelto) * 100) / 100),
  }));
}
