"use client";

import * as React from "react";
import { Controller, useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { CheckCircle2, ClipboardPlus, HeartPulse } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { PacientePicker } from "../../shared/paciente-picker";
import { CamaSelect, FieldError } from "../../internacion/components/internacion-dialogs";
import {
  useActualizarTriaje,
  useCerrarEmergencia,
  useRegistrarEmergencia,
} from "../hooks/use-emergencias";
import {
  cerrarEmergenciaSchema,
  nuevaEmergenciaSchema,
  triajeSchema,
  type CerrarEmergenciaFormValues,
  type NuevaEmergenciaFormValues,
  type TriajeFormValues,
} from "../schemas/emergencia.schema";
import {
  PRIORIDADES,
  type EmergenciaResponse,
  type PrioridadTriaje,
} from "../types/emergencia.types";

interface BaseProps {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
}

const SELECT_CLASS = "h-9 w-full rounded-md border border-input bg-background px-2 text-sm";

function PrioridadSelect({
  value,
  onChange,
}: {
  readonly value: PrioridadTriaje;
  readonly onChange: (v: PrioridadTriaje) => void;
}) {
  return (
    <select value={value} onChange={(e) => onChange(e.target.value as PrioridadTriaje)} className={SELECT_CLASS}>
      {PRIORIDADES.map((p) => (
        <option key={p.value} value={p.value}>
          {p.label}
        </option>
      ))}
    </select>
  );
}

const VALORES_NUEVA: NuevaEmergenciaFormValues = {
  pacienteId: "",
  motivoConsulta: "",
  prioridad: "urgencia",
};

export function NuevaEmergenciaDialog({ open, onOpenChange }: BaseProps) {
  const registrar = useRegistrarEmergencia();
  const {
    control,
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<NuevaEmergenciaFormValues>({
    resolver: zodResolver(nuevaEmergenciaSchema),
    defaultValues: VALORES_NUEVA,
  });

  React.useEffect(() => {
    if (open) reset(VALORES_NUEVA);
  }, [open, reset]);

  const onSubmit = handleSubmit(async (values) => {
    try {
      const r = await registrar.mutateAsync({
        pacienteId: Number(values.pacienteId),
        motivoConsulta: values.motivoConsulta,
        prioridad: values.prioridad,
      });
      toast.success(`Emergencia ${r.numero} registrada.`);
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Nueva emergencia"
      description="Busque al paciente; si no existe, regístrelo desde aquí. No requiere admisión previa."
      icon={ClipboardPlus}
      size="2xl"
      onSubmit={onSubmit}
      isSubmitting={registrar.isPending}
      submitLabel="Registrar emergencia"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label>
            Paciente <span className="text-destructive">*</span>
          </Label>
          <Controller
            control={control}
            name="pacienteId"
            render={({ field }) => <PacientePicker value={field.value} onValueChange={field.onChange} />}
          />
          <FieldError message={errors.pacienteId?.message} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="eme-motivo">Motivo de consulta <span className="text-destructive">*</span></Label>
          <Textarea id="eme-motivo" rows={2} aria-invalid={Boolean(errors.motivoConsulta)} {...register("motivoConsulta")} />
          <FieldError message={errors.motivoConsulta?.message} />
        </div>
        <div className="space-y-1.5">
          <Label>Prioridad de triaje</Label>
          <Controller
            control={control}
            name="prioridad"
            render={({ field }) => <PrioridadSelect value={field.value} onChange={field.onChange} />}
          />
        </div>
      </div>
    </FormDialog>
  );
}

interface EmergenciaDialogProps extends BaseProps {
  readonly emergencia: EmergenciaResponse;
}

export function TriajeDialog({ open, onOpenChange, emergencia }: EmergenciaDialogProps) {
  const actualizar = useActualizarTriaje();
  const { control, handleSubmit, reset } = useForm<TriajeFormValues>({
    resolver: zodResolver(triajeSchema),
    defaultValues: { prioridad: emergencia.prioridad },
  });

  React.useEffect(() => {
    if (open) reset({ prioridad: emergencia.prioridad });
  }, [open, emergencia, reset]);

  const onSubmit = handleSubmit(async (values) => {
    try {
      await actualizar.mutateAsync({ id: emergencia.id, data: { prioridad: values.prioridad } });
      toast.success("Triaje actualizado.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Triaje · ${emergencia.pacienteNombre}`}
      description={`${emergencia.numero} · ${emergencia.motivoConsulta}`}
      icon={HeartPulse}
      size="md"
      onSubmit={onSubmit}
      isSubmitting={actualizar.isPending}
      submitLabel="Guardar triaje"
    >
      <div className="space-y-1.5">
        <Label>Prioridad de triaje</Label>
        <Controller
          control={control}
          name="prioridad"
          render={({ field }) => <PrioridadSelect value={field.value} onChange={field.onChange} />}
        />
      </div>
    </FormDialog>
  );
}

export function CerrarEmergenciaDialog({ open, onOpenChange, emergencia }: EmergenciaDialogProps) {
  const cerrar = useCerrarEmergencia();
  const {
    control,
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CerrarEmergenciaFormValues>({
    resolver: zodResolver(cerrarEmergenciaSchema),
    defaultValues: { estado: "alta", conducta: "", camaId: "" },
  });
  const estado = useWatch({ control, name: "estado" });
  const internar = estado === "internado";

  React.useEffect(() => {
    if (open) reset();
  }, [open, reset]);

  const onSubmit = handleSubmit(async (values) => {
    const internando = values.estado === "internado";
    try {
      await cerrar.mutateAsync({
        id: emergencia.id,
        data: {
          estado: values.estado,
          conducta: values.conducta,
          camaId: internando ? Number(values.camaId) : null,
        },
      });
      toast.success(internando ? "Emergencia cerrada y paciente internado." : "Emergencia cerrada.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Cerrar emergencia · ${emergencia.pacienteNombre}`}
      description={emergencia.numero}
      icon={CheckCircle2}
      size="md"
      onSubmit={onSubmit}
      isSubmitting={cerrar.isPending}
      submitLabel="Cerrar emergencia"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label htmlFor="eme-estado">Destino</Label>
          <select id="eme-estado" className={SELECT_CLASS} {...register("estado")}>
            <option value="alta">Alta</option>
            <option value="internado">Internado</option>
            <option value="derivado">Derivado</option>
          </select>
        </div>
        {internar && (
          <div className="space-y-1.5">
            <Label>Cama de internación <span className="text-destructive">*</span></Label>
            <Controller
              control={control}
              name="camaId"
              render={({ field }) => <CamaSelect value={field.value} onChange={field.onChange} />}
            />
            <FieldError message={errors.camaId?.message} />
            <p className="text-[11px] text-muted-foreground">
              Se creará la internación con el motivo de la emergencia.
            </p>
          </div>
        )}
        <div className="space-y-1.5">
          <Label htmlFor="eme-conducta">Conducta <span className="text-destructive">*</span></Label>
          <Textarea id="eme-conducta" rows={3} aria-invalid={Boolean(errors.conducta)} {...register("conducta")} />
          <FieldError message={errors.conducta?.message} />
        </div>
      </div>
    </FormDialog>
  );
}
