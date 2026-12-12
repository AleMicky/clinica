/**
 * Campos de auditoría con nombres alternativos que algunos endpoints aún devuelven
 * (snake_case o en español). Se usa para leerlos sin recurrir a `any`.
 */
export type LegacyFields = {
    created_at?: string | null;
    updated_at?: string | null;
    created_by?: string | null;
    updated_by?: string | null;
    createdAt?: string | null;
    updatedAt?: string | null;
    createdBy?: string | null;
    updatedBy?: string | null;
    creadoEn?: string | null;
    actualizadoEn?: string | null;
    creadoPor?: string | null;
    modificadoPor?: string | null;
    fechaCreacion?: string | null;
    fechaModificacion?: string | null;
    usuarioCreacion?: string | null;
    usuarioModificacion?: string | null;
    precioBase?: number | null;
};
