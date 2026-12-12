"use client";

import * as React from "react";
import { Autocomplete } from "@/components/ui/autocomplete";
import { useDebounce } from "@/hooks/use-debounce";
import {
  EstadoAdmision,
  formatPacienteDocumento,
  formatPacienteNombre,
  useAdmisiones,
} from "@/modules/recepcion/admisiones";

interface AdmisionSelectProps {
  readonly value: string;
  readonly onValueChange: (value: string) => void;
}

/** Busca admisiones por número o paciente; se excluyen las canceladas. */
export function AdmisionSelect({ value, onValueChange }: AdmisionSelectProps) {
  const [search, setSearch] = React.useState("");
  const debounced = useDebounce(search, 300);
  const { data, isLoading } = useAdmisiones({
    page: 1,
    pageSize: 15,
    search: debounced || undefined,
  });

  const options = React.useMemo(
    () =>
      (data?.items ?? [])
        .filter((a) => a.estado !== EstadoAdmision.Cancelada)
        .map((a) => ({
          value: String(a.id),
          label: `${a.numero} · ${a.pacienteNombre || formatPacienteNombre(a.paciente)}`,
          description: a.pacienteDocumento || formatPacienteDocumento(a.paciente),
        })),
    [data]
  );

  return (
    <Autocomplete
      value={value}
      onValueChange={onValueChange}
      options={options}
      isLoading={isLoading}
      onSearchChange={setSearch}
      placeholder="Buscar admisión por número o paciente..."
      emptyText="Sin admisiones"
    />
  );
}
