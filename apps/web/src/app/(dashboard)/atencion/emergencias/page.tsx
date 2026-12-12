import type { Metadata } from "next";
import { EmergenciaModuleView } from "@/modules/atencion-clinica/emergencia";

export const metadata: Metadata = {
  title: "Emergencias | Atención Clínica",
};

export default function EmergenciasPage() {
  return <EmergenciaModuleView />;
}
