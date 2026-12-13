import type {
  EmergenciaResponse,
  RegistrarEmergenciaInsumosLoteRequest,
} from "../types/emergencia.types";
import type { NuevosInsumosFormValues } from "../schemas/emergencia.schema";

/** Solo se registran insumos mientras la emergencia está en espera o en atención. */
export function emergenciaAdmiteInsumos(estado: EmergenciaResponse["estado"]): boolean {
  return estado === "enEspera" || estado === "enAtencion";
}

export type ResultadoInsumos =
  | { ok: true; payload: RegistrarEmergenciaInsumosLoteRequest }
  | { ok: false; mensaje: string; campo: "almacenId" }
  | { ok: false; mensaje: string; campo: "productoId" | "cantidad"; fila: number };

/**
 * Valida y arma el payload del lote. El almacén del formulario manda; si no hay, se usa el predeterminado
 * (farmacia de urgencias). Devuelve el primer error encontrado, con la fila afectada.
 */
export function construirPayloadInsumos(
  values: NuevosInsumosFormValues,
  almacenPredeterminadoId: number | null,
): ResultadoInsumos {
  const almacenId = values.almacenId > 0 ? values.almacenId : (almacenPredeterminadoId ?? 0);
  if (almacenId <= 0) return { ok: false, campo: "almacenId", mensaje: "Seleccione el almacén" };

  const insumos = [];
  for (const [fila, f] of values.filas.entries()) {
    if (f.productoId <= 0) return { ok: false, campo: "productoId", fila, mensaje: "Seleccione el producto" };

    const cantidad = Number(f.cantidad.replace(",", "."));
    if (!Number.isFinite(cantidad) || cantidad <= 0) {
      return { ok: false, campo: "cantidad", fila, mensaje: "Cantidad mayor que cero" };
    }
    insumos.push({ almacenId, productoId: f.productoId, cantidad, observacion: f.observacion.trim() || null });
  }

  return { ok: true, payload: { insumos } };
}
