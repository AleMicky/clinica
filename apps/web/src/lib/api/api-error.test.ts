import { AxiosError, AxiosHeaders, type AxiosResponse } from "axios";
import { describe, expect, it } from "vitest";

import { getApiErrorInfo, getApiErrorMessage } from "./api-error";

function axiosError(status: number, data: unknown = undefined): AxiosError {
  const config = { headers: new AxiosHeaders() };
  const response = { status, statusText: "", headers: {}, config, data } as AxiosResponse;

  return new AxiosError("Request failed", "ERR_BAD_REQUEST", config, null, response);
}

describe("getApiErrorMessage", () => {
  it("prefiere el detalle que envía la API", () => {
    expect(getApiErrorMessage(axiosError(409, { detail: "La venta ya está anulada." }))).toBe(
      "La venta ya está anulada.",
    );
  });

  it("une los errores de validación por campo", () => {
    const error = axiosError(400, { errors: { Nombre: ["Es obligatorio"], Codigo: "Duplicado" } });

    expect(getApiErrorMessage(error)).toBe("Nombre: Es obligatorio\nCodigo: Duplicado");
  });

  it("acepta errores como lista de textos u objetos", () => {
    const error = axiosError(400, { errors: ["Primero", { message: "Segundo" }] });

    expect(getApiErrorMessage(error)).toBe("Primero\nSegundo");
  });

  it("usa un mensaje por código de estado cuando no hay detalle", () => {
    expect(getApiErrorMessage(axiosError(401))).toContain("incorrectos");
    expect(getApiErrorMessage(axiosError(403))).toContain("autorización");
    expect(getApiErrorMessage(axiosError(404))).toContain("no fue encontrado");
    expect(getApiErrorMessage(axiosError(409))).toContain("conflicto");
    expect(getApiErrorMessage(axiosError(429))).toContain("Demasiados intentos");
    expect(getApiErrorMessage(axiosError(500))).toContain("error interno");
  });

  it("maneja errores que no son de axios", () => {
    expect(getApiErrorMessage(new Error("Falló"))).toBe("Falló");
    expect(getApiErrorMessage("raro")).toBe("Ocurrió un error inesperado.");
  });
});

describe("getApiErrorInfo", () => {
  it("titula el 403 como acceso denegado", () => {
    const info = getApiErrorInfo(axiosError(403));

    expect(info.title).toBe("Acceso denegado");
    expect(info.status).toBe(403);
  });

  it("titula el 400 como error de validación y respeta el título de la API", () => {
    expect(getApiErrorInfo(axiosError(400)).title).toBe("Error de Validación");
    expect(getApiErrorInfo(axiosError(422, { title: "Datos inválidos" })).title).toBe("Datos inválidos");
  });

  it("usa un título genérico para otros códigos", () => {
    expect(getApiErrorInfo(axiosError(500)).title).toBe("Error");
  });
});
