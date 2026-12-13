"use client";

import * as React from "react";
import { Controller, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { ArrowLeftRight, BedDouble, LogOut, Plus } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { OptionSelect } from "@/components/shared/option-select";
import { AdmisionSelect } from "../../shared/admision-select";
import {
  useAltaInternacion,
  useCamas,
  useGuardarCama,
  useIngresarInternacion,
  useTrasladarInternacion,
} from "../hooks/use-internaciones";
import {
  altaSchema,
  camaSchema,
  ingresoSchema,
  trasladoSchema,
  type AltaFormValues,
  type CamaFormValues,
  type IngresoFormValues,
  type TrasladoFormValues,
} from "../schemas/internacion.schema";
import type { CamaResponse, InternacionResponse } from "../types/internacion.types";

interface BaseProps {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
}

export function FieldError({ message }: { readonly message?: string }) {
  if (!message) return null;
  return <p className="text-[11px] font-medium text-destructive">{message}</p>;
}

export function CamaSelect({
  value,
  onChange,
  excluirId,
}: {
  readonly value: string;
  readonly onChange: (v: string) => void;
  readonly excluirId?: number;
}) {
  const { data: camas = [], isLoading } = useCamas("disponible");
  const disponibles = camas.filter((c) => c.id !== excluirId);
  return (
    <OptionSelect
      value={value}
      onChange={onChange}
      disabled={isLoading}
      placeholder={
        disponibles.length === 0 && !isLoading ? "No hay camas disponibles" : "Seleccione una cama"
      }
      options={disponibles.map((c) => ({
        value: String(c.id),
        label: `${c.codigo}${c.ubicacion ? ` · ${c.ubicacion}` : ""}`,
      }))}
    />
  );
}

export function IngresoDialog({ open, onOpenChange }: BaseProps) {
  const ingresar = useIngresarInternacion();
  const {
    control,
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<IngresoFormValues>({
    resolver: zodResolver(ingresoSchema),
    defaultValues: { admisionId: "", camaId: "", motivoIngreso: "", diagnostico: "" },
  });

  React.useEffect(() => {
    if (open) reset();
  }, [open, reset]);

  const onSubmit = handleSubmit(async (values) => {
    try {
      const r = await ingresar.mutateAsync({
        admisionId: Number(values.admisionId),
        camaId: Number(values.camaId),
        motivoIngreso: values.motivoIngreso,
        diagnostico: values.diagnostico || null,
      });
      toast.success(`Internación ${r.numero} registrada.`);
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Nuevo ingreso a internación"
      description="El paciente debe tener una admisión registrada en Recepción."
      icon={Plus}
      size="lg"
      onSubmit={onSubmit}
      isSubmitting={ingresar.isPending}
      submitLabel="Registrar ingreso"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label>Admisión <span className="text-destructive">*</span></Label>
          <Controller
            control={control}
            name="admisionId"
            render={({ field }) => <AdmisionSelect value={field.value} onValueChange={field.onChange} />}
          />
          <FieldError message={errors.admisionId?.message} />
        </div>
        <div className="space-y-1.5">
          <Label>Cama <span className="text-destructive">*</span></Label>
          <Controller
            control={control}
            name="camaId"
            render={({ field }) => <CamaSelect value={field.value} onChange={field.onChange} />}
          />
          <FieldError message={errors.camaId?.message} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="int-motivo">Motivo de ingreso <span className="text-destructive">*</span></Label>
          <Textarea id="int-motivo" rows={2} aria-invalid={Boolean(errors.motivoIngreso)} {...register("motivoIngreso")} />
          <FieldError message={errors.motivoIngreso?.message} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="int-diag">Diagnóstico</Label>
          <Input id="int-diag" aria-invalid={Boolean(errors.diagnostico)} {...register("diagnostico")} />
          <FieldError message={errors.diagnostico?.message} />
        </div>
      </div>
    </FormDialog>
  );
}

interface InternacionDialogProps extends BaseProps {
  readonly internacion: InternacionResponse;
}

export function TrasladoDialog({ open, onOpenChange, internacion }: InternacionDialogProps) {
  const trasladar = useTrasladarInternacion();
  const {
    control,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<TrasladoFormValues>({
    resolver: zodResolver(trasladoSchema),
    defaultValues: { camaId: "" },
  });

  React.useEffect(() => {
    if (open) reset();
  }, [open, reset]);

  const onSubmit = handleSubmit(async (values) => {
    try {
      await trasladar.mutateAsync({ id: internacion.id, camaId: Number(values.camaId) });
      toast.success("Paciente trasladado.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Trasladar a ${internacion.pacienteNombre}`}
      description={`Cama actual: ${internacion.camaCodigo}`}
      icon={ArrowLeftRight}
      size="md"
      onSubmit={onSubmit}
      isSubmitting={trasladar.isPending}
      submitLabel="Trasladar"
    >
      <div className="space-y-1.5">
        <Label>Cama de destino <span className="text-destructive">*</span></Label>
        <Controller
          control={control}
          name="camaId"
          render={({ field }) => (
            <CamaSelect value={field.value} onChange={field.onChange} excluirId={internacion.camaId} />
          )}
        />
        <FieldError message={errors.camaId?.message} />
      </div>
    </FormDialog>
  );
}

export function AltaDialog({ open, onOpenChange, internacion }: InternacionDialogProps) {
  const alta = useAltaInternacion();
  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<AltaFormValues>({
    resolver: zodResolver(altaSchema),
    defaultValues: { motivoAlta: "" },
  });

  React.useEffect(() => {
    if (open) reset();
  }, [open, reset]);

  const onSubmit = handleSubmit(async (values) => {
    try {
      await alta.mutateAsync({ id: internacion.id, motivoAlta: values.motivoAlta });
      toast.success("Alta registrada. La cama quedó disponible.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Dar de alta a ${internacion.pacienteNombre}`}
      description={`Internación ${internacion.numero} · cama ${internacion.camaCodigo}`}
      icon={LogOut}
      size="md"
      onSubmit={onSubmit}
      isSubmitting={alta.isPending}
      submitLabel="Registrar alta"
    >
      <div className="space-y-1.5">
        <Label htmlFor="alta-motivo">Motivo del alta <span className="text-destructive">*</span></Label>
        <Textarea id="alta-motivo" rows={3} aria-invalid={Boolean(errors.motivoAlta)} {...register("motivoAlta")} />
        <FieldError message={errors.motivoAlta?.message} />
      </div>
    </FormDialog>
  );
}

interface CamaDialogProps extends BaseProps {
  readonly cama?: CamaResponse | null;
}

export function CamaDialog({ open, onOpenChange, cama }: CamaDialogProps) {
  const guardar = useGuardarCama();
  const ocupada = cama?.estado === "ocupada";
  const {
    register,
    control,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CamaFormValues>({
    resolver: zodResolver(camaSchema),
    defaultValues: { codigo: "", ubicacion: "", estado: "disponible" },
  });

  React.useEffect(() => {
    if (open) {
      reset({
        codigo: cama?.codigo ?? "",
        ubicacion: cama?.ubicacion ?? "",
        estado: cama?.estado ?? "disponible",
      });
    }
  }, [open, cama, reset]);

  const onSubmit = handleSubmit(async (values) => {
    try {
      await guardar.mutateAsync({
        id: cama?.id,
        data: { codigo: values.codigo, ubicacion: values.ubicacion || null, estado: values.estado },
      });
      toast.success(cama ? "Cama actualizada." : "Cama creada.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={cama ? `Editar cama ${cama.codigo}` : "Nueva cama"}
      icon={BedDouble}
      size="md"
      onSubmit={onSubmit}
      isSubmitting={guardar.isPending}
      submitLabel="Guardar"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label htmlFor="cama-codigo">Código <span className="text-destructive">*</span></Label>
          <Input id="cama-codigo" aria-invalid={Boolean(errors.codigo)} {...register("codigo")} />
          <FieldError message={errors.codigo?.message} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="cama-ubic">Ubicación</Label>
          <Input
            id="cama-ubic"
            placeholder="Piso, sala o servicio"
            aria-invalid={Boolean(errors.ubicacion)}
            {...register("ubicacion")}
          />
          <FieldError message={errors.ubicacion?.message} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="cama-estado">Estado</Label>
          <Controller
            control={control}
            name="estado"
            render={({ field }) => (
              <OptionSelect
                id="cama-estado"
                value={field.value}
                onChange={field.onChange}
                disabled={ocupada}
                options={[
                  ...(ocupada ? [{ value: "ocupada", label: "Ocupada (por una internación)" }] : []),
                  { value: "disponible", label: "Disponible" },
                  { value: "mantenimiento", label: "En mantenimiento" },
                ]}
              />
            )}
          />
          <FieldError message={errors.estado?.message} />
        </div>
      </div>
    </FormDialog>
  );
}
