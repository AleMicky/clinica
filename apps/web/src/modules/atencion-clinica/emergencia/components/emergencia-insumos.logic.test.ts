import { describe, expect, it } from "vitest";
import { construirPayloadInsumos, emergenciaAdmiteInsumos } from "./emergencia-insumos.logic";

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
