# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Monorepo de un HIS/ERP clínico: API .NET 10 (`apps/api`) + web Next.js 16 (`apps/web`) + SQL Server. El README raíz (en español) tiene la puesta en marcha completa; `apps/web/CLAUDE.md` importa `apps/web/AGENTS.md`, que avisa de que esta versión de Next.js tiene cambios incompatibles: lee `apps/web/node_modules/next/dist/docs/` antes de escribir código de Next.

## Comandos

Base de datos y secretos (la API no arranca sin ellos): copia `.env.example` a `.env` (define `SQLSERVER_PASSWORD` y `JWT_SECRET_KEY`) y `docker compose up -d sqlserver`. En desarrollo la cadena de conexión y `Jwt:SecretKey` van en user-secrets (`dotnet user-secrets set ... ` desde `apps/api`), nunca en `appsettings*.json`: una prueba falla si lo haces.

```bash
# API (desde apps/api) — migra y siembra al arrancar en Development
dotnet run                      # http://localhost:5011/api/v1, docs en /scalar/v1
dotnet ef database update

# Tests de la API (xUnit, base en memoria, sin Docker ni SQL Server)
dotnet test apps/api.Tests
dotnet test apps/api.Tests --filter "FullyQualifiedName~CobroTests"          # una clase
dotnet test apps/api.Tests --filter "FullyQualifiedName~CobroTests.NombreDelTest"

# Web (desde apps/web) — gestor: bun
bun install && bun dev          # http://localhost:3000
bun run lint                    # eslint; debe quedar sin avisos
bun run test                    # vitest (jsdom); un archivo: bunx vitest run src/hooks/use-derived-state.test.ts
npx tsc --noEmit                # chequeo de tipos; debe quedar limpio
bun run build

# Todo en Docker
docker compose up               # sqlserver + api (5011) + web (3000)
```

CI (`.github/workflows/ci.yml`): el job `api` compila la solución y corre `dotnet test`; el job `web` corre lint, `tsc`, vitest y `next build`. Los tests del frontend son `*.test.ts(x)` junto al código y por ahora cubren utilidades, hooks y la lógica pura de formularios (`useDerivedState`, `api-error`, `query-client`, `auth.api`, `dispensacion-form.logic`), no componentes. Los formularios grandes se parten en `*.logic.ts` (validaciones y payload, sin JSX, fáciles de probar) y componentes de fila/sección.

## Arquitectura del backend (`apps/api`)

Monolito modular con vertical slices. `Program.cs` → `AddShared()` + `AddModules()` (registro DI) y `MapModules()` (todos los endpoints bajo `/api/v1`, ver `Modules/ModuleExtensions.cs`). Al arrancar, en este orden: `ApplyMigrationsAsync` (solo Development, o `Database:MigrateOnStartup=true`), `RunSeedsAsync` (solo si `RunSeeds=true`; el orden de los seeds en `Data/DatabaseExtensions.cs` importa) y `ValidateRequiredDataAsync` (la API aborta si faltan datos maestros obligatorios, `Shared/Constants/DatosMaestros.cs`).

Cada módulo (`Modules/<Dominio>/<Entidad>/`) sigue la misma estructura (cuando un servicio crece se parte por responsabilidad, p. ej. `*ReporteService` para métricas y Excel, `*Consulta` para consulta base y filtros compartidos, `DispensacionStock` para reservas): `Dtos`, `Endpoints` (minimal API con `MapGroup`), `Entity`, `Enums`, `Mappers` (Mapperly), `Validators` (FluentValidation, enganchados con `.Validate<T>()`), `Rules` y `Services` con interfaz `I<Nombre>Service` registrada en `<Dominio>Module.cs`. Las pruebas resuelven estos servicios directamente, sin HTTP.

`Shared/` es la infraestructura transversal que hay que conocer antes de tocar un servicio:
- `Crud/CrudService<,,,>`: base con paginación, búsqueda y borrado lógico (`Activo`); las entidades heredan `AuditableEntity`. Un `AuditSaveChangesInterceptor` rellena `CreadoPor`/`ModificadoPor`/fechas desde `ICurrentUserService`.
- Errores de negocio: lanza `BusinessException`/`NotFoundException`/`ConflictException`/`ValidationException`; `GlobalExceptionHandler` los convierte en ProblemDetails.
- Excel (ClosedXML) y PDF (QuestPDF) para reportes e importaciones.
- Autorización: además de la política `Administrador` (Seguridad), cada grupo de endpoints declara `.RequireMenuAccess(escritura, lectura?)` (`Shared/Authorization/MenuAccess.cs`). El acceso depende de que el rol del usuario tenga asignada alguna opción de menú (`RolOpcionMenu`, mismos códigos que `OpcionMenuSeed`, constantes en `MenuCodes`); el administrador siempre pasa. Sin `lectura`, GET usa las mismas opciones que la escritura; con `[]` la lectura queda abierta a cualquier autenticado (catálogos de referencia). Un grupo nuevo debe declararlo: el test `Todo_endpoint_de_escritura_exige_opcion_de_menu_o_administrador` falla si un POST/PUT/PATCH/DELETE queda solo con autenticación. `docs/auditoria-autorizacion.md` documenta el mapeo.

