# Auditoría de autorización de endpoints (Fase 1, paso 1)

Generada leyendo `Modules/**/*Endpoints.cs` en `apps/api`. **Estado: implementado por opción de menú (`MenuCodes`, `RequireMenuAccess`). La tabla es el mapeo base; las listas exactas de lectura compartida entre módulos están en `Shared/Authorization/MenuCodes.cs` y en cada `*Endpoints.cs`.**

- Endpoints totales: **457** en 64 grupos de rutas.
- Protegidos solo con autenticación (cualquier usuario con sesión): **429**.
- Con política `Administrador`: 23.

## Hallazgos clave

1. El menú es **dinámico**: `RolOpcionMenu` (BD) asigna opciones a cada rol y el administrador lo edita desde la UI. Solo `ADMINISTRADOR`, `CAJA`, `CAJA_CENTRAL`, `TESORERIA`, `ENFERMERIA_INTERNACION`, `ENFERMERIA_QUIROFANO` y `EMERGENCIAS` tienen asignaciones sembradas; los demás roles (RECEPCION, FARMACIA, ALMACEN, RECURSOS_HUMANOS) se configuran en la BD. Un mapeo fijo rol→módulo en código contradiría esa configuración.
2. Hoy el servidor solo distingue admin / no admin en unos pocos servicios (`IsAdministrador` en Admisión, Empleado y Dispensación; `IsAdministradorCaja` en Cajas, que además del administrador cubre `ADMIN_CAJA`, `CAJA_CENTRAL` y `TESORERIA`: ven todas las cajas), para filtrar datos propios, no para bloquear endpoints.
3. Hay lecturas de catálogos compartidas entre módulos (monedas, métodos de pago, pacientes, productos, servicios, almacenes, etc. se consultan desde formularios de otros módulos), así que no todo `GET` puede exigir la opción de menú de su módulo.

## Tabla endpoint → opción de menú propuesta

