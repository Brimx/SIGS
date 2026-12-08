# SIGS: Contexto global del proyecto

> **Para qué sirve este archivo.** Es el contexto completo y estable de SIGS. Si se lo entregas a cualquier IA o agente junto con `01-PENDIENTES-Y-BITACORA.md`, debe poder continuar el trabajo sin más explicaciones. Lo que cambia día a día (pendientes, estado, bitácora) vive en el archivo 01.
>
> **Origen y fiabilidad.** Generado el 2026-12-08 a partir de las 16 notas originales de `docs/` (ahora condensadas aquí). **No se contrastó contra el código.** Lo marcado como *por confirmar* debe verificarse en el repositorio; si el código contradice este archivo, **manda el código** y hay que corregir el archivo.

---

## 1. Qué es SIGS

Aplicación de escritorio en C# (.NET 10) para el núcleo operativo de un supermercado mediano. Proyecto académico con vocación de producto real.

- **POS y turnos de caja:** apertura, venta, pagos mixtos, ventas en espera, retiros, anulación, cierre y arqueo.
- **Inventario dual estante/bodega:** lotes con vencimiento, salida FEFO, traslados, mermas, alertas y reabastecimiento; conversión de unidades de compra y códigos de balanza GS1 (EAN-13 prefijos 20-29).
- **Clientes** con documento único y autorización de tratamiento de datos (habeas data, Ley 1581 de 2012).
- **Personal:** empleados, cargos, 4 roles con permisos, autenticación con clave o PIN, bloqueo por intentos y auditoría.
- **Finanzas:** IVA y retenciones parametrizables, gastos, resumen financiero y nómina básica.
- **Dashboards** modulares con 10 widgets filtrados por permiso.
- **Reportes PDF:** ticket POS, desprendible de nómina, reporte de ventas, inventario y arqueo.
- **Consolidado fiscal local:** desglose de IVA por tarifas C/M/J, exportación CSV/PDF, dígito de verificación del NIT. **No hay emisión electrónica DIAN** en `main`.
- **Integraciones externas tolerantes a fallos:** TRM (datos.gov.co), Open Food Facts (códigos de barras), Telegram + Gemini (asistente).

**Fuera del alcance de `main`** (conservado en la rama `completo`, commit `2c38285`): proveedor dual PostgreSQL/Npgsql, Docker, réplica Outbox a Supabase/Neon, facturación electrónica DIAN (UBL 2.1/CUDE), programa de puntos (`PagoPuntos`) y los 10 roles.

---

## 2. Stack y repositorio

| Elemento | Valor |
| :-- | :-- |
| Repositorio | `https://github.com/Brimx/SIGS.git` |
| Solución | `Supermercado.slnx` |
| Lenguaje / runtime | C# / .NET 10 |
| UI | Avalonia **12.1.4**, patrón MVVM, Semi.Avalonia, Lucide Icons, tipografía local |
| Persistencia (en `main`) | EF Core + **SQLite local** |
| PDF | QuestPDF (Licencia Comunitaria, ADR-017) |
| Hash de claves | BCrypt con salt (`HasheadorBCrypt`) |
| Pruebas | xUnit 2.9; SQLite en memoria para integración |
| CI | GitHub Actions (`.github/workflows/ci.yml`): restore, build Release, test, publica `.trx` |
| SO objetivo | Windows 10+ y Linux x64 |

Base de datos por defecto: `%LOCALAPPDATA%\SIGS\sigs.db` (Windows) o `~/.local/share/SIGS/sigs.db` (Linux). Preferencias de tema: `preferencias.json` en la misma carpeta. Vínculos de Telegram: `telegram-vinculos.json` en la misma carpeta.

---

## 3. Estructura de proyectos y reglas de dependencia

```text
Supermercado.GUI        Avalonia + MVVM: vistas, ViewModels, ServiciosGui.cs
        │  (solo referencia Lógica y Entidades; todo llega por AgregarLogica())
Supermercado.Logica     Casos de uso, permisos, auditoría, cálculo, widgets, integraciones
        │
Supermercado.Datos      SigsDbContext, repositorios, EF Core, SQLite, semillas, migración inicial
        │
Supermercado.Entidades  Dominio, excepciones y contratos (no referencia a nadie)
Supermercado.Pruebas    xUnit: referencia Lógica, Entidades y GUI
```

Reglas:

