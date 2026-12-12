import { act, renderHook } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { useDerivedState } from "./use-derived-state";

describe("useDerivedState", () => {
  it("empieza con el valor derivado de la fuente", () => {
    const { result } = renderHook(() => useDerivedState("abc", (s) => s.toUpperCase()));

    expect(result.current[0]).toBe("ABC");
  });

  it("conserva los cambios locales mientras la fuente no cambia", () => {
    const { result, rerender } = renderHook(({ source }) => useDerivedState(source, (s) => s), {
      initialProps: { source: "uno" },
    });

    act(() => result.current[1]("editado"));
    rerender({ source: "uno" });

    expect(result.current[0]).toBe("editado");
  });

  it("se reinicia cuando la fuente cambia", () => {
    const { result, rerender } = renderHook(({ source }) => useDerivedState(source, (s) => s), {
      initialProps: { source: "uno" },
    });

    act(() => result.current[1]("editado"));
    rerender({ source: "dos" });

    expect(result.current[0]).toBe("dos");
  });

  it("solo recalcula al cambiar la fuente, no en cada render", () => {
    const derive = vi.fn((s: number) => s * 2);
    const { rerender } = renderHook(({ source }) => useDerivedState(source, derive), {
      initialProps: { source: 1 },
    });

    expect(derive).toHaveBeenCalledTimes(1);

    rerender({ source: 1 });
    expect(derive).toHaveBeenCalledTimes(1);

    rerender({ source: 2 });
    expect(derive).toHaveBeenCalledTimes(2);
  });

  it("permite estados funcionales", () => {
    const { result } = renderHook(() => useDerivedState(0, (s) => s));

    act(() => result.current[1]((prev) => prev + 5));

    expect(result.current[0]).toBe(5);
  });
});
