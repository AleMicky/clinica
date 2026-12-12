const redondear = (valor: number) => Math.round((valor + Number.EPSILON) * 100) / 100;

/** Precio de venta = costo × (1 + porcentaje/100), a 2 decimales. */
export function precioDesdePorcentaje(costo: number, porcentaje: number): number {
  if (!(costo > 0) || !Number.isFinite(porcentaje)) return 0;
  return redondear(costo * (1 + porcentaje / 100));
}

/** Porcentaje de ganancia sobre costo, acotado a [0, 10000] y a 2 decimales. */
export function porcentajeDesdePrecio(costo: number, precio: number): number {
  if (!(costo > 0) || !Number.isFinite(precio)) return 0;
  const pct = redondear((precio / costo - 1) * 100);
  return Math.min(10000, Math.max(0, pct));
}