1. **Entidades no referencia ningún proyecto** ni EF, ni Avalonia.
2. **Datos referencia Entidades.** Es el único que conoce EF Core y SQLite. Expone repositorios concretos por módulo; solo conserva las interfaces `IVentaRepositorio` e `IUsuarioRepositorio`.
3. **Lógica referencia Datos y Entidades.** Las interfaces se reservan para límites externos.
4. **GUI no referencia Datos.** Obtiene todo por `servicios.AgregarLogica()`.
5. **Nada de lógica de negocio en la GUI.** Los permisos se verifican en Lógica (`Exigir`), no ocultando botones.
6. **Los servicios de dominio no guardan:** el caso de uso hace **una sola** llamada final a `RepositorioBase.GuardarAsync` (`SaveChangesAsync` sobre el `SigsDbContext` compartido). Sin unidad de trabajo propia.
7. **Los módulos están consolidados por archivo** (`Ventas.cs`, `Inventario.cs`, `Productos.cs`, `Seguridad.cs`, `Personal.cs`, `Finanzas.cs`, `Caja.cs`, `Clientes.cs`, `Dashboard.cs`, `DashboardWidgets.cs`, `Infraestructura.cs`, `Reportes.cs`, `Comun.cs` en Lógica). **Antes de crear un archivo nuevo, comprueba si el módulo ya existe.**

### Dónde está cada cosa

| Tema | Ubicación |
| :-- | :-- |
| Composición de dependencias | `Supermercado.Logica/Composicion.cs` (`AgregarLogica`), `Supermercado.Datos/Contexto.cs` (`AgregarDatos`) |
| Contexto EF, repositorios base, rutas de datos | `Supermercado.Datos/Contexto.cs` |
| Semilla e inicializador | `Supermercado.Datos/Semillas.cs` (`InicializadorBaseDatos.CrearYSembrarAsync`) |
| Migración inicial | `Supermercado.Datos/Migraciones/Inicial.cs` (genera DDL desde el modelo; **no incremental**) |
| Fábrica para `dotnet ef` | `FabricaSigsDbContext` en Datos |
| Excepciones de dominio | `Supermercado.Entidades/Excepciones.cs` |
| Dinero, porcentajes | `Supermercado.Entidades/Base.cs` (`Dinero`) |
| Validadores y traductor de errores | `Supermercado.Logica/Comun.cs` (`Validador`, `TraductorExcepciones`) |
| Sesión, autenticación, parámetros | `Supermercado.Logica/Seguridad.cs` |
| Telegram / Gemini | `TelegramClientes.cs`, `TelegramSoporte.cs` en Lógica |
| Clientes externos (TRM, códigos de barras) | `Supermercado.Logica/ClientesExternos.cs` |
| Servicios de presentación, temas, impresión | `Supermercado.GUI/ServiciosGui.cs` |
| Tokens de diseño | `Supermercado.GUI/Resources/` (`Primitives`, `Semantic`, `Geometry`, `Typography`, `SemiBridge` `.axaml`) |
| Dobles de prueba | `Falsos.cs`, `TelegramFalsos.cs`, `ContextoPruebasSqlite` en `Supermercado.Pruebas` |

---

## 4. Composición y ciclo de vida

- `SesionActual` es **singleton** (guarda el `Usuario` autenticado). Servicios, repositorios y `SigsDbContext` son **Scoped**.
- La GUI resuelve cada operación en un `IServiceScope` propio (`IServiceScopeFactory.CreateScope()`); nunca comparte `DbContext` entre tareas.
- `App.axaml.cs` llama a `servicios.AgregarLogica()` una vez, registra servicios de presentación (`IServicioPreferencias`, `IServicioTextosLegales`, `IImpresorTicket`/`ImpresorTicketPdf`) y los ViewModels, e invoca `InicializadorBaseDatos.CrearYSembrarAsync()` al arrancar.
- Los clientes externos reales sustituyen a los nulos (`ClienteTrmNoConfigurado`, `ConsultaCodigoBarrasNula`, `VerificadorCorreoNulo`) cuando están configurados.
- `Supermercado.Datos/Contexto.cs` hoy registra `AddDbContext<SigsDbContext>(o => o.UseSqlite(...))`, `TimeProvider.System` y los repositorios.

---

## 5. Flujos clave

