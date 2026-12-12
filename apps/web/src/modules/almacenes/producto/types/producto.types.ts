export interface ProductoResponse {
  id: number;
  codigo: string;
  nombre: string;
  descripcion?: string | null;
  categoriaProductoId: number;
  categoriaProductoNombre?: string | null;
  marcaId?: number | null;
  marcaNombre?: string | null;
  marcaCodigo?: string | null;
  proveedorId?: number | null;
  proveedorRazonSocial?: string | null;
  proveedorCodigo?: string | null;
  unidadMedidaId: number;
  unidadMedidaNombre?: string | null;
  unidadMedidaSimbolo?: string | null;
  unidadMedidaCategoria?: string | null;
  controlaVencimiento: boolean;
  precioVenta: number;
  porcentajeVenta: number;
  stockMinimo: number;
  stockMaximo?: number | null;
  ultimoCostoUnitario?: number | null;
  fechaCreacion?: string;
  fechaModificacion?: string;
  creadoPor?: string;
  modificadoPor?: string;
}

export interface CreateProductoRequest {
  codigo: string;
  nombre: string;
  descripcion?: string | null;
  categoriaProductoId: number;
  marcaId?: number | null;
  proveedorId?: number | null;
  unidadMedidaId: number;
  controlaVencimiento: boolean;
  precioVenta?: number;
  porcentajeVenta?: number;
  stockMinimo: number;
  stockMaximo?: number | null;
}

export type UpdateProductoRequest = CreateProductoRequest;

export interface ProductoQueryParams {
  page?: number;
  pageSize?: number;
  search?: string;
  categoriaProductoId?: number | null;
  marcaId?: number | null;
  proveedorId?: number | null;
  unidadMedidaId?: number | null;
  categoriaUnidadMedida?: string | null;
  controlaVencimiento?: boolean | null;
}

export type ExportarProductosQueryParams = Omit<ProductoQueryParams, "page" | "pageSize">;

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages?: number;
  hasPreviousPage?: boolean;
  hasNextPage?: boolean;
}

export interface ProductoMetrics {
  totalProductos: number;
  controlaVencimientoCount: number;
  categoriasCount: number;
}

export interface ExcelImportError {
  row: number;
  column?: string | null;
  value?: string | null;
  message: string;
}

export interface ExcelImportResult {
  total: number;
  importados: number;
  omitidos: number;
  errores: number;
  errors: ExcelImportError[];
}

export interface DeleteMultipleProductosRequest {
  ids: number[];
}

export interface DeleteMultipleProductosResponse {
  eliminados: number;
  message: string;
}