| Módulo | Grupo de rutas | Endpoints | GET | Escritura | Hoy | Opción(es) de menú que darían acceso |
|---|---|---|---|---|---|---|
| Almacenes | `/ajustes-inventario` | 7 | 2 | 5 | Solo autenticado | AJUSTES_INVENTARIO |
| Almacenes | `/alertas-stock` | 1 | 1 | 0 | Solo autenticado | EXISTENCIAS |
| Almacenes | `/almacenes` | 5 | 2 | 3 | Solo autenticado | ALMACEN_PUNTOS |
| Almacenes | `/bajas-inventario` | 7 | 2 | 5 | Solo autenticado | BAJAS_INVENTARIO |
| Almacenes | `/categorias-producto` | 5 | 2 | 3 | Solo autenticado | CATEGORIAS_PRODUCTO |
| Almacenes | `/consumos-interno` | 7 | 2 | 5 | Solo autenticado | CONSUMOS_INTERNOS |
| Almacenes | `/existencias` | 11 | 3 | 8 | Solo autenticado | EXISTENCIAS |
| Almacenes | `/existencias-partidas` | 5 | 2 | 3 | Solo autenticado | EXISTENCIAS_PARTIDAS |
| Almacenes | `/inventarios-fisicos` | 9 | 2 | 7 | Solo autenticado | INVENTARIOS_FISICOS |
| Almacenes | `/kardex` | 1 | 1 | 0 | Solo autenticado | EXISTENCIAS |
| Almacenes | `/marcas` | 6 | 2 | 4 | Solo autenticado | MARCAS |
| Almacenes | `/movimientos-inventario` | 7 | 2 | 5 | Solo autenticado | MOVIMIENTOS_INVENTARIO |
| Almacenes | `/partidas-inventario` | 5 | 2 | 3 | Solo autenticado | EXISTENCIAS_PARTIDAS |
| Almacenes | `/productos` | 10 | 5 | 5 | Solo autenticado | PRODUCTOS, REPORTE_PRODUCTOS |
| Almacenes | `/reservas-stock` | 9 | 2 | 7 | Solo autenticado | EXISTENCIAS, FARMACIA_DISPENSACIONES |
| Almacenes | `/tipos-movimiento-inventario` | 5 | 2 | 3 | Solo autenticado | TIPOS_MOVIMIENTO |
| Almacenes | `/transferencias-almacen` | 10 | 2 | 8 | Solo autenticado | TRANSFERENCIAS_ALMACEN |
| Atención clínica | `/camas` | 3 | 1 | 2 | CAMAS | CAMAS (lectura también INTERNACION, EMERGENCIAS) |
| Atención clínica | `/cargos-insumo` | 7 | 4 | 3 | EMERGENCIAS, INTERNACION | EMERGENCIAS, INTERNACION |
| Atención clínica | `/emergencias` | 6 | 2 | 4 | EMERGENCIAS | EMERGENCIAS |
| Atención clínica | `/internaciones` | 6 | 2 | 4 | INTERNACION | INTERNACION |
| Cajas | `/arqueos-caja` | 4 | 3 | 1 | Solo autenticado | ARQUEOS_CIERRES (lectura también REPORTES_COBROS, LIQUIDACIONES) |
| Cajas | `/cajas` | 6 | 2 | 4 | Solo autenticado | PUNTOS_CAJA |
| Cajas | `/cobros` | 7 | 4 | 3 | Solo autenticado | COBROS, REPORTES_COBROS (lectura también LIQUIDACIONES) |
| Cajas | `/devoluciones-cobro` | 5 | 2 | 3 | Solo autenticado | COBROS |
| Cajas | `/liquidaciones` | 6 | 3 | 3 | LIQUIDACIONES | LIQUIDACIONES |
| Cajas | `/movimientos-caja` | 6 | 4 | 2 | Solo autenticado | MOVIMIENTOS_CAJA, REPORTES_MOVIMIENTOS (lectura también LIQUIDACIONES) |
| Cajas | `/movimientos-caja/conceptos` | 5 | 2 | 3 | Solo autenticado | TIPOS_MOVIMIENTO_CAJA |
| Cajas | `/movimientos-caja/tipos` | 5 | 2 | 3 | Solo autenticado | TIPOS_MOVIMIENTO_CAJA |
| Cajas | `/turnos-caja` | 10 | 7 | 3 | Solo autenticado | MI_TURNO_CAJA, TUR-CA (lectura también REPORTES_COBROS, REPORTES_MOVIMIENTOS, LIQUIDACIONES) |
| Compras | `/cotizaciones-compra` | 9 | 2 | 7 | Solo autenticado | COTIZACIONES_COMPRA |
| Compras | `/devoluciones-proveedor` | 10 | 2 | 8 | Solo autenticado | DEVOLUCIONES_PROVEEDOR |
| Compras | `/ordenes-compra` | 10 | 2 | 8 | Solo autenticado | ORDENES_COMPRA |
| Compras | `/proveedores` | 8 | 3 | 5 | Solo autenticado | PROVEEDORES |
| Compras | `/recepciones-compra` | 7 | 2 | 5 | Solo autenticado | RECEPCIONES_COMPRA |
| Compras | `/solicitudes-compra` | 9 | 2 | 7 | Solo autenticado | SOLICITUDES_COMPRA |
| Farmacia | `/farmacia/dispensaciones` | 9 | 4 | 5 | Solo autenticado | FARMACIA_DISPENSACIONES |
| Notificaciones | `/notificaciones` | 4 | 2 | 2 | Solo autenticado | (propias del usuario: solo autenticado) |
| Parametros | `/bancos` | 10 | 4 | 6 | Solo autenticado | BANCOS_CUENTAS |
| Parametros | `/catalogos` | 11 | 5 | 6 | Solo autenticado | CATALOGOS |
| Parametros | `/correlativos` | 3 | 2 | 1 | Solo autenticado | (solo administrador) |
| Parametros | `/metodos-pago` | 5 | 2 | 3 | Solo autenticado | METODOS_PAGO |
| Parametros | `/monedas` | 5 | 2 | 3 | Solo autenticado | MONEDAS |
| Parametros | `/tipos-cambio` | 5 | 2 | 3 | Solo autenticado | TIPO_CAMBIO |
| Parametros | `/unidades-medida` | 7 | 3 | 4 | Solo autenticado | UNIDADES_MEDIDA |
| Quirofano | `/quirofano/cirugias` | 10 | 4 | 6 | Solo autenticado | QUIROFANO_CIRUGIAS |
| Recepcion | `/admisiones` | 14 | 7 | 7 | Solo autenticado | ADMISIONES, REPORTES_ADMISIONES |
| Recepcion | `/pacientes` | 12 | 5 | 7 | Solo autenticado | PACIENTES, ADMISIONES, EMERGENCIAS |
| RecursosHumanos | `/areas` | 10 | 6 | 4 | Solo autenticado | AREAS |
| RecursosHumanos | `/asignaciones-empleado` | 5 | 2 | 3 | Solo autenticado | ASIGNACIONES_EMPLEADO |
| RecursosHumanos | `/cargos` | 8 | 4 | 4 | Solo autenticado | CARGOS |
| RecursosHumanos | `/empleados` | 14 | 6 | 8 | Solo autenticado | EMPLEADOS |
| RecursosHumanos | `/empleados/{empleadoId:int}/medicos/{medicoId:int}/especialidades` | 5 | 2 | 3 | Solo autenticado | MEDICOS |
| RecursosHumanos | `/empleados/{empleadoId:int}/medicos/{medicoId:int}/servicios-acuerdo` | 5 | 2 | 3 | Solo autenticado | MEDICOS |
| RecursosHumanos | `/especialidades` | 8 | 4 | 4 | Solo autenticado | ESPECIALIDADES |
| RecursosHumanos | `/medicos` | 8 | 4 | 4 | Solo autenticado | MEDICOS |
| RecursosHumanos | `/tipos-area` | 5 | 2 | 3 | Solo autenticado | TIPOS_AREA |
| Seguridad | `/auth` | 5 | 1 | 4 | Anónimo/mixto | login anónimo; resto autenticado |
| Seguridad | `/menu` | 1 | 1 | 0 | Solo autenticado | (propio del usuario: solo autenticado) |
| Seguridad | `/opciones-menu` | 8 | 3 | 5 | Administrador | ADMINISTRADOR (ya aplicado) |
| Seguridad | `/personas` | 5 | 2 | 3 | Solo autenticado | PERSONAS |
| Seguridad | `/roles` | 5 | 2 | 3 | Administrador | ADMINISTRADOR (ya aplicado) |
| Seguridad | `/roles/{rolId:int}/opciones-menu` | 5 | 2 | 3 | Administrador | ADMINISTRADOR (ya aplicado) |
| Seguridad | `/usuarios` | 5 | 2 | 3 | Administrador | ADMINISTRADOR (ya aplicado) |
| Servicios | `/categorias-servicios` | 5 | 2 | 3 | Solo autenticado | CATEGORIAS_SERVICIOS |
| Servicios | `/categorias-servicios/{categoriaId:int}/servicios` | 6 | 3 | 3 | Solo autenticado | CATEGORIAS_SERVICIOS |
| Servicios | `/convenios` | 10 | 4 | 6 | Solo autenticado | CONVENIOS |
| Servicios | `/tarifarios` | 11 | 4 | 7 | Solo autenticado | TARIFARIOS |
| Ventas | `/ventas` | 17 | 8 | 9 | Solo autenticado | VENTAS, REPORTES_VENTAS |