**Venta** (`ServicioVentas.RegistrarVentaAsync(SolicitudVenta)`): `Exigir(Vender)` → idempotencia por `ClaveIdempotencia` → turno abierto del empleado → por línea, producto por código de barras o por `ParserCodigoBalanza` → cliente y habeas data (sin autorización, se vende como Consumidor Final) → `Venta.AgregarProducto/AgregarPago/Cerrar` → `ServicioInventario.DescontarVentaAsync` por detalle (salida FEFO: excluye vencidos, ordena por vencimiento y `LoteId`; registra `MovimientoInventario`) → **un solo** `GuardarAsync`.

**Anulación:** `Exigir(AnularVenta)` → `Venta.Anular` → `ReintegrarVentaAsync` (devuelve cada cantidad a su lote en estante, movimiento `Devolucion`) → auditoría → guarda. El arqueo **resta** el efectivo de ventas anuladas.

**Arqueo y cierre:** `ServicioCaja.CerrarTurnoAsync(efectivoContado)`: calcula esperado con `TurnoCaja.CalcularEfectivoEsperado`, compara con la tolerancia `caja.tolerancia_arqueo`, audita la diferencia.

**Reabastecimiento:** `GenerarSolicitudesAsync` crea `Reabastecimiento(Pendiente)` para productos bajo mínimo (sin duplicar pendientes); `AtenderAsync` traslada de bodega a estante. `Cancelar` deja el estado `Cancelado`.

**Nómina:** `ServicioFinanzas.CalcularAsync(empleadoId, anio, mes)`: exige `GestionarPersonal`, valida periodo y duplicados, usa parámetros `nomina.*`.

**Idempotencia de cobro (UI):** generar `ClaveIdempotencia = Guid.NewGuid().ToString("N")` al abrir el cobro; reutilizarla solo al reintentar la misma venta; deshabilitar el botón mientras corre. Índice único sobre `Venta.ClaveIdempotencia`.

---

## 6. Roles y permisos

Cuatro roles de semilla (`Supermercado.Datos/Semillas.cs`): `Admin`, `Gerente`, `Cajero`, `Bodeguero`. Los permisos son banderas `[Flags]` dentro de `Rol`; la matriz es editable desde la aplicación. **«Supervisor» no es un rol:** es el mecanismo de autorización POS (`ValidarSupervisorAsync`, permiso `AutorizarOperacionPos`). **«Compras» no es un rol:** es el permiso `GestionarCompras` y un módulo de la GUI.

| Permiso | Admin | Gerente | Cajero | Bodeguero |
| :-- | :--: | :--: | :--: | :--: |
| `Vender` | ✅ | | ✅ | |
| `AnularVenta` | ✅ | ✅ | | |
| `AbrirCerrarTurno` | ✅ | | ✅ | |
| `VerInventario` | ✅ | ✅ | | ✅ |
| `AjustarInventario` | ✅ | | | ✅ |
| `Reabastecer` | ✅ | | | ✅ |
| `GestionarProductos` | ✅ | | | ✅ |
| `VerReportes` | ✅ | ✅ | | |
| `VerFinanzas` | ✅ | ✅ | | |
| `GestionarPersonal` | ✅ | ✅ | | |
| `GestionarRoles` | ✅ | | | |
| `GestionarTarifas` | ✅ | | | |
| `VerAuditoria` | ✅ | ✅ | | |
| `GestionarClientes` | ✅ | ✅ | ✅ | |
| `AutorizarOperacionPos` | ✅ | ✅ | | |
| `GestionarCompras` | ✅ | ✅ | | ✅ |
| `GestionarContabilidad` | ✅ | ✅ | | |
| `MantenimientoSistema` | ✅ | | | |

- `SesionActual.Exigir(permiso)`: (1) si el empleado está inactivo cierra sesión y lanza `AccesoDenegadoException`; (2) si `DebeCambiarClave` lanza `DebeCambiarClaveException`; (3) si falta el permiso lanza `AccesoDenegadoException`.
- Crear empleado/usuario exige que el rol no supere el alcance del actor (`ExigirAlcanceDelRolAsync`); cambiar rol exige `GestionarRoles`.
- Agregar un permiso: nuevo valor en `Permiso` (siguiente potencia de 2) → asignarlo en `ValoresIniciales` → `sesion.Exigir(...)` al inicio del caso de uso → actualizar la matriz de este archivo. La semilla agrega permisos faltantes a roles existentes sin sobrescribir los editados (`AsegurarPermisosFaltantesAsync`).
- Lecturas hoy sin `Exigir` (deuda P2): productos, impuestos, categorías, proveedores y empleados. No confundir ocultar botones con autorizar.

