import { describe, expect, it } from "vitest";
import { construirPayloadServicios, totalCarrito, totalFila, type ServicioCarritoItem } from "./emergencia-servicios.logic";

const item = (o: Partial<ServicioCarritoItem> = {}): ServicioCarritoItem => ({
  servicioId: 1,
  nombre: "Consulta de urgencia",
  precio: "80",
  cantidad: "1",
  medicoId: "",
  ...o,
});

describe("totales del carrito", () => {
  it("multiplica precio por cantidad aceptando coma decimal", () => {
    expect(totalFila(item({ precio: "12,5", cantidad: "2" }))).toBe(25);
  });

  it("una fila inválida no suma", () => {
    expect(totalFila(item({ cantidad: "0" }))).toBe(0);
    expect(totalFila(item({ precio: "abc" }))).toBe(0);
    expect(totalCarrito([item(), item({ servicioId: 2, precio: "x" })])).toBe(80);
  });
});

describe("construirPayloadServicios", () => {
  it("arma una línea por servicio con el médico opcional", () => {
    const r = construirPayloadServicios([item({ medicoId: "7", cantidad: "2" }), item({ servicioId: 2, precio: "0" })]);
    expect(r).toEqual({
      ok: true,
      payload: {
        servicios: [
          { servicioId: 1, medicoId: 7, cantidad: 2, precioUnitario: 80 },
          { servicioId: 2, medicoId: null, cantidad: 1, precioUnitario: 0 },
        ],
      },
    });
  });

  it("rechaza un carrito vacío", () => {
    expect(construirPayloadServicios([])).toMatchObject({ ok: false });
  });

  it("señala el servicio con cantidad o precio inválidos", () => {
    expect(construirPayloadServicios([item({ cantidad: "0" })])).toMatchObject({ ok: false, servicioId: 1 });
    expect(construirPayloadServicios([item({ servicioId: 4, precio: "-1" })])).toMatchObject({ ok: false, servicioId: 4 });
  });
});
