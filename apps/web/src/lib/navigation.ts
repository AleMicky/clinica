/**
 * Navegación con recarga completa de la página (limpia la caché de react-query
 * y el estado de autenticación). Se usa tras iniciar o cerrar sesión.
 */
export function hardNavigate(path: string): void {
  window.location.assign(new URL(path, window.location.origin).href);
}