---

## 7. Modelo de datos (resumen)

- **TPH** (una tabla + `Discriminator`): `Productos` (unitario/pesado), `Impuestos` (IVA/retención), `Pago` (efectivo/tarjeta/transferencia).
- **Stock en entidades separadas** (ADR-001): `StockEstante` y `StockBodega` heredan de `StockLote` (abstracta, no mapeada).
- **Índices únicos:** código de barras, lote por producto, lote en cada stock, documento de empleado y de cliente, usuario, rol, clave de parámetro, widget por empleado y `Venta.ClaveIdempotencia` (admite NULL).
- **Borrado:** todas las FK son `Restrict`; las ventas se anulan, no se eliminan.
- **Dinero:** `long` en pesos colombianos; porcentajes como `int` en puntos básicos (`1900` = 19 %). Productos pesados: cantidades en **gramos**, precio/costo por **kg**.
- **Fechas:** `DateTime` en UTC; `DateOnly` para fechas sin hora; `FechaCreacion` la asigna `SigsDbContext` en `SaveChanges`.
- **Parámetros** (tabla `Parametro`, clave única): `seguridad.max_intentos`=5, `inventario.dias_alerta`=15, `caja.tolerancia_arqueo`=0, `nomina.*` (salario mínimo, auxilio, tope, salud_pb=400, pension_pb=400), `integraciones.*` (timeout_seg=10, reintentos=2, trm_habilitada, codigo_barras_habilitado, trm_token, resend_token, resend_remitente), `tributario.responsable_iva`=1, `negocio.nombre/nit/direccion/telefono`, `sistema.carpeta_respaldos`. La semilla solo agrega claves faltantes.
- **Brechas conocidas del modelo:** sin FK en varios identificadores sueltos (`ProductoId` en stock/movimientos/mermas/reabastecimientos; `EmpleadoId` en gastos/auditoría/nómina/intentos/widgets; `Venta.TurnoCajaId`); sin tokens de concurrencia en `StockLote`, `Venta`, `TurnoCaja`; sin índice único parcial de "un turno abierto por caja"; migración `Inicial` no incremental; SQLite no impone tipos ni longitudes.

---

## 8. Convenciones de código

- Dominio en **español**; términos técnicos universales en inglés. Proyectos `Supermercado.<Capa>`; clases PascalCase; métodos asíncronos con sufijo `Async`; campos privados `_camelCase`; servicios `Servicio<Módulo>`; repositorios `<Entidad>Repositorio`; widgets `<Nombre>Widget`.
- Formato: 4 espacios, llaves Allman, ~88 columnas, `sealed` en hojas de TPH, comentarios en español que expliquen el **porqué**.
- **Dinero:** siempre `long`; nunca `double`/`decimal` en la base. Usar `Dinero.DividirRedondeando` y `Dinero.Porcentaje`. El IVA se **extrae** de precios que ya lo incluyen.
- **Reloj:** inyectar `TimeProvider`; prohibido `DateTime.UtcNow/Today`. `reloj.AhoraUtc()` y `reloj.HoyLocal()`.
- **Errores:** usar el catálogo de `Excepciones.cs` (`ValidacionException`, `VentaInvalidaException`, `StockInsuficienteException`, `TurnoInvalidoException`, `AccesoDenegadoException`, `CredencialesInvalidasException`, `CuentaBloqueadaException`, `SesionNoIniciadaException`, `DebeCambiarClaveException`, `ParametroFaltanteException`, `ServicioNoConfiguradoException`). Prohibido `catch (Exception)` que silencie bugs propios. La UI muestra `TraductorExcepciones.Traducir(ex)`, nunca el stack trace.
- **Datos personales:** no imprimir datos del cliente si `AutorizaTratamientoDatos` es falso (usar Consumidor Final). Secretos fuera del repositorio.
- **Pruebas:** un archivo por área; nombres en español que describan la regla; `RelojFijo`; deterministas e independientes del orden; todo bug relevante agrega su prueba de regresión.
- **Git:** ramas `feat/`, `fix/`, `docs/`, `test/`, `ci/` (para trabajo con agentes ver sección 14); commits convencionales en español, imperativo y corto (`feat(ventas): ...`). PR con qué/por qué/cómo se probó; `dotnet build` sin advertencias y `dotnet test` en verde.

