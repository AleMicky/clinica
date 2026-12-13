export type EstadoCargoInsumo = "pendienteCobro" | "pagado" | "anulado";

/** De dónde salen los insumos: determina el almacén (urgencias u hospitalización). */
export type OrigenInsumo = "emergencia" | "internacion";

export interface CargoInsumoDetalleResponse {
  id: number;
  productoId: number;
  productoNombre: string;
  partidaInventarioId?: number | null;
  cantidad: number;
  precioUnitario: number;
  total: number;
}

export interface CargoInsumoResponse {
  id: number;
  numero: string;
  emergenciaId?: number | null;
  internacionId?: number | null;
  pacienteId: number;
  almacenId: number;
  almacenNombre: string;
  fecha: string;
  total: number;
  estado: EstadoCargoInsumo;
  comprobanteCobro?: string | null;
  fechaCobro?: string | null;
  motivoAnulacion?: string | null;
  detalles: CargoInsumoDetalleResponse[];
}

export interface CargoInsumoDetalleRequest {
  productoId: number;
  cantidad: number;
  precioUnitario?: number | null;
}

export interface RegistrarCargoInsumoRequest {
  detalles: CargoInsumoDetalleRequest[];
}

export interface InsumoStockResponse {
  productoId: number;
  codigo: string;
  nombre: string;
  unidadMedida?: string | null;
  stockDisponible: number;
  precioReferencial: number;
}

export const ESTADOS_CARGO_INSUMO: Record<EstadoCargoInsumo, string> = {
  pendienteCobro: "Pendiente de cobro",
  pagado: "Pagado",
  anulado: "Anulado",
};
