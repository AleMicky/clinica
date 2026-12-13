"use client";

import * as React from "react";
import { Controller, useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { CheckCircle2, ClipboardPlus } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { DatePicker } from "@/components/ui/date-picker";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { OptionSelect } from "@/components/shared/option-select";
import { PacientePicker } from "../../shared/paciente-picker";
import { CamaSelect, FieldError } from "../../internacion/components/internacion-dialogs";
import {
  useCerrarEmergencia,
  useRegistrarEmergencia,
} from "../hooks/use-emergencias";
import {
  cerrarEmergenciaSchema,
  combinarFechaHora,
  nuevaEmergenciaSchema,
  validarIngreso,
  type CerrarEmergenciaFormValues,
  type NuevaEmergenciaFormValues,
} from "../schemas/emergencia.schema";
import type { EmergenciaResponse } from "../types/emergencia.types";

interface BaseProps {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
}

function pad(n: number): string {
  return String(n).padStart(2, "0");
}

/** Valores iniciales: sin paciente y con la fecha y hora actuales como ingreso. */
function valoresNuevaEmergencia(): NuevaEmergenciaFormValues {
  const ahora = new Date();
  return {
    pacienteId: "",
    fechaIngreso: `${ahora.getFullYear()}-${pad(ahora.getMonth() + 1)}-${pad(ahora.getDate())}`,
    horaIngreso: `${pad(ahora.getHours())}:${pad(ahora.getMinutes())}`,
    motivoConsulta: "",
  };
}

export function NuevaEmergenciaDialog({ open, onOpenChange }: BaseProps) {
  const registrar = useRegistrarEmergencia();
  const {
    control,
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<NuevaEmergenciaFormValues>({
    resolver: zodResolver(nuevaEmergenciaSchema),
    defaultValues: valoresNuevaEmergencia(),
  });

  React.useEffect(() => {
    if (open) reset(valoresNuevaEmergencia());
  }, [open, reset]);

  const onSubmit = handleSubmit(async (values) => {
    const errorIngreso = validarIngreso(values.fechaIngreso, values.horaIngreso);
    if (errorIngreso) {
      setError("horaIngreso", { message: errorIngreso });
      return;
    }
    try {
      const r = await registrar.mutateAsync({
        pacienteId: Number(values.pacienteId),
        motivoConsulta: values.motivoConsulta,
        fechaHoraIngreso: combinarFechaHora(values.fechaIngreso, values.horaIngreso)?.toISOString(),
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
        <div className="grid grid-cols-2 gap-3">
          <div className="space-y-1.5">
            <Label htmlFor="eme-fecha">
              Fecha de ingreso <span className="text-destructive">*</span>
            </Label>
            <Controller
              control={control}
              name="fechaIngreso"
              render={({ field }) => (
                <DatePicker
                  id="eme-fecha"
                  value={field.value}
                  onChange={field.onChange}
                  maxDate={valoresNuevaEmergencia().fechaIngreso}
                  error={Boolean(errors.fechaIngreso)}
                />
              )}
            />
            <FieldError message={errors.fechaIngreso?.message} />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="eme-hora">
              Hora de ingreso <span className="text-destructive">*</span>
            </Label>
            <Input id="eme-hora" type="time" aria-invalid={Boolean(errors.horaIngreso)} {...register("horaIngreso")} />
            <FieldError message={errors.horaIngreso?.message} />
          </div>
        </div>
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
      </div>
    </FormDialog>
  );
}

interface EmergenciaDialogProps extends BaseProps {
  readonly emergencia: EmergenciaResponse;
  /** Se invoca tras cerrar con éxito (p. ej. para mostrar la cuenta). */
  readonly onCerrada?: (estado: CerrarEmergenciaFormValues["estado"]) => void;
}

export function CerrarEmergenciaDialog({ open, onOpenChange, emergencia, onCerrada }: EmergenciaDialogProps) {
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
      toast.success(
        internando
          ? "Emergencia cerrada y paciente internado."
          : "Emergencia cerrada: la cuenta se envió a caja para su cobro.",
      );
      onOpenChange(false);
      onCerrada?.(values.estado);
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
          <Controller
            control={control}
            name="estado"
            render={({ field }) => (
              <OptionSelect
                id="eme-estado"
                value={field.value}
                onChange={field.onChange}
                options={[
                  { value: "alta", label: "Alta" },
                  { value: "internado", label: "Internado" },
                  { value: "derivado", label: "Derivado" },
                ]}
              />
            )}
          />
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