---

## 9. Integraciones externas

| Contrato | Implementación | Notas |
| :-- | :-- | :-- |
| `ITrmClient` | `ClienteTrmDatosGov` | datos.gov.co `32sa-8pi3`; timeout y reintentos con espera progresiva (200 ms … 2 s); respaldo del último valor |
| `IConsultaCodigoBarras` | `ClienteCodigoBarrasOff` | Open Food Facts v2; requiere `User-Agent` propio y atribución ODbL |
| `IVerificadorCorreo` | `VerificadorCorreoNulo` | solo se activa con `SIGS_EMAIL_VERIFIER_URL` |
| `IServicioRespaldo` | `ServicioRespaldo` | copia en caliente de SQLite con `BackupDatabase`/`VACUUM INTO`; exige `GestionarRoles` |
| `IGeneradorTicket` / `IServicioReportes` | QuestPDF | ticket 80 mm, nómina, ventas, inventario, arqueo |
| `IClienteTelegram` | `ClienteTelegramHttp` | long polling |
| `IClienteGemini` / `IVinculosTelegram` | `ClienteGeminiHttp` / `VinculosTelegram` | ver sección 10 |

Apagado de APIs abiertas: `SIGS_APIS_HABILITADAS=0` (todas), `SIGS_TRM_HABILITADA=0`, `SIGS_OFF_HABILITADA=0`, o en caliente con `integraciones.trm_habilitada` / `integraciones.codigo_barras_habilitado`. **La venta nunca depende de internet.** Política BYOK (ADR-019): el supermercado ingresa sus propias claves y asume el costo de planes que superen lo gratuito.

---

## 10. Asistente de Telegram (ADR-029)

`TelegramWorker` es un `BackgroundService` con long polling que vive mientras corre Avalonia. Crea un scope por actualización. Sin `SIGS_TELEGRAM_BOT_TOKEN` queda inactivo sin impedir abrir SIGS.

- **Comandos locales** (funcionan sin Gemini): `/stock` (`VerInventario`), `/ventas` (`VerReportes`), `/caja` (`VerFinanzas`), `/resumen` (según permisos), `/quien`, `/desvincular`, `/start CODIGO`.
- **Gemini** solo recibe lenguaje natural y puede llamar **6 herramientas cerradas** declaradas en `TelegramSoporte.cs`; nunca accede a repositorios ni al contexto EF.
- **Seguridad:** solo chats privados vinculados con código de un uso (10 min de vigencia); identidad de Telegram coincidente; límite de 20 mensajes/min; anulaciones con botón a un Gerente vinculado (callback de un solo uso, re-verifica rol); reabastecimiento requiere confirmación; auditoría con `Origen: Telegram`; contexto de sesión aislado (no cambia la sesión de escritorio).
- **Variables de entorno:** `SIGS_TELEGRAM_BOT_TOKEN`, `SIGS_GEMINI_API_KEY` (viaja en el encabezado `x-goog-api-key`, no se loguea), `SIGS_GEMINI_MODEL` (por defecto `gemini-3.8-flash`), `SIGS_GEMINI_MODEL_RESPALDO` (por defecto `gemini-3.5-flash`), `SIGS_TELEGRAM_RESUMEN_HORA=HH:mm` (opcional). Un 503 del modelo principal se reintenta una vez con el de respaldo.
- **No se guardan credenciales** en la base ni en el repositorio. Los vínculos viven en `telegram-vinculos.json`.
- *Por confirmar:* que los nombres de modelo por defecto existan realmente en la API de Gemini.

---

## 11. Interfaz y diseño

- **Tokens en capas:** `Primitives` → `Semantic` → `Geometry`/`Typography` → `SemiBridge` (puente con Semi.Avalonia). Temas: **Claro Cálido**, **Oscuro Slate** y **Alto Contraste**; se persiste por máquina con `IServicioPreferencias` y se aplica antes de crear la ventana (ADR-028). `SemiBridge.axaml` solo cubre los controles de Semi que SIGS usa: al adoptar uno nuevo hay que mapear sus claves.
- **Configuración:** overlay `ConfiguracionView` en `MainWindow.axaml`, accesible desde login y shell (apariencia, textos legales empaquetados en `Assets/Legal/`, versión). Los textos legales son **borradores sin revisión jurídica**.
- **POS:** atajos `F1`–`F5` y `Escape`; campo de código siempre enfocado (lector USB tipo *keyboard wedge*); búsqueda de cliente por documento con `Enter`; alta de cliente con habeas data (`F5`); balanzas EAN-13 GS1.
- **El menú filtra módulos por rol** (`AplicarPermisosDeNavegacion`), pero la autorización real es `Exigir` en Lógica.
- **Impresión:** `IImpresorTicket` (térmica ESC/POS y PDF, tirilla continua de 80 mm).

