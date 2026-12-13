export interface ExistenciaResponse {
  id: number;
  almacenId: number;
  almacenNombre?: string | null;
  productoId: number;
  productoNombre?: string | null;
  productoCodigo?: string | null;
  cantidad: number;
  cantidadReservada: number;
  cantidadDisponible: number;
  costoPromedio?: number;
  valorInventario?: number;
  fechaCreacion?: string | null;
  creadoPor?: string | null;
  fechaModificacion?: string | null;
  modificadoPor?: string | null;
}

// Solo crea el registro vacío: las cantidades y el costo promedio cambian únicamente
// mediante movimientos de inventario (recepciones, ajustes, transferencias...).
export interface CreateExistenciaRequest {
  almacenId: number;
  productoId: number;
}

export interface ExistenciaQueryParams {
  almacenId?: number;
  productoId?: number;
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface PagedResult<T> {
  items: T[];
  totalItems: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}
