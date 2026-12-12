import * as signalR from "@microsoft/signalr";
import { env } from "@/lib/env";

export function createNotificationConnection() {
    const hubBaseUrl = env.apiUrl.replace(/\/api\/v1\/?$/, "").replace(/\/+$/, "");
    const hubUrl = `${hubBaseUrl}/hubs/notificaciones`;

    return new signalR.HubConnectionBuilder()
        // La autenticación viaja en la cookie HttpOnly de la sesión. El negociado es un POST y la API
        // solo acepta la cookie en peticiones que modifican datos si traen esta cabecera (defensa CSRF).
        .withUrl(hubUrl, {
            withCredentials: true,
            headers: { "X-Clinica-Client": "web" },
        })
        .withAutomaticReconnect([
            0,
            2000,
            5000,
            10000,
            30000,
        ])
        .configureLogging(
            process.env.NODE_ENV === "development"
                ? signalR.LogLevel.Information
                : signalR.LogLevel.Warning,
        )
        .build();
}