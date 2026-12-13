import { describe, expect, it } from "vitest";
import { construirPayloadInsumos, emergenciaAdmiteInsumos, validarStockInsumos } from "./emergencia-insumos.logic";

const fila = { productoId: 5, cantidad: "2", observacion: "  Vía IV " };

describe("construirPayloadInsumos", () => {
  it("usa el almacén predeterminado y arma una línea por fila", () => {
    const r = construirPayloadInsumos(
      { almacenId: 0, filas: [fila, { productoId: 7, cantidad: "1,5", observacion: "" }] },
      9,
    );
    expect(r).toEqual({
      ok: true,
      payload: {
        insumos: [
          { almacenId: 9, productoId: 5, cantidad: 2, observacion: "Vía IV" },
          { almacenId: 9, productoId: 7, cantidad: 1.5, observacion: null },
        ],
      },
    });
  });

  it("prefiere el almacén elegido", () => {
    const r = construirPayloadInsumos({ almacenId: 3, filas: [fila] }, 9);
    expect(r).toMatchObject({ ok: true, payload: { insumos: [{ almacenId: 3 }] } });
  });

  it("rechaza sin almacén", () => {
    expect(construirPayloadInsumos({ almacenId: 0, filas: [fila] }, null)).toMatchObject({
      ok: false,
      campo: "almacenId",
    });
  });

  it("señala la fila con producto o cantidad inválidos", () => {
    expect(construirPayloadInsumos({ almacenId: 1, filas: [fila, { ...fila, productoId: 0 }] }, null)).toMatchObject({
      ok: false,
      campo: "productoId",
      fila: 1,
    });
    expect(construirPayloadInsumos({ almacenId: 1, filas: [{ ...fila, cantidad: "0" }] }, null)).toMatchObject({
      ok: false,
      campo: "cantidad",
      fila: 0,
    });
    expect(construirPayloadInsumos({ almacenId: 1, filas: [{ ...fila, cantidad: "abc" }] }, null)).toMatchObject({
      ok: false,
      campo: "cantidad",
      fila: 0,
    });
  });
});

describe("emergenciaAdmiteInsumos", () => {
  it("solo mientras está en curso", () => {
    expect(emergenciaAdmiteInsumos("enEspera")).toBe(true);
    expect(emergenciaAdmiteInsumos("enAtencion")).toBe(true);
    expect(emergenciaAdmiteInsumos("alta")).toBe(false);
  });
});

describe("validarStockInsumos", () => {
  it("acepta lo que cabe en el stock disponible", () => {
    expect(validarStockInsumos([{ productoId: 1, cantidad: "10" }], { 1: 10 })).toBeNull();
  });

  it("rechaza lo que supera el disponible y nombra el producto", () => {
    const r = validarStockInsumos([{ productoId: 1, cantidad: "11" }], { 1: 10 }, { 1: "Suero" });
    expect(r).toEqual({ fila: 0, mensaje: "Suero: stock insuficiente (disponible 10, pedido 11)" });
  });

  it("acumula las filas repetidas del mismo producto", () => {
    const r = validarStockInsumos(
      [
        { productoId: 1, cantidad: "6" },
        { productoId: 2, cantidad: "1" },
        { productoId: 1, cantidad: "6" },
      ],
      { 1: 10, 2: 5 },
    );
    expect(r).toMatchObject({ fila: 2 });
  });

  it("avisa cuando no hay existencia en el almacén", () => {
    const r = validarStockInsumos([{ productoId: 3, cantidad: "1" }], {});
    expect(r).toMatchObject({ fila: 0, mensaje: expect.stringContaining("sin stock") });
  });

  it("ignora filas sin producto o con cantidad inválida (las valida otra regla)", () => {
    expect(validarStockInsumos([{ productoId: 0, cantidad: "5" }, { productoId: 1, cantidad: "abc" }], {})).toBeNull();
  });
});
