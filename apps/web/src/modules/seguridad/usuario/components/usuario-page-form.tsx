"use client";

import * as React from "react";
import { useRouter } from "next/navigation";
import { useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";
import {
  ArrowLeft,
  Loader2,
  Save,
  User,
  KeyRound,
  Eye,
  EyeOff,
  Users,
  AtSign,
  Mail,
  Shield,
  ShieldCheck,
  Check,
  ShieldAlert,
} from "lucide-react";

import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Card,
  CardContent,
} from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import { Badge } from "@/components/ui/badge";
import { CatalogoAutocomplete } from "@/components/ui/catalogo-autocomplete";
import { DatePicker } from "@/components/ui/date-picker";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/utils";

import { usuarioSchema, type UsuarioFormValues } from "../schemas/usuario.schema";
import {
  useCreateUsuario,
  useUpdateUsuario,
  useUsuario,
} from "../hooks/use-usuarios";
import { useRoles } from "@/modules/seguridad/rol";

interface UsuarioPageFormProps {
  id?: number;
}

export function UsuarioPageForm({ id }: UsuarioPageFormProps) {
  const router = useRouter();
  const isEditing = Boolean(id && id > 0);

  const [showPassword, setShowPassword] = React.useState(false);

  // Queries & Mutations
  const { data: usuarioData, isLoading: isLoadingUsuario } = useUsuario(
    id || 0,
    isEditing
  );
  const { data: rolesData, isLoading: isLoadingRoles } = useRoles({
    pageSize: 100,
  });
  const roles = rolesData?.items ?? [];

  const createMutation = useCreateUsuario();
  const updateMutation = useUpdateUsuario();

  const {
    register,
    handleSubmit,
    reset,
    setValue,
    control,
    formState: { errors, isSubmitting },
  } = useForm<UsuarioFormValues>({
    resolver: zodResolver(usuarioSchema),
    defaultValues: {
      userName: "",
      email: "",
      password: "",
      activo: true,
      fechaIngreso: new Date().toISOString().split("T")[0],
      nombres: "",
      apellidoPaterno: "",
      apellidoMaterno: "",
      fechaNacimiento: "",
      tipoDocumento: "",
      numeroDocumento: "",
      extensionDocumento: "",
      complementoDocumento: "",
      genero: "",
      estadoCivil: "",
      roles: [],
    },
  });

  const rolesValue: string[] = useWatch({ control, name: "roles" }) || [];
  const tipoDocumentoValue: string = useWatch({ control, name: "tipoDocumento" }) || "";
  const extensionDocumentoValue: string = useWatch({ control, name: "extensionDocumento" }) || "";
  const generoValue: string = useWatch({ control, name: "genero" }) || "";
  const estadoCivilValue: string = useWatch({ control, name: "estadoCivil" }) || "";
  const activoValue: boolean = useWatch({ control, name: "activo" }) ?? true;
  const fechaNacimientoValue: string = useWatch({ control, name: "fechaNacimiento" }) || "";
  const fechaIngresoValue: string = useWatch({ control, name: "fechaIngreso" }) || "";
  const passwordValue: string = useWatch({ control, name: "password" }) || "";

  const passwordRequirements = React.useMemo(
    () => [
      { id: "length", label: "Mínimo 6 caracteres", met: passwordValue.length >= 6 },
      { id: "uppercase", label: "Al menos una mayúscula (A-Z)", met: /[A-Z]/.test(passwordValue) },
      { id: "lowercase", label: "Al menos una minúscula (a-z)", met: /[a-z]/.test(passwordValue) },
      { id: "digit", label: "Al menos un número (0-9)", met: /[0-9]/.test(passwordValue) },
    ],
    [passwordValue]
  );

  const passedRequirementsCount = passwordRequirements.filter((r) => r.met).length;
  const isPasswordValid = passedRequirementsCount === passwordRequirements.length;

  // Register custom autocompletes & fields
  React.useEffect(() => {
    register("tipoDocumento");
    register("extensionDocumento");
    register("genero");
    register("estadoCivil");
    register("roles");
    register("activo");
    register("fechaNacimiento");
    register("fechaIngreso");
  }, [register]);

  // Load existing user data in edit mode
  React.useEffect(() => {
    if (usuarioData && isEditing) {
      reset({
        userName: usuarioData.userName || "",
        email: usuarioData.email || "",
        password: "",
        activo: usuarioData.activo ?? true,
        fechaIngreso: "",
        nombres: usuarioData.persona?.nombres || "",
        apellidoPaterno: usuarioData.persona?.apellidoPaterno || "",
        apellidoMaterno: usuarioData.persona?.apellidoMaterno || "",
        fechaNacimiento: usuarioData.persona?.fechaNacimiento
          ? usuarioData.persona.fechaNacimiento.split("T")[0]
          : "",
        tipoDocumento: usuarioData.persona?.tipoDocumento || "",
        numeroDocumento: usuarioData.persona?.numeroDocumento || "",
        extensionDocumento: usuarioData.persona?.extensionDocumento || "",
        complementoDocumento: usuarioData.persona?.complementoDocumento || "",
        genero: usuarioData.persona?.genero || "",
        estadoCivil: usuarioData.persona?.estadoCivil || "",
        roles: usuarioData.roles ?? [],
      });
    }
  }, [usuarioData, isEditing, reset]);

  const handleToggleRole = (roleName: string) => {
    const current = new Set(rolesValue);
    if (current.has(roleName)) {
      current.delete(roleName);
    } else {
      current.add(roleName);
    }
    setValue("roles", Array.from(current), { shouldValidate: true });
  };

  const onSubmit = async (values: UsuarioFormValues) => {
    try {
      if (isEditing && id) {
        await updateMutation.mutateAsync({
          id,
          data: {
            userName: values.userName.trim(),
            email: values.email.trim(),
            roles: values.roles,
            activo: values.activo,
          },
        });
        toast.success(`Cuenta @${values.userName} actualizada correctamente.`);
      } else {
        if (
          !values.nombres?.trim() ||
          !values.apellidoPaterno?.trim() ||
          !values.tipoDocumento?.trim() ||
          !values.numeroDocumento?.trim()
        ) {
          toast.error("Por favor complete los campos requeridos de la persona.");
          return;
        }

        if (!values.fechaIngreso) {
          toast.error("Por favor seleccione la fecha de ingreso.");
          return;
        }

        await createMutation.mutateAsync({
          userName: values.userName.trim(),
          email: values.email.trim(),
          password: values.password?.trim() || undefined,
          fechaIngreso: values.fechaIngreso,
          roles: values.roles,
          persona: {
            nombres: values.nombres.trim(),
            apellidoPaterno: values.apellidoPaterno.trim(),
            apellidoMaterno: values.apellidoMaterno?.trim() || undefined,
            tipoDocumento: values.tipoDocumento.trim(),
            numeroDocumento: values.numeroDocumento.trim(),
            extensionDocumento: values.extensionDocumento?.trim() || undefined,
            complementoDocumento: values.complementoDocumento?.trim() || undefined,
            fechaNacimiento: values.fechaNacimiento?.trim() || undefined,
            genero: values.genero?.trim() || undefined,
            estadoCivil: values.estadoCivil?.trim() || undefined,
          },
        });
        toast.success(`Cuenta @${values.userName} creada exitosamente.`);
      }
      router.push("/seguridad/usuarios");
    } catch (error: unknown) {
      const err = error as {
        response?: { data?: { detail?: string; message?: string } };
        message?: string;
      };
      const errorMsg =
        err?.response?.data?.message ||
        err?.response?.data?.detail ||
        err?.message ||
        "Ocurrió un error al procesar la solicitud.";
      toast.error(errorMsg);
    }
  };

  const isSaving =
    createMutation.isPending || updateMutation.isPending || isSubmitting;

  if (isEditing && isLoadingUsuario) {
    return (
      <div className="flex flex-col gap-4 w-full p-2">
        <Skeleton className="h-10 w-64" />
        <Skeleton className="h-96 w-full rounded-xl" />
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-3.5 w-full pb-8">
      {/* Top Header Bar */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pb-3 border-b border-border/60">
        <div className="flex items-center gap-3">
          <Button
            variant="ghost"
            size="sm"
            onClick={() => router.push("/seguridad/usuarios")}
            className="h-8 px-2 text-xs gap-1.5 cursor-pointer text-muted-foreground hover:text-foreground shrink-0 rounded-lg"
          >
            <ArrowLeft className="size-4" />
            <span className="hidden sm:inline">Volver a Usuarios</span>
          </Button>

          <div className="h-5 w-px bg-border/60 shrink-0" />

          <div className="flex items-center gap-2.5 min-w-0">
            <div className="flex size-8 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0 shadow-2xs">
              <Users className="size-4" />
            </div>
            <div className="min-w-0">
              <div className="flex items-center gap-2">
                <h1 className="text-sm sm:text-base font-bold text-foreground truncate">
                  {isEditing ? `Editar Usuario: @${usuarioData?.userName || ""}` : "Registrar Nuevo Usuario"}
                </h1>
                <Badge
                  variant="outline"
                  className={cn(
                    "text-[10px] px-1.5 py-0 font-semibold h-4.5 hidden sm:inline-flex",
                    isEditing
                      ? "bg-primary/5 text-primary border-primary/20"
                      : "bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border-emerald-500/20"
                  )}
                >
                  {isEditing ? "Modo Edición" : "Nueva Cuenta"}
                </Badge>
              </div>
              <p className="text-[11px] text-muted-foreground truncate">
                {isEditing
                  ? "Actualice los parámetros de acceso, roles asignados y estado de la cuenta."
                  : "Defina los datos de filiación, credenciales de acceso y roles del usuario."}
              </p>
            </div>
          </div>
        </div>

        {/* Header Action Buttons */}
        <div className="flex items-center gap-2 self-end sm:self-auto shrink-0">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => router.push("/seguridad/usuarios")}
            disabled={isSaving}
            className="h-8 px-3 text-xs cursor-pointer rounded-lg"
          >
            Cancelar
          </Button>
          <Button
            type="button"
            size="sm"
            onClick={handleSubmit(onSubmit)}
            disabled={isSaving}
            className="h-8 px-3.5 text-xs gap-1.5 cursor-pointer shadow-2xs font-semibold rounded-lg"
          >
            {isSaving ? (
              <Loader2 className="size-3.5 animate-spin" />
            ) : (
              <Save className="size-3.5" />
            )}
            <span>{isEditing ? "Guardar Cambios" : "Crear Usuario"}</span>
          </Button>
        </div>
      </div>

      {/* Unified Form Card Container */}
      <form onSubmit={handleSubmit(onSubmit)} className="w-full space-y-4">
        <Card className="border border-border/70 shadow-2xs rounded-xl overflow-hidden bg-card">
          <CardContent className="p-4 sm:p-5 space-y-6">
            {/* SECCIÓN 1: DATOS PERSONALES */}
            <div className="space-y-3">
              <div className="flex items-center gap-2 pb-2 border-b border-border/60">
                <div className="size-6 rounded-md bg-primary/10 flex items-center justify-center text-primary shrink-0">
                  <User className="size-3.5" />
                </div>
                <div>
                  <h2 className="text-xs sm:text-sm font-bold text-foreground">
                    Información Personal y Filiatoria
                  </h2>
                  <p className="text-[11px] text-muted-foreground">
                    {isEditing
                      ? "Datos filiatorios de la persona vinculada."
                      : "Datos personales del titular de la cuenta."}
                  </p>
                </div>
              </div>

              {/* Grid de Nombres y Documento */}
              <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-12 gap-3">
                {/* Nombres */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-4">
                  <Label htmlFor="nombres" className="text-xs font-medium flex items-center gap-0.5">
                    Nombres {!isEditing && <span className="text-destructive">*</span>}
                  </Label>
                  <Input
                    id="nombres"
                    placeholder="ej. María Elena"
                    disabled={isEditing}
                    className={cn("w-full h-8 text-xs", errors.nombres && "border-destructive focus-visible:ring-destructive")}
                    {...register("nombres")}
                  />
                  {errors.nombres && (
                    <p className="text-[10px] text-destructive font-medium">{errors.nombres.message}</p>
                  )}
                </div>

                {/* Apellido Paterno */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-4">
                  <Label htmlFor="apellidoPaterno" className="text-xs font-medium flex items-center gap-0.5">
                    Apellido Paterno {!isEditing && <span className="text-destructive">*</span>}
                  </Label>
                  <Input
                    id="apellidoPaterno"
                    placeholder="ej. Gómez"
                    disabled={isEditing}
                    className={cn("w-full h-8 text-xs", errors.apellidoPaterno && "border-destructive focus-visible:ring-destructive")}
                    {...register("apellidoPaterno")}
                  />
                  {errors.apellidoPaterno && (
                    <p className="text-[10px] text-destructive font-medium">{errors.apellidoPaterno.message}</p>
                  )}
                </div>

                {/* Apellido Materno */}
                <div className="space-y-1 sm:col-span-2 md:col-span-1 lg:col-span-4">
                  <Label htmlFor="apellidoMaterno" className="text-xs font-medium">
                    Apellido Materno
                  </Label>
                  <Input
                    id="apellidoMaterno"
                    placeholder="ej. Pérez"
                    disabled={isEditing}
                    className="w-full h-8 text-xs"
                    {...register("apellidoMaterno")}
                  />
                </div>

                {/* Tipo Documento */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-3">
                  <Label htmlFor="tipoDocumento" className="text-xs font-medium flex items-center gap-0.5">
                    Tipo Documento {!isEditing && <span className="text-destructive">*</span>}
                  </Label>
                  <CatalogoAutocomplete
                    id="tipoDocumento"
                    codigo="TIPO_DOCUMENTO"
                    value={tipoDocumentoValue}
                    onValueChange={(val) => setValue("tipoDocumento", val || "", { shouldValidate: true })}
                    placeholder="Seleccionar tipo"
                    emptyText="Sin tipos"
                    disabled={isEditing}
                    error={Boolean(errors.tipoDocumento)}
                  />
                  {errors.tipoDocumento && (
                    <p className="text-[10px] text-destructive font-medium">{errors.tipoDocumento.message}</p>
                  )}
                </div>

                {/* Número Documento */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-3">
                  <Label htmlFor="numeroDocumento" className="text-xs font-medium flex items-center gap-0.5">
                    Número {!isEditing && <span className="text-destructive">*</span>}
                  </Label>
                  <Input
                    id="numeroDocumento"
                    placeholder="12345678"
                    disabled={isEditing}
                    className={cn("w-full font-mono h-8 text-xs", errors.numeroDocumento && "border-destructive focus-visible:ring-destructive")}
                    {...register("numeroDocumento")}
                  />
                  {errors.numeroDocumento && (
                    <p className="text-[10px] text-destructive font-medium">{errors.numeroDocumento.message}</p>
                  )}
                </div>

                {/* Extensión */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-3">
                  <Label htmlFor="extensionDocumento" className="text-xs font-medium">
                    Extensión
                  </Label>
                  <CatalogoAutocomplete
                    id="extensionDocumento"
                    codigo="EXTENSION_BOLIVIA"
                    value={extensionDocumentoValue}
                    onValueChange={(val) => setValue("extensionDocumento", val || "", { shouldValidate: true })}
                    placeholder="Extensión"
                    emptyText="Sin extensión"
                    disabled={isEditing}
                  />
                </div>

                {/* Complemento */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-3">
                  <Label htmlFor="complementoDocumento" className="text-xs font-medium">
                    Complemento
                  </Label>
                  <Input
                    id="complementoDocumento"
                    placeholder="ej. 1A"
                    disabled={isEditing}
                    className="w-full font-mono h-8 text-xs uppercase"
                    {...register("complementoDocumento")}
                  />
                </div>

                {/* Fecha Nacimiento */}
                <div
                  className={cn(
                    "space-y-1 sm:col-span-1 md:col-span-1",
                    isEditing ? "lg:col-span-4" : "lg:col-span-3"
                  )}
                >
                  <Label htmlFor="fechaNacimiento" className="text-xs font-medium">
                    Fecha de Nacimiento
                  </Label>
                  <DatePicker
                    id="fechaNacimiento"
                    value={fechaNacimientoValue}
                    onChange={(val) =>
                      setValue("fechaNacimiento", val, { shouldValidate: true })
                    }
                    placeholder="DD/MM/AAAA"
                    disabled={isEditing}
                    error={Boolean(errors.fechaNacimiento)}
                    maxDate={new Date().toISOString().split("T")[0]}
                    fromYear={1920}
                    toYear={new Date().getFullYear()}
                  />
                  {errors.fechaNacimiento && (
                    <p className="text-[10px] text-destructive font-medium">
                      {errors.fechaNacimiento.message}
                    </p>
                  )}
                </div>

                {/* Fecha de Ingreso (Requerido para crear empleado/usuario) */}
                {!isEditing && (
                  <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-3">
                    <Label
                      htmlFor="fechaIngreso"
                      className="text-xs font-medium flex items-center gap-0.5"
                    >
                      Fecha de Ingreso <span className="text-destructive">*</span>
                    </Label>
                    <DatePicker
                      id="fechaIngreso"
                      value={fechaIngresoValue}
                      onChange={(val) =>
                        setValue("fechaIngreso", val, { shouldValidate: true })
                      }
                      placeholder="DD/MM/AAAA"
                      error={Boolean(errors.fechaIngreso)}
                      maxDate={new Date().toISOString().split("T")[0]}
                      fromYear={1980}
                      toYear={new Date().getFullYear()}
                    />
                    {errors.fechaIngreso && (
                      <p className="text-[10px] text-destructive font-medium">
                        {errors.fechaIngreso.message}
                      </p>
                    )}
                  </div>
                )}

                {/* Género */}
                <div
                  className={cn(
                    "space-y-1 sm:col-span-1 md:col-span-1",
                    isEditing ? "lg:col-span-4" : "lg:col-span-3"
                  )}
                >
                  <Label htmlFor="genero" className="text-xs font-medium">
                    Género
                  </Label>
                  <CatalogoAutocomplete
                    id="genero"
                    codigo="GENERO"
                    value={generoValue}
                    onValueChange={(val) => setValue("genero", val || "", { shouldValidate: true })}
                    placeholder="Seleccione género"
                    emptyText="Sin datos"
                    disabled={isEditing}
                  />
                </div>

                {/* Estado Civil */}
                <div
                  className={cn(
                    "space-y-1 sm:col-span-2 md:col-span-1",
                    isEditing ? "lg:col-span-4" : "lg:col-span-3"
                  )}
                >
                  <Label htmlFor="estadoCivil" className="text-xs font-medium">
                    Estado Civil
                  </Label>
                  <CatalogoAutocomplete
                    id="estadoCivil"
                    codigo="ESTADO_CIVIL"
                    value={estadoCivilValue}
                    onValueChange={(val) => setValue("estadoCivil", val || "", { shouldValidate: true })}
                    placeholder="Seleccione estado civil"
                    emptyText="Sin datos"
                    disabled={isEditing}
                  />
                </div>
              </div>
            </div>

            {/* SECCIÓN 2: CREDENCIALES Y ACCESO */}
            <div className="space-y-3 pt-2">
              <div className="flex items-center gap-2 pb-2 border-b border-border/60">
                <div className="size-6 rounded-md bg-primary/10 flex items-center justify-center text-primary shrink-0">
                  <KeyRound className="size-3.5" />
                </div>
                <div>
                  <h2 className="text-xs sm:text-sm font-bold text-foreground">
                    Credenciales de Cuenta y Acceso
                  </h2>
                  <p className="text-[11px] text-muted-foreground">
                    Configuración de inicio de sesión y estado de la cuenta.
                  </p>
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-12 gap-3">
                {/* Nombre de Usuario */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-4">
                  <Label htmlFor="userName" className="text-xs font-medium flex items-center gap-0.5">
                    Nombre de Usuario <span className="text-destructive">*</span>
                  </Label>
                  <div className="relative">
                    <div className="absolute inset-y-0 left-0 pl-2.5 flex items-center pointer-events-none text-muted-foreground">
                      <AtSign className="size-3.5" />
                    </div>
                    <Input
                      id="userName"
                      placeholder="crodriguez"
                      className={cn("w-full pl-8 font-mono h-8 text-xs", errors.userName && "border-destructive focus-visible:ring-destructive")}
                      {...register("userName")}
                    />
                  </div>
                  {errors.userName && (
                    <p className="text-[10px] text-destructive font-medium">{errors.userName.message}</p>
                  )}
                </div>

                {/* Correo Electrónico */}
                <div className="space-y-1 sm:col-span-1 md:col-span-1 lg:col-span-4">
                  <Label htmlFor="email" className="text-xs font-medium flex items-center gap-0.5">
                    Correo Electrónico <span className="text-destructive">*</span>
                  </Label>
                  <div className="relative">
                    <div className="absolute inset-y-0 left-0 pl-2.5 flex items-center pointer-events-none text-muted-foreground">
                      <Mail className="size-3.5" />
                    </div>
                    <Input
                      id="email"
                      type="email"
                      placeholder="usuario@clinica.com"
                      className={cn("w-full pl-8 h-8 text-xs", errors.email && "border-destructive focus-visible:ring-destructive")}
                      {...register("email")}
                    />
                  </div>
                  {errors.email && (
                    <p className="text-[10px] text-destructive font-medium">{errors.email.message}</p>
                  )}
                </div>

                {/* Estado Activo */}
                <div className="space-y-1 sm:col-span-2 md:col-span-1 lg:col-span-4">
                  <Label htmlFor="activo" className="text-xs font-medium">
                    Estado de la Cuenta
                  </Label>
                  <div className="flex items-center justify-between h-8 px-3 rounded-md border border-input bg-muted/20">
                    <div className="flex items-center gap-2">
                      <Checkbox
                        id="activo"
                        checked={activoValue}
                        onCheckedChange={(checked) => setValue("activo", Boolean(checked))}
                      />
                      <Label htmlFor="activo" className="text-xs font-medium cursor-pointer">
                        {activoValue ? "Cuenta Habilitada" : "Cuenta Bloqueada"}
                      </Label>
                    </div>
                    <Badge
                      variant="outline"
                      className={cn(
                        "text-[9px] px-1.5 py-0 font-semibold uppercase tracking-wider",
                        activoValue
                          ? "bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border-emerald-500/20"
                          : "bg-destructive/10 text-destructive border-destructive/20"
                      )}
                    >
                      {activoValue ? "Activo" : "Inactivo"}
                    </Badge>
                  </div>
                </div>

                {/* Contraseña (solo al crear) */}
                {!isEditing && (
                  <div className="space-y-2 sm:col-span-2 md:col-span-3 lg:col-span-12">
                    <div className="flex items-center justify-between">
                      <Label htmlFor="password" className="text-xs font-medium flex items-center gap-1">
                        <span>Contraseña de Acceso</span>
                        <span className="text-muted-foreground font-normal text-[11px]">(Opcional)</span>
                      </Label>
                      {passwordValue.length > 0 && (
                        <Badge
                          variant="outline"
                          className={cn(
                            "text-[10px] px-1.5 py-0 font-medium transition-colors",
                            isPasswordValid
                              ? "bg-emerald-500/10 text-emerald-600 dark:text-emerald-400 border-emerald-500/20"
                              : "bg-amber-500/10 text-amber-600 dark:text-amber-400 border-amber-500/20"
                          )}
                        >
                          {isPasswordValid
                            ? "Cumple los requisitos"
                            : `${passedRequirementsCount} de 4 requisitos`}
                        </Badge>
                      )}
                    </div>

                    <div className="relative">
                      <Input
                        id="password"
                        type={showPassword ? "text" : "password"}
                        placeholder="••••••••"
                        className={cn(
                          "w-full h-8 text-xs pr-8 font-mono",
                          errors.password && "border-destructive focus-visible:ring-destructive"
                        )}
                        {...register("password")}
                      />
                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        onClick={() => setShowPassword((prev) => !prev)}
                        className="absolute right-0 top-0 h-8 w-8 px-0 text-muted-foreground hover:text-foreground cursor-pointer"
                        title={showPassword ? "Ocultar contraseña" : "Mostrar contraseña"}
                      >
                        {showPassword ? (
                          <EyeOff className="size-3.5" />
                        ) : (
                          <Eye className="size-3.5" />
                        )}
                        <span className="sr-only">
                          {showPassword ? "Ocultar" : "Mostrar"}
                        </span>
                      </Button>
                    </div>

                    {/* Barra de progreso de fortaleza */}
                    {passwordValue.length > 0 && (
                      <div className="space-y-1 pt-0.5">
                        <div className="grid grid-cols-4 gap-1.5">
                          {[1, 2, 3, 4].map((step) => {
                            const isMet = passedRequirementsCount >= step;
                            return (
                              <div
                                key={step}
                                className={cn(
                                  "h-1 rounded-full transition-all duration-300",
                                  isMet
                                    ? isPasswordValid
                                      ? "bg-emerald-500"
                                      : "bg-amber-500"
                                    : "bg-muted"
                                )}
                              />
                            );
                          })}
                        </div>
                      </div>
                    )}

                    {/* Lista de validación de Identity en tiempo real */}
                    <div className="p-2.5 rounded-lg border border-border/60 bg-muted/20 space-y-1.5">
                      <div className="text-[11px] font-semibold text-muted-foreground flex items-center gap-1">
                        <ShieldCheck className="size-3.5 text-primary" />
                        <span>Requisitos de seguridad (Identity):</span>
                      </div>
                      <div className="grid grid-cols-1 sm:grid-cols-2 gap-1.5 pt-0.5">
                        {passwordRequirements.map((req) => (
                          <div
                            key={req.id}
                            className={cn(
                              "flex items-center gap-1.5 text-xs transition-colors",
                              passwordValue.length === 0
                                ? "text-muted-foreground"
                                : req.met
                                ? "text-emerald-600 dark:text-emerald-400 font-medium"
                                : "text-muted-foreground"
                            )}
                          >
                            {req.met && passwordValue.length > 0 ? (
                              <Check className="size-3.5 text-emerald-500 shrink-0 stroke-[2.5]" />
                            ) : (
                              <div className="size-1.5 rounded-full bg-muted-foreground/40 shrink-0 ml-1 mr-1" />
                            )}
                            <span className="text-[11px]">{req.label}</span>
                          </div>
                        ))}
                      </div>
                    </div>

                    {errors.password && (
                      <p className="text-[10px] text-destructive font-medium">{errors.password.message}</p>
                    )}

                    <p className="text-[10px] text-muted-foreground">
                      Opcional. Si se deja en blanco, el usuario podrá configurarla al iniciar sesión.
                    </p>
                  </div>
                )}
              </div>
            </div>

            {/* SECCIÓN 3: ROLES Y PERMISOS (SELECCIÓN MÚLTIPLE) */}
            <div className="space-y-3 pt-2">
              <div className="flex items-center justify-between pb-2 border-b border-border/60">
                <div className="flex items-center gap-2">
                  <div className="size-6 rounded-md bg-primary/10 flex items-center justify-center text-primary shrink-0">
                    <Shield className="size-3.5" />
                  </div>
                  <div>
                    <h2 className="text-xs sm:text-sm font-bold text-foreground flex items-center gap-1.5">
                      <span>Roles y Permisos del Sistema</span>
                      <span className="text-destructive">*</span>
                    </h2>
                    <p className="text-[11px] text-muted-foreground">
                      Seleccione uno o más roles para otorgar permisos a este usuario.
                    </p>
                  </div>
                </div>

                <Badge variant="secondary" className="text-[10px] px-2 py-0.5 font-medium">
                  {rolesValue.length} {rolesValue.length === 1 ? "rol seleccionado" : "roles seleccionados"}
                </Badge>
              </div>

              {isLoadingRoles ? (
                <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4 gap-2.5">
                  {Array.from({ length: 4 }).map((_, i) => (
                    <Skeleton key={i} className="h-14 rounded-lg" />
                  ))}
                </div>
              ) : roles.length === 0 ? (
                <div className="p-4 rounded-lg border border-dashed text-center text-xs text-muted-foreground">
                  No hay roles configurados en el sistema.
                </div>
              ) : (
                <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4 gap-2.5">
                  {roles.map((r) => {
                    const isSelected = rolesValue.includes(r.name);
                    return (
                      <div
                        key={r.id}
                        onClick={() => handleToggleRole(r.name)}
                        className={cn(
                          "relative flex items-start gap-2.5 p-2.5 rounded-lg border transition-all cursor-pointer select-none",
                          isSelected
                            ? "bg-primary/5 border-primary/40 shadow-2xs ring-1 ring-primary/20"
                            : "bg-card border-border/60 hover:border-border hover:bg-muted/30"
                        )}
                      >
                        <div className="pt-0.5">
                          <Checkbox
                            checked={isSelected}
                            onCheckedChange={() => handleToggleRole(r.name)}
                            className="rounded"
                          />
                        </div>
                        <div className="flex flex-col min-w-0 flex-1 leading-tight">
                          <div className="flex items-center gap-1.5">
                            <span className="text-xs font-semibold text-foreground truncate">
                              {r.name}
                            </span>
                            {isSelected && (
                              <Check className="size-3 text-primary shrink-0 ml-auto" />
                            )}
                          </div>
                          {r.descripcion && (
                            <span className="text-[10px] text-muted-foreground line-clamp-1 mt-0.5">
                              {r.descripcion}
                            </span>
                          )}
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}

              {errors.roles && (
                <div className="flex items-center gap-1.5 text-xs text-destructive font-medium pt-1">
                  <ShieldAlert className="size-3.5 shrink-0" />
                  <span>{errors.roles.message}</span>
                </div>
              )}
            </div>

            {/* Bottom Actions inside Card */}
            <div className="flex items-center justify-end gap-2 pt-4 border-t border-border/60">
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => router.push("/seguridad/usuarios")}
                disabled={isSaving}
                className="h-8 px-3.5 text-xs cursor-pointer rounded-lg"
              >
                Cancelar
              </Button>
              <Button
                type="submit"
                size="sm"
                disabled={isSaving}
                className="h-8 px-4 text-xs gap-1.5 cursor-pointer shadow-2xs font-semibold rounded-lg"
              >
                {isSaving ? (
                  <Loader2 className="size-3.5 animate-spin" />
                ) : (
                  <Save className="size-3.5" />
                )}
                <span>{isEditing ? "Guardar Cambios" : "Crear Usuario"}</span>
              </Button>
            </div>
          </CardContent>
        </Card>
      </form>
    </div>
  );
}
