"use client";

import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { cn } from "@/lib/utils";

export interface SelectOption {
  readonly value: string;
  readonly label: string;
}

interface OptionSelectProps {
  readonly id?: string;
  readonly value: string;
  readonly onChange: (value: string) => void;
  readonly options: readonly SelectOption[];
  readonly placeholder?: string;
  readonly disabled?: boolean;
  readonly invalid?: boolean;
  readonly size?: "sm" | "default";
  readonly className?: string;
  readonly title?: string;
}

// Base UI no admite value "" en un item: se usa un centinela para la opción vacía.
const VACIO = "__vacio__";
const toItem = (v: string) => (v === "" ? VACIO : v);

/**
 * Select de shadcn con opciones { value, label }. Muestra la etiqueta (no el valor).
 * Una opción con value "" actúa como "sin selección" (p. ej. "Todos").
 */
export function OptionSelect({
  id,
  value,
  onChange,
  options,
  placeholder = "Seleccione...",
  disabled,
  invalid,
  size = "default",
  className,
  title,
}: OptionSelectProps) {
  const hayVacio = options.some((o) => o.value === "");
  const actual = value === "" && !hayVacio ? null : toItem(value);
  return (
    <Select
      value={actual}
      onValueChange={(v: string | null) => onChange(!v || v === VACIO ? "" : v)}
      disabled={disabled}
    >
      <SelectTrigger
        id={id}
        size={size}
        title={title}
        aria-invalid={invalid || undefined}
        className={cn("w-full text-xs", className)}
      >
        <SelectValue placeholder={placeholder}>
          {(v: string | null) =>
            options.find((o) => toItem(o.value) === v)?.label ?? placeholder
          }
        </SelectValue>
      </SelectTrigger>
      <SelectContent>
        {options.map((o) => (
          <SelectItem key={toItem(o.value)} value={toItem(o.value)} className="text-xs">
            {o.label}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}
