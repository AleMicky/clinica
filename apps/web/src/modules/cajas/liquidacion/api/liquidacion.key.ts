export const liquidacionKeys = {
  all: ["liquidaciones"] as const,
  lists: () => [...liquidacionKeys.all, "list"] as const,
  list: (params?: Record<string, unknown>) =>
    [...liquidacionKeys.lists(), params] as const,
  turnosPorLiquidar: () => [...liquidacionKeys.all, "turnos-por-liquidar"] as const,
};