`??` = sin mapeo propuesto, requiere decisión.

## Reglas propuestas

- **Escritura** (`POST/PUT/PATCH/DELETE`) y acciones sensibles (anular, devolver, ajustar, aprobar, cerrar caja): exigen que el rol del usuario tenga asignada la opción de menú del módulo. Administrador siempre pasa.
- **Lectura de datos del módulo**: igual que la escritura.
- **Lectura de catálogos de referencia** (monedas, métodos de pago, unidades de medida, catálogos, pacientes, servicios, productos, almacenes, proveedores, cargos, áreas, especialidades): cualquier usuario autenticado.
- Datos propios (`/auth/*`, `/menu`, `/notificaciones`): solo autenticado.
- Se mantienen los filtros por usuario que ya hace el servicio (cajero ve su turno, etc.).

## Roles de caja central y tesorería

Roles sembrados en `RolNombres`, con visibilidad sobre todas las cajas (`VisionGlobalCaja`). Lo que pueden hacer lo fija el menú asignado en `RolOpcionMenuSeed`:

- `CAJA_CENTRAL`: COBROS, REPORTES_COBROS, ARQUEOS_CIERRES, MI_TURNO_CAJA, TUR-CA, MOVIMIENTOS_CAJA, REPORTES_MOVIMIENTOS y LIQUIDACIONES.
- `TESORERIA`: solo consulta; REPORTES_VENTAS, REPORTES_COBROS, REPORTES_MOVIMIENTOS y LIQUIDACIONES, sin opciones de escritura de caja.
- `LIQUIDACIONES` es la opción de menú del módulo de liquidaciones (`/caja/liquidaciones`) y además da lectura en turnos, cobros, arqueos y movimientos.

## Roles de enfermería y emergencias

Sembrados en `RolNombres`. `INTERNACION` y `EMERGENCIAS` son las opciones de menú de las pantallas `/atencion/internacion` (ingresos, traslados, altas y notas de enfermería) y `/atencion/emergencias` (atención de emergencias) del grupo "Atención Clínica". Consultan pacientes (EMERGENCIAS también puede registrarlos desde el formulario de emergencia) y stock por lectura compartida (`LecturaPacientes`, `LecturaStock`) y consumen insumos con CONSUMOS_INTERNOS. Los insumos usados en una emergencia o internación se registran en `/cargos-insumo`: salen del almacén de urgencias (`ALM-URG`) o de hospitalización (`ALM-HOSP`) al registrarlos y quedan como cobro pendiente en Caja.

- `ENFERMERIA_QUIROFANO`: QUIROFANO_CIRUGIAS (operar cirugías) y CONSUMOS_INTERNOS.
- `ENFERMERIA_INTERNACION`: INTERNACION, CAMAS (pantalla `/atencion/camas`, gestión de camas) y CONSUMOS_INTERNOS.
- `EMERGENCIAS`: EMERGENCIAS y CONSUMOS_INTERNOS.
