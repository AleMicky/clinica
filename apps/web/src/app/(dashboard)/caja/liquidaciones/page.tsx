import type { Metadata } from "next";
import { LiquidacionModuleView } from "@/modules/cajas/liquidacion";

export const metadata: Metadata = {
  title: "Liquidaciones | Caja",
};

export default function LiquidacionesPage() {
  return <LiquidacionModuleView />;
}