Flujos de negocio que cruzan módulos (leer varios servicios para entenderlos):
- **Ventas → Cajas**: `EstadoVenta` (Pendiente → PendienteCobro → ParcialmentePagada → Pagada | Anulada) con múltiples pagadores (paciente/convenio); los cobros (`Cobro`, `DevolucionCobro`, `MovimientoCaja`) requieren un `TurnoCaja` abierto.
- **Farmacia**: `Dispensacion` (PendientePago → Pagado → Entregado | Anulado) reserva stock al crear, lo descuenta al entregar y lo libera/restituye al anular, todo con transacciones explícitas (`ownsTransaction`).
- **Almacenes**: existencias por almacén y partida/lote, kardex, `ReservaStock`; ajustes, bajas, consumos, transferencias e inventario físico generan `MovimientoInventario`.
- **Compras**: solicitud → cotización → orden → recepción → devolución a proveedor; la recepción alimenta inventario.
- Los numeradores salen de `Parametros/Correlativo`.
- Notificaciones en tiempo real por SignalR (`/hubs/notificaciones`, autenticado con la misma cookie).
- Sesión: el login deja el JWT en la cookie HttpOnly `clinica_auth` (`Shared/Jwt/AuthCookie.cs`; `Secure` solo bajo HTTPS, `SameSite=Lax`, así que API y web deben ser del mismo sitio: mismo host o subdominios). El bearer por cabecera `Authorization` sigue aceptándose (Scalar, scripts). Login limitado a 10 intentos/min por IP y cuenta bloqueada 15 min tras 5 fallos; tras nginx hay que activar `ForwardedHeaders__Enabled=true` para que la IP sea la real. `Cors:AllowedOrigins` debe listar orígenes explícitos (se rechaza `*` o vacío).

Tests (`apps/api.Tests`): `Infrastructure/TestApp` monta el contenedor DI real (`AddShared` + `AddModules`) sobre EF Core InMemory. Limitación: InMemory no soporta transacciones ni SQL relacional, por lo que `CorrelativoService` se sustituye por `FakeCorrelativoService` y no se verifican rollbacks. Cubre inventario, recepción de compra, cobros, dispensación, datos maestros, configuración segura, autorización por menú y sesión; también ventas (`Ventas/VentaTests`), turnos y arqueos (`Cajas/TurnoYArqueoTests`); `Infrastructure/EscenarioClinica` arma una clínica mínima (caja con turno, paciente con admisión, servicio) para escribir pruebas nuevas.

## Arquitectura del frontend (`apps/web`)

- Alias `@/*` → `src/*`. Rutas en `src/app` con grupos `(auth)` y `(dashboard)`; el layout del dashboard envuelve todo en `AuthGuard` + sidebar (el estado del sidebar viaja por cookie).
- `src/modules/<dominio>/<entidad>/` espeja el backend y cada entidad tiene `api/` (llamadas axios + keys de React Query), `hooks/`, `components/`, `types/` y un `index.ts` barrel. Las páginas de `app/(dashboard)/**/page.tsx` solo componen la `*ModuleView` del módulo.
- `lib/api/api-client.ts`: axios con base `/api/v1`, envía la sesión por cookie HttpOnly (`withCredentials`, sin token en el navegador) y la cabecera `X-Clinica-Client` que la API exige en las escrituras como defensa CSRF; ante un 401 redirige a `/login`. `lib/env.ts` deduce la URL de la API en el navegador (si `NEXT_PUBLIC_API_URL` apunta a localhost usa el hostname actual + puerto 5011). Los errores se traducen con `getApiErrorMessage` / el tipo `ApiErrorLike` de `lib/api/api-error.ts`.
- Providers (`providers/app-provider.tsx`): React Query → tema → auth (`useMe`) → notificaciones (SignalR en `lib/signalr`). `QueryClient` tiene un handler global de errores; se desactiva por consulta con `meta.skipGlobalError`.
- Tras el login/logout la navegación es una recarga completa (`lib/navigation.ts: hardNavigate`) para limpiar caché y estado de sesión; no la cambies por `router.push`.
- UI con shadcn sobre `@base-ui/react` (no Radix: los triggers usan la prop `render`), formularios con react-hook-form + zod.

Convenciones que el lint hace cumplir (el proyecto está en 0 errores/0 avisos; mantenlo):
- Prohibido `any` (`no-explicit-any` es error). Para errores usa `ApiErrorLike`. La auditoría de las respuestas siempre llega como `fechaCreacion`/`fechaModificacion`/`creadoPor`/`modificadoPor` (`AuditableResponse` en la API); no inventes alias.
- Reglas del compilador de React: no hagas `setState` síncrono dentro de `useEffect` ni escribas refs durante el render. Para estado que depende de una prop usa `hooks/use-derived-state.ts` (`useDerivedState`); para valores derivados, calcúlalos en el render.
- En formularios usa `useWatch({ control, name })` para leer valores al renderizar y `getValues` dentro de handlers; evita `watch()`.
- Los fallbacks `?? []` de datos de React Query deben ir dentro de `useMemo` para no romper las dependencias de hooks.
- El estado inicial del tema no puede leer `localStorage` en el render (desajuste de hidratación); se lee tras montar en `ThemeProvider`.
