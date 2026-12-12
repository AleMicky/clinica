"use client";

import * as React from "react";
import { useDebounce } from "@/hooks/use-debounce";
import { AdmisionPacienteSection } from "@/modules/recepcion/admisiones/components/admision-paciente-section";
import { PacienteFormDialog } from "@/modules/recepcion/pacientes/components/paciente-form-dialog";
import { usePaciente, usePacientes } from "@/modules/recepcion/pacientes/hooks/use-pacientes";
import type { PacienteResponse } from "@/modules/recepcion/pacientes/types/paciente.types";

interface PacientePickerProps {
  readonly value: string;
  readonly onValueChange: (value: string) => void;
}

/**
 * Busca un paciente (documento, nombre o historia clínica) y, si no existe, permite registrarlo
 * con el mismo flujo que Admisiones; el paciente recién creado queda seleccionado.
 */
export function PacientePicker({ value, onValueChange }: PacientePickerProps) {
  const [search, setSearch] = React.useState("");
  const debounced = useDebounce(search, 300);
  const [modalOpen, setModalOpen] = React.useState(false);
  const [pacienteEditar, setPacienteEditar] = React.useState<PacienteResponse | null>(null);

  const { data, isLoading } = usePacientes({ search: debounced.trim() || undefined, pageSize: 20 });
  const { data: seleccionado } = usePaciente(Number(value), Boolean(value));
  const resultados = React.useMemo(() => data?.items ?? [], [data]);

  const abrirRegistro = (paciente?: PacienteResponse | null) => {
    setPacienteEditar(paciente ?? null);
    setModalOpen(true);
  };

  const alGuardar = (guardado: PacienteResponse) => {
    onValueChange(String(guardado.id));
    setSearch("");
  };

  return (
    <>
      <AdmisionPacienteSection
        selectedPaciente={value ? seleccionado : undefined}
        isPatientValid={Boolean(value && seleccionado)}
        patientSearch={search}
        setPatientSearch={setSearch}
        setSelectedPacienteId={onValueChange}
        filteredPacientes={resultados}
        isLoadingPacientes={isLoading}
        onOpenRegisterModal={abrirRegistro}
      />
      <PacienteFormDialog
        open={modalOpen}
        onOpenChange={setModalOpen}
        paciente={pacienteEditar}
        initialSearch={search}
        onSuccess={alGuardar}
      />
    </>
  );
}
