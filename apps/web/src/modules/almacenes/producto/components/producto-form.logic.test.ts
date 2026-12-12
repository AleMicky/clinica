import { describe, expect, it } from "vitest";
import { porcentajeDesdePrecio, precioDesdePorcentaje } from "./producto-form.logic";

describe("producto-form.logic", () => {
  it("calcula el precio desde el porcentaje sobre el costo", () => {
    expect(precioDesdePorcentaje(10, 70)).toBe(17);
    expect(precioDesdePorcentaje(3.5, 43)).toBe(5.01);
  });

  it("calcula el porcentaje desde el precio", () => {
    expect(porcentajeDesdePrecio(10, 17)).toBe(70);
    expect(porcentajeDesdePrecio(10, 5)).toBe(0);
  });

  it("sin costo devuelve 0 y no autocalcula", () => {
    expect(precioDesdePorcentaje(0, 50)).toBe(0);
    expect(porcentajeDesdePrecio(0, 50)).toBe(0);
  });
});
