import { beforeEach, describe, expect, it, vi } from "vitest";

const { get, post } = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn() }));

vi.mock("@/lib/api/api-client", () => ({ apiClient: { get, post } }));

import { getMe, login } from "./auth.api";

describe("auth.api", () => {
  beforeEach(() => {
    get.mockReset();
    post.mockReset();
  });

  it("getMe devuelve el usuario de la sesión", async () => {
    get.mockResolvedValue({ data: { id: 1, userName: "ana" } });

    await expect(getMe()).resolves.toEqual({ id: 1, userName: "ana" });
    expect(get).toHaveBeenCalledWith("/auth/me");
  });

  it("getMe devuelve null cuando no hay sesión (401)", async () => {
    get.mockRejectedValue(new Error("401"));

    await expect(getMe()).resolves.toBeNull();
  });

  it("getMe no depende de ningún token en localStorage", async () => {
    localStorage.clear();
    get.mockResolvedValue({ data: { id: 2 } });

    await expect(getMe()).resolves.toEqual({ id: 2 });
    expect(get).toHaveBeenCalledTimes(1);
  });

  it("login envía las credenciales a /auth/login", async () => {
    post.mockResolvedValue({ data: { accessToken: "t", expiresAt: "x", debeCambiarPassword: false } });

    await login({ userName: "ana", password: "Clave1" });

    expect(post).toHaveBeenCalledWith("/auth/login", { userName: "ana", password: "Clave1" });
  });
});
