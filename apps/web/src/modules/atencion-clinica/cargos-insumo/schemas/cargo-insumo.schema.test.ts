import { describe, expect, it } from "vitest";
import { cargoInsumoSchema, insumosAPayload, totalInsumos } from "./cargo-insumo.schema";

const fila = { productoId: 1, nombre: "Gasa", stock: 10, cantidad: "3", precioUnitario: "2.5" };

describe("cargoInsumoSchema", () => {
  it("exige al menos un insumo", () => {
    expect(cargoInsumoSchema.safeParse({ insumos: [] }).success).toBe(false);
    expect(cargoInsumoSchema.safeParse({ insumos: [fila] }).success).toBe(true);
  });

  it("rechaza cantidades inválidas o mayores al stock", () => {
    expect(cargoInsumoSchema.safeParse({ insumos: [{ ...fila, cantidad: "0" }] }).success).toBe(false);
    expect(cargoInsumoSchema.safeParse({ insumos: [{ ...fila, cantidad: "abc" }] }).success).toBe(false);
    expect(cargoInsumoSchema.safeParse({ insumos: [{ ...fila, cantidad: "11" }] }).success).toBe(false);
  });

  it("rechaza precios negativos", () => {
    expect(cargoInsumoSchema.safeParse({ insumos: [{ ...fila, precioUnitario: "-1" }] }).success).toBe(false);
  });

  it("calcula el total y arma el payload", () => {
    expect(totalInsumos([fila, { ...fila, productoId: 2, cantidad: "2", precioUnitario: "10" }])).toBe(27.5);
    expect(insumosAPayload([fila])).toEqual([{ productoId: 1, cantidad: 3, precioUnitario: 2.5 }]);
  });
});