**Reglas de oro de la UI:** (1) la UI nunca es la autoridad; (2) la UI no construye entidades de pago, arma comandos simples; (3) un scope de DI por operación; (4) botón único: deshabilitar mientras escribe; (5) no mostrar secretos (PasswordBox, placeholder «•••• configurado», sin logs); (6) no prometer multi-terminal mientras no se cierre ADR-010; (7) unidades explícitas (gramos, kg, pesos); (8) errores traducidos.

---

## 12. Compilar, probar y desplegar

```bash
git clone https://github.com/Brimx/SIGS.git
cd SIGS
dotnet restore Supermercado.slnx
dotnet build Supermercado.slnx
dotnet run --project Supermercado.GUI
dotnet test Supermercado.Pruebas/Supermercado.Pruebas.csproj
```

Migraciones EF (la GUI no referencia Datos, por eso se usa la fábrica de diseño):

```bash
dotnet ef migrations add <Nombre> --project Supermercado.Datos --startup-project Supermercado.Datos --output-dir Migraciones
dotnet ef database update --project Supermercado.Datos --startup-project Supermercado.Datos
```

Publicación autocontenida: `dotnet publish Supermercado.GUI/Supermercado.GUI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publicacion/windows` (cambiar a `linux-x64` para Linux). La base queda en la carpeta de datos del usuario, no junto al ejecutable.

**Producción de una terminal:** publicar en Release, ejecutar una vez para crear la base, inicializar el administrador con clave temporal (obliga a cambiarla), cargar parámetros `negocio.*`, `tributario.responsable_iva`, `integraciones.*`, `nomina.*` y `sistema.carpeta_respaldos`, programar respaldo y **probar la restauración**.

**Checklist de entrega:** build sin errores ni advertencias; tests en verde; CI en verde; base creada con la semilla de 4 roles; login de admin con cambio de clave; parámetros cargados; consolidado fiscal revisado; respaldo y restauración verificados; rutas confirmadas en Windows y Linux; documentación actualizada.

**Problemas frecuentes:** «database is locked» (dos procesos sobre el mismo archivo; SQLite no es multi-terminal); base que se recrea vacía (ruta o permisos); `ServicioNoConfiguradoException` (API pedida con cliente nulo); `ParametroFaltanteException` (falta una clave); build falla (versión de .NET: confirmar con `dotnet --version`).

**Estado de despliegue:** SQLite en una terminal está implementado. Multi-terminal con PostgreSQL local (+ réplica opcional) es objetivo y hoy es uno de los frentes activos (ver archivo 01). **Esta documentación no certifica preparación para producción.**

---

## 13. Decisiones de arquitectura (ADR)

El texto completo de cada ADR está en `docs/_archivo/decisiones.md` (si ya se archivó). Estado según las notas originales:

| ADR | Decisión | Estado |
| :-- | :-- | :-- |
| 001 | Stock en entidades separadas por ubicación (estante/bodega) | Vigente |
| 002 | Tarifas de impuestos en puntos básicos enteros | Vigente |
| 003 | El precio de venta incluye el IVA (se extrae) | Vigente |
| 004 | Los servicios de dominio no guardan | Vigente la regla; el mecanismo real es `RepositorioBase.GuardarAsync` (el cuerpo cita `IUnidadDeTrabajo`, que no existe) |
| 005 | Parámetros editables en una tabla | Vigente |
| 006 / 006b | Reloj inyectado, fechas UTC; permisos como banderas en `Rol` | Vigente |
| 007 | APIs externas tras interfaces con respaldo | Vigente |
| 008 | SQLite en esta entrega y PostgreSQL local como objetivo | Retirado de `main`; objetivo futuro (rama `completo`); **reactivado como frente activo** |
| 009 | La lógica no usa EF Core directamente | Vigente (EF vive en Datos) |
| 010 | Concurrencia multi-terminal como deuda técnica | **Abierta.** Mitigación planificada: transacciones con bloqueo, tokens `xmin`, índice único parcial de turno abierto, reintentos ante `40001`/`DbUpdateConcurrencyException` |
| 011 | Guardado administrativo y respaldo interno de parámetros | Vigente |
| 012 | Reintentos de TRM con espera progresiva y reloj inyectado | Vigente |
| 013 | Excepciones de dominio en lugar de errores genéricos | Vigente |
| 014 | Abrir turno exige caja existente y activa | Vigente |
| 015 | Documentación viva y catálogo de código curado | Vigente (ahora consolidada en 2 archivos) |
| 016 | Cálculo del margen por categoría | Vigente (corregido para productos pesados) |
| 017 | QuestPDF bajo Licencia Comunitaria | Vigente |
| 018 | Programa de puntos de clientes | Retirado de `main` (rama `completo`) |
| 019 | APIs abiertas activas por defecto, apagables (BYOK) | Vigente |
| 020 | Patrón Outbox hacia Supabase/Neon | Retirado de `main` (rama `completo`) |
| 021 | Idempotencia de venta con clave única | Vigente |
| 022 | Documento Equivalente Electrónico POS DIAN | Retirado de `main` (rama `completo`); queda el consolidado fiscal |
| 023 | Códigos de balanza GS1 y conversor de unidades | Vigente |
| 024 | Habeas data (Ley 1581) y Consumidor Final | Vigente |
| 025 | Switch de régimen tributario (responsable/no responsable de IVA) | Vigente |
| 026 | Semi.Avalonia, Lucide, tipografía local e impresión dual | Vigente |
| 027 | Proveedor dual PostgreSQL 17 / SQLite y 10 roles | **Retirado de `main`** (hoy hay 4 roles). Sirve de referencia para el frente PostgreSQL |
| 028 | Tokens de dos roles, puente con Semi, temas por máquina | Vigente |
| 029 | Asistente Telegram con herramientas cerradas y sesiones vinculadas | Vigente |

**Referencia para PostgreSQL:** ADR-027 describía el diseño anterior: Npgsql 10.x, variable `SIGS_POSTGRES_CONNECTION` (si existe usa `UseNpgsql`, si no `UseSqlite`), `postgres:17-alpine` por Docker con base `sigs` y usuario `sigs_user`, e inicialización automática con `CrearYSembrarAsync()`. Úsalo como referencia (`git show completo:ruta`), no como merge.

---

## 14. Reglas de trabajo para agentes (obligatorias)

1. **No crear archivos de documentación nuevos.** La documentación vive en estos 2 archivos (`00-CONTEXTO-GLOBAL.md` y `01-PENDIENTES-Y-BITACORA.md`). Todo lo nuevo se agrega como sección dentro de ellos. Las notas viejas están en `docs/_archivo/` solo como historia.
2. **El código manda sobre la documentación.** Si encuentras una contradicción, corrige el documento y regístralo en la bitácora.
3. **Cierre de sesión obligatorio:** actualizar la sección de tu agente en la bitácora (qué se hizo, con commits; qué falta; decisiones tomadas; siguiente paso exacto) y, si cambió la arquitectura, la configuración o una decisión, actualizar este archivo. Quien lea solo estos 2 archivos debe poder continuar sin preguntar.
4. **Cada agente edita solo su propia sección de la bitácora** para evitar conflictos de merge.
5. **Nunca poner secretos** (tokens, claves, cadenas de conexión, contraseñas) en el repositorio ni en la documentación.
6. **Todo cambio de comportamiento lleva prueba.** `dotnet build` sin advertencias y `dotnet test` en verde antes de cada commit.
7. **Una rama y una carpeta de trabajo (git worktree) por agente:**
   - `agente/opencode-ui-chatbot` en `../sigs-opencode`
   - `agente/codex-postgres` en `../sigs-codex`
   - Crear con `git worktree add ..\sigs-opencode -b agente/opencode-ui-chatbot` desde `main`.
8. **Separación de áreas:** el agente de UI/chatbot no toca `Supermercado.Datos`; el agente de PostgreSQL no toca las vistas de `Supermercado.GUI`. Si algo exige cruzar la frontera, se anota en la bitácora y se coordina.
9. Commits pequeños, convencionales y en español. La fusión a `main` se revisa en conjunto al terminar ambos frentes.
10. **Respaldar antes de tocar datos reales.** El archivo `.db` contiene hashes, tokens y datos personales: no guardarlo en carpetas sincronizadas sin cifrar.
