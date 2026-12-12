import { beforeEach, describe, expect, it, vi } from "vitest";

const { withUrl } = vi.hoisted(() => ({ withUrl: vi.fn() }));

vi.mock("@microsoft/signalr", () => {
  const builder = {
    withUrl: (...args: unknown[]) => {
      withUrl(...args);
      return builder;
    },
    withAutomaticReconnect: () => builder,
    configureLogging: () => builder,
    build: () => ({}),
  };

  return {
    HubConnectionBuilder: function HubConnectionBuilder() {
      return builder;
    },
    LogLevel: { Information: 1, Warning: 3 },
  };
});

vi.mock("@/lib/env", () => ({ env: { apiUrl: "http://localhost:5011/api/v1" } }));

import { createNotificationConnection } from "./notification-connection";

describe("createNotificationConnection", () => {
  beforeEach(() => withUrl.mockClear());

  it("apunta al hub sin el prefijo /api/v1", () => {
    createNotificationConnection();

    expect(withUrl.mock.calls[0][0]).toBe("http://localhost:5011/hubs/notificaciones");
  });

  it("envía la cookie de sesión y la cabecera que la API exige en el negociado (POST)", () => {
    createNotificationConnection();

    expect(withUrl.mock.calls[0][1]).toMatchObject({
      withCredentials: true,
      headers: { "X-Clinica-Client": "web" },
    });
  });
});
