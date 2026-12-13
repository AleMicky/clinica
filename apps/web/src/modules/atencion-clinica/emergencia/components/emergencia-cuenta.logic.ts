import { formatDatetime } from "../../shared/format";
import { ESTADOS_VENTA_CUENTA, type EmergenciaCuentaResponse } from "../types/emergencia.types";

export function escaparHtml(texto: string): string {
  return texto
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#39;");
}

const bs = (n: number) => n.toFixed(2);

/** Documento imprimible del detalle de la cuenta (todo el texto dinámico va escapado). */
export function htmlCuenta(c: EmergenciaCuentaResponse): string {
  const filas = c.lineas
    .map(
      (l) => `<tr>
        <td>${l.tipo === "servicio" ? "Servicio" : "Insumo"}</td>
        <td>${escaparHtml(l.descripcion)}${l.referencia ? `<br><small>${escaparHtml(l.referencia)}</small>` : ""}</td>
        <td class="n">${l.cantidad}</td>
        <td class="n">${bs(l.precioUnitario)}</td>
        <td class="n">${bs(l.total)}</td>
      </tr>`,
    )
    .join("");

  const cobro = c.ventaNumero
    ? `<p>Venta <b>${escaparHtml(c.ventaNumero)}</b>${c.ventaEstado ? ` · ${ESTADOS_VENTA_CUENTA[c.ventaEstado]}` : ""}</p>`
    : "";

  return `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>Cuenta ${escaparHtml(c.numero)}</title>
    <style>
      body{font-family:system-ui,sans-serif;font-size:12px;margin:24px;color:#111}
      h1{font-size:16px;margin:0 0 4px} p{margin:2px 0}
      table{width:100%;border-collapse:collapse;margin-top:12px}
      th,td{border-bottom:1px solid #ccc;padding:5px 6px;text-align:left;vertical-align:top}
      .n{text-align:right} small{color:#555}
      .tot td{border-top:2px solid #111;font-weight:bold}
    </style></head><body>
    <h1>Detalle de cuenta · Emergencia ${escaparHtml(c.numero)}</h1>
    <p>Paciente: <b>${escaparHtml(c.pacienteNombre)}</b> · HC ${escaparHtml(c.numeroHistoriaClinica)}</p>
    <p>Ingreso: ${escaparHtml(formatDatetime(c.fechaHoraIngreso))}${c.fechaHoraEgreso ? ` · Egreso: ${escaparHtml(formatDatetime(c.fechaHoraEgreso))}` : ""}</p>
    ${c.admisionNumero ? `<p>Admisión ${escaparHtml(c.admisionNumero)}</p>` : ""}
    ${c.internacionNumero ? `<p>Internación ${escaparHtml(c.internacionNumero)}</p>` : ""}
    <table>
      <thead><tr><th>Tipo</th><th>Descripción</th><th class="n">Cant.</th><th class="n">Precio</th><th class="n">Total</th></tr></thead>
      <tbody>${filas || '<tr><td colspan="5">Sin cargos registrados.</td></tr>'}</tbody>
      <tfoot>
        <tr><td colspan="4" class="n">Servicios</td><td class="n">${bs(c.totalServicios)}</td></tr>
        <tr><td colspan="4" class="n">Insumos</td><td class="n">${bs(c.totalInsumos)}</td></tr>
        <tr class="tot"><td colspan="4" class="n">TOTAL EMERGENCIA (Bs)</td><td class="n">${bs(c.total)}</td></tr>
        ${c.otrosCargos > 0 ? `<tr><td colspan="4" class="n">Otros cargos (internación)</td><td class="n">${bs(c.otrosCargos)}</td></tr>
        <tr class="tot"><td colspan="4" class="n">TOTAL ACUMULADO (Bs)</td><td class="n">${bs(c.total + c.otrosCargos)}</td></tr>` : ""}
      </tfoot>
    </table>
    ${cobro}
    </body></html>`;
}

/** Imprime el HTML en un iframe oculto, sin tocar la página actual. */
export function imprimirHtml(html: string): void {
  const iframe = document.createElement("iframe");
  iframe.style.cssText = "position:fixed;right:0;bottom:0;width:0;height:0;border:0";
  document.body.appendChild(iframe);
  const doc = iframe.contentDocument;
  if (!doc || !iframe.contentWindow) {
    iframe.remove();
    return;
  }
  doc.open();
  doc.write(html);
  doc.close();
  iframe.contentWindow.focus();
  iframe.contentWindow.print();
  setTimeout(() => iframe.remove(), 1000);
}
