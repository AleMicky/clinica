import type {
  CuentaEmergenciaRef,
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

export interface ErrorStock {
  fila: number;
  mensaje: string;
}

function aNumero(texto: string): number {
  return Number(texto.replace(",", "."));
}

/**
 * Compara lo pedido con el stock disponible del almacén (físico menos reservado). Si un producto se repite
 * en varias filas, la demanda se acumula. Devuelve la primera fila que no alcanza, o null si todo cabe.
 */
export function validarStockInsumos(
  filas: ReadonlyArray<{ productoId: number; cantidad: string }>,
  disponiblePorProducto: Readonly<Record<number, number>>,
  nombres: Readonly<Record<number, string>> = {},
): ErrorStock | null {
  const acumulado = new Map<number, number>();
  for (const [fila, f] of filas.entries()) {
    const cantidad = aNumero(f.cantidad);
    if (f.productoId <= 0 || !Number.isFinite(cantidad) || cantidad <= 0) continue;

    const total = (acumulado.get(f.productoId) ?? 0) + cantidad;
    acumulado.set(f.productoId, total);

    const disponible = disponiblePorProducto[f.productoId] ?? 0;
    if (total > disponible) {
      const nombre = nombres[f.productoId] ?? "El producto";
      return {
        fila,
        mensaje:
          disponible <= 0
            ? `${nombre}: sin stock en este almacén`
            : `${nombre}: stock insuficiente (disponible ${disponible}, pedido ${total})`,
      };
    }
  }
  return null;
}

/** Referencia de cuenta para una emergencia de la cola: admite cargos mientras esté en curso. */
export function cuentaRefDeEmergencia(e: EmergenciaResponse): CuentaEmergenciaRef {
  return {
    id: e.id,
    numero: e.numero,
    pacienteNombre: e.pacienteNombre,
    admiteCargos: emergenciaAdmiteInsumos(e.estado),
  };
}
