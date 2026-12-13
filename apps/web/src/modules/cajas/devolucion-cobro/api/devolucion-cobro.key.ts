export const devolucionCobroKeys = {
  all: ["devoluciones-cobro"] as const,
  lists: () => [...devolucionCobroKeys.all, "list"] as const,
  list: (params?: Record<string, unknown>) =>
    [...devolucionCobroKeys.lists(), params] as const,
};
