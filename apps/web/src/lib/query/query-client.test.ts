import { describe, expect, it, vi } from "vitest";

import { makeQueryClient } from "./query-client";

describe("makeQueryClient", () => {
  it("notifica los errores de las consultas", async () => {
    const onError = vi.fn();
    const client = makeQueryClient(onError);

    await expect(
      client.fetchQuery({ queryKey: ["x"], queryFn: () => Promise.reject(new Error("fallo")), retry: false }),
    ).rejects.toThrow();

    expect(onError).toHaveBeenCalledTimes(1);
  });

  it("no notifica cuando la consulta pide omitir el error global", async () => {
    const onError = vi.fn();
    const client = makeQueryClient(onError);

    await expect(
      client.fetchQuery({
        queryKey: ["y"],
        queryFn: () => Promise.reject(new Error("fallo")),
        retry: false,
        meta: { skipGlobalError: true },
      }),
    ).rejects.toThrow();

    expect(onError).not.toHaveBeenCalled();
  });

  it("no reintenta las mutaciones", () => {
    expect(makeQueryClient().getDefaultOptions().mutations?.retry).toBe(0);
  });
});
