# SIGS: Pendientes y bitácora

> Este archivo es el **estado vivo** del proyecto. El contexto estable (arquitectura, convenciones, roles, reglas para agentes) está en `00-CONTEXTO-GLOBAL.md`. **Lee primero el 00 y luego este.**
>
> Última actualización: 2026-12-08 (generado desde las notas originales; no se contrastó con el código).

---

## 0. Tarea previa pendiente (la hace el primer agente que abra el repo)

1. Copiar `00-CONTEXTO-GLOBAL.md` y `01-PENDIENTES-Y-BITACORA.md` a `docs/` en `main`.
2. Mover con `git mv` las 16 notas antiguas (`actualizacion-propuesta.md`, `arquitectura.md`, `catalogo-codigo.md`, `conceptos-aplicados.md`, `convenciones.md`, `decisiones.md`, `despliegue.md`, `diccionario-datos.md`, `glosario.md`, `manual-usuario.md`, `matriz-permisos.md`, `modelo-er.md`, `pendientes-ui.md`, `plan-pruebas.md`, `requisitos-trazabilidad.md`, `sistema-diseno-tokens-ui.md`) a `docs/_archivo/`. **No borrarlas.** Dejar en `docs/` solo estos 2 archivos, `diagrama-arquitectura.png` y `Presentacion_SIGS.html`.
3. Ejecutar `dotnet test` y anotar aquí el conteo real y la fecha (ver sección 4, discrepancias).
4. Commit en `main` (por ejemplo `docs: consolidar documentación en 2 archivos globales`). **Solo después** crear los worktrees de los agentes.

---

## 1. Estado actual del proyecto (resumen)

- **Núcleo funcional completo sobre SQLite:** POS, turnos, inventario dual con FEFO, clientes con habeas data, personal y roles, compras, contabilidad/consolidado fiscal, dashboards, reportes PDF, login y menú filtrado por rol.
- **Pruebas:** suite xUnit en verde. Conteo **por confirmar** (ver sección 4). Compilación con 0 advertencias y 0 errores según las notas.
- **Telegram + Gemini:** el asistente ya está implementado en `main` (ADR-029); falta dejarlo operativo de punta a punta con credenciales reales.
- **Los P0 de la auditoría están cerrados o mitigados** (credenciales demo en la GUI, escalada de privilegios, `PagoPuntos` fuera de alcance). **Siguen abiertos varios P1/P2** (sección 3).
- **No recomendado para producción** hasta cerrar secretos/PII en claro, concurrencia multi-terminal, revalidación de sesión y migraciones incrementales.

---

## 2. Frentes activos (en orden de trabajo)

### Frente A. Desbordamientos de UI: corrección real (agente: opencode)

**Contexto:** la última corrección que hizo opencode fue **ensanchar el cuadro** donde se desbordaba el contenido. Eso no es una solución: el problema reaparece con textos largos o cifras grandes.

**Qué hacer:**
- Auditar **todas** las vistas `.axaml` y usar layout robusto: `Grid` con columnas `*` y `Auto`, `TextTrimming="CharacterEllipsis"` más `ToolTip` con el texto completo, `TextWrapping` donde aplique, `MinWidth`/`MaxWidth`, y `ScrollViewer` donde el contenido pueda crecer.
- Cifras monetarias (miles, valores grandes) que no se corten.
- Probar con ventana pequeña, nombres largos (producto, cliente, proveedor, empleado) y montos extremos.
- Añadir pruebas donde sea viable (`Supermercado.Pruebas/GUI/`).

**Criterio de cierre:** ninguna vista corta, solapa u oculta contenido en ventana pequeña ni con datos largos; sin ensanchar controles como parche.

### Frente B. Chatbot de Telegram con token y API operativos (agente: opencode)

**Contexto:** `TelegramWorker`, `ClienteTelegramHttp` y `ClienteGeminiHttp` existen. Falta dejarlo funcionando con credenciales reales. Detalle de diseño en `00-CONTEXTO-GLOBAL.md` sección 10.

**Qué hacer:**
- Configurar `SIGS_TELEGRAM_BOT_TOKEN`, `SIGS_GEMINI_API_KEY`, `SIGS_GEMINI_MODEL` y `SIGS_GEMINI_MODEL_RESPALDO` como variables de entorno en la máquina.
- Verificar con llamadas reales que el token es válido (`getMe`) y que los modelos por defecto (`gemini-3.8-flash`, `gemini-3.5-flash`) existen en la API; si no, corregir los valores por defecto y registrarlo aquí.
- Añadir en Configuración un diagnóstico **«Probar conexión»** que muestre solo el estado (configurado / válido / error), **nunca** los valores.
- **No guardar tokens en SQLite ni en el repositorio** (está abierto el riesgo P1 de secretos en claro).
- Probar el flujo completo: vincular chat con código, `/stock`, `/ventas`, `/caja`, `/resumen`, una consulta en lenguaje natural vía Gemini y una operación con confirmación (anulación o reabastecimiento).

**Criterio de cierre:** el bot responde en un chat real vinculado, los comandos fijos funcionan, la consulta en lenguaje natural funciona, las acciones piden confirmación, y la bitácora explica cómo configurar las credenciales en una máquina nueva.

### Frente C. Migración de SQLite a PostgreSQL (agente: codex)

**Contexto:** hoy `main` solo usa SQLite (`UseSqlite` en `Supermercado.Datos/Contexto.cs`). El proyecto tiene un MCP de PostgreSQL conectado que se usa **solo para inspeccionar** esquema y datos.

**Qué hacer:**
- Mantener **SQLite como valor por defecto**. Si existe `SIGS_POSTGRES_CONNECTION`, usar `Npgsql.EntityFrameworkCore.PostgreSQL` (versión compatible con EF Core 10 / .NET 10). La capa Lógica y la GUI no deben acoplarse al motor.
- La rama `completo` tuvo un proveedor dual: usarla solo como referencia (`git show completo:ruta`); **no hacer merge**, porque `main` fue simplificado después.
- Revisar lo que cambia entre motores: dinero `long` → `bigint`; fechas UTC → `timestamptz` (Npgsql exige `Kind=Utc`); comparación de texto sin distinguir mayúsculas (SQLite la tolera, Postgres no); la migración `Inicial` (hoy genera el DDL desde el modelo y no es incremental, debe ser consciente del proveedor); `ServicioRespaldo` (usa `BackupDatabase` de SQLite: en Postgres debe deshabilitarse o usar `pg_dump`).
- Cerrar la deuda de concurrencia (ADR-010) aprovechando Postgres: **índice único parcial** de un turno abierto por caja; control de stock concurrente (bloqueo de filas o aislamiento adecuado, tokens `xmin`) con reintentos acotados ante `40001`/`DbUpdateConcurrencyException`, para impedir sobreventa, doble anulación y doble apertura de turno.
- `docker-compose` con `postgres:17-alpine` **solo para desarrollo**, credenciales por variables de entorno.
- El MCP de Postgres **no escribe ni cambia el esquema**: todo cambio pasa por código y migraciones del repositorio.
- Pruebas: la suite actual debe seguir en verde en SQLite; añadir pruebas de integración contra Postgres que se **omitan** si no existe `SIGS_POSTGRES_CONNECTION`.
- **Por definir (pendiente de respuesta del dueño del proyecto):** dónde corre el Postgres conectado por MCP (local con Docker, Supabase o Neon). Afecta cadena de conexión, SSL y respaldos. Mientras tanto, asumir **Postgres local**.

**Criterio de cierre:** SIGS arranca, siembra y opera sobre Postgres con la misma suite funcional; SQLite sigue funcionando; las pruebas de concurrencia demuestran que no hay sobreventa ni doble turno; ADR-010 queda cerrado o con deuda explícita.

---

## 3. Backlog priorizado (pendientes ya conocidos)

### P1: antes de operar con datos reales o varias terminales

| Hallazgo | Estado | Nota |
| :-- | :-- | :-- |
| Secretos y PII en SQLite sin cifrar (tokens de integración, hashes, datos personales; respaldos y logs) | **Abierto** | Cifrar o usar keyring del SO, permisos restrictivos en archivos, redactar logs, separar configuración pública de secretos. `ServicioParametros.ObtenerTextoAsync` no exige permiso y puede devolver secretos |
| Concurrencia multi-terminal (SQLite sin WAL/`busy_timeout`; check-then-insert de turno sin índice único parcial) | **Abierto** | Se ataca en el Frente C |
| Sesión cacheada: `SesionActual` no revalida rol/estado contra la BD | **Parcial** | Revalidar permisos contra la BD o versionar/invalidar la sesión; tras cambiar rol, forzar re-login |
| Respaldo con `rutaOrigen` libre | **Parcial** | No está expuesto en la GUI; si se expone, validar ruta y verificar restauración |
| Validaciones de inventario | **Parcial** | Falta traducir el error de lote duplicado a un mensaje amable |

### P2: deuda a mitigar

| Hallazgo | Estado |
| :-- | :-- |
| Permisos de escritura demasiado amplios (`RegistrarGastoAsync` usa `VerFinanzas`; parámetros usan `GestionarPersonal`; cambiar precios usa `GestionarProductos`). Separar en `RegistrarGastos`, `CambiarPrecios`, `GestionarIntegraciones` | Parcial |
| Lecturas sin `Exigir`: productos, impuestos, categorías, proveedores, empleados | Abierto |
| Overposting: los servicios aceptan entidades completas (`SolicitudVenta.Pagos`, `ServicioPersonal.CrearAsync`, `ServicioProductos.RegistrarAsync`). Usar comandos/DTOs | Parcial |
| Overflow numérico en dinero: aritmética sin `checked` ni topes (`Dinero`, `ProductoPesado.CalcularSubtotal`, `Iva`) | Abierto |
| Autenticación: enumeración por timing (falta hash dummy para usuario inexistente), clave solo longitud 8, PIN sin complejidad | Abierto |
| Migración `Inicial` no incremental: bases con esquema anterior no reciben columnas nuevas | Abierto (se toca en Frente C) |
| Validación de formularios en la GUI: el alta de cliente en POS solo exige documento y nombre no vacíos | Parcial |
| `GeneradorDatosDemo` siempre registrado: condicionar al entorno de desarrollo | Parcial (la GUI ya no lo expone) |

### Cerrados (no reabrir salvo regresión)

Credenciales demo en login/onboarding; escalada de privilegios vía `GestionarPersonal` (`ExigirAlcanceDelRolAsync`, cambio de rol exige `GestionarRoles`); `PagoPuntos` (fuera de alcance de `main`); reintento de cobro/idempotencia (índice único y limpieza de carrito antes de imprimir); traslado de lotes vencidos; margen de productos pesados (corregido y probado).

### Funcionalidad y UI pendientes

- **Gestión de clientes:** pantalla para editar, desactivar y listar (permiso `GestionarClientes`); hoy solo existe el alta desde caja.
- **Validación de formularios en la GUI:** restringir la entrada (sin dígitos en nombres), error junto al campo, deshabilitar «Guardar» mientras sea inválido, mostrar `ValidacionException.Message` vía `TraductorExcepciones.Traducir`. Reglas en `Validador` (`EsNombreValido`, `EsDocumentoValido` 5–15 dígitos, `EsNitValido` 6–12 con `-DV`, `EsTelefonoValido` 7–10, `EsCorreoValido`).
- **Backend:** validar `Producto` (formato de código de barras EAN-8/13/UPC) si se decide la regla.
- **Configuración → «Integraciones y Conectividad»:** pantalla BYOK para `integraciones.trm_habilitada/trm_token`, `integraciones.codigo_barras_habilitado`, `integraciones.resend_token/resend_remitente`; campos de contraseña con ojo, placeholder «•••• configurado», botón de probar conexión, enlaces para abrir en el navegador. La caja nunca bloquea si una API falla.
- **Atajos de teclado del POS:** definirlos en un único lugar y mostrarlos en la UI (cobrar, buscar producto, asociar cliente, anular línea, cancelar venta).
- **Configuración:** preferencia de tema por usuario (hoy es por máquina); opción «seguir al sistema»; alto contraste no cubre controles de terceros no mapeados en `SemiBridge.axaml`.
- **Textos legales** (`Assets/Legal/`): borradores que requieren **revisión jurídica** (finalidad, retención, derechos del titular, aviso DIAN) antes de distribuir.
- **Respaldos en la GUI** (navegación de respaldos; avisar que el `.db` contiene PII y secretos) e **impresora física** (selección y prueba de impresión ESC/POS).
- **Dashboard:** widget de clientes (opcional).
- **Envío de recibos por correo (Resend)** y **verificador de correo (Reacher):** pendientes; hoy `VerificadorCorreoNulo`.
- **Académico:** pasar al documento original de la propuesta los bloques de reemplazo (§1 resumen, §3 justificación, §5 alcance, etc.) que estaban en `actualizacion-propuesta.md` (ahora en `docs/_archivo/`); confirmar con la rúbrica .NET 10 y Avalonia 12.

### Objetivo futuro (fuera de `main`, rama `completo`)

Réplica Outbox a Supabase/Neon, emisión electrónica DIAN (UBL 2.1/CUDE), programa de puntos y los 10 roles canónicos.

---

## 4. Discrepancias detectadas y puntos por confirmar

| Tema | Detalle | Acción |
| :-- | :-- | :-- |
| Conteo de pruebas | `plan-pruebas.md` decía **428** (medición local del 2026-12-03); `pendientes-ui.md` decía **443** (revisión del 2026-11-22); `actualizacion-propuesta.md` decía 428 | Ejecutar `dotnet test` y registrar aquí el valor real y la fecha |
| Modelos de Gemini | Los defaults `gemini-3.8-flash` y `gemini-3.5-flash` no se verificaron | Probar con la API real (Frente B) |
| Alcance de ADR-027 y ADR-029 | ADR-027 (Postgres dual, 10 roles) está retirado de `main`; ADR-029 (Telegram) está vigente | Ya reflejado en el archivo 00; mantener coherencia |
| Documentación sin contrastar con el código | Todo lo de los archivos 00 y 01 viene de las notas | El primer agente debe verificar referencias a archivos y números de línea |
| Hosting del Postgres del MCP | No se sabe si es local, Supabase o Neon | Responder y anotar aquí |

---

## 5. Entorno de trabajo con agentes

- **Agentes:** opencode y Codex, en paralelo, cada uno en su rama y su carpeta (reglas completas en `00-CONTEXTO-GLOBAL.md` sección 14).
- **Estado de herramientas al 2026-12-08:** el plan gratuito de opencode **se agotó** (mensaje de uso gratuito excedido, reintento en ~5 h). El modelo `DeepSeek V4.1 Flash Free` también quedó bloqueado por el mismo límite. Hasta que se renueve, los frentes de opencode (A y B) pueden esperar o pasarse a Codex.
- **Orden recomendado:** primero la Tarea 0 (sección 0); luego Frente C en Codex; Frentes A y B en opencode cuando haya cuota (o en Codex después del C).
- **Comandos de preparación** (en la carpeta del repo, con `main` limpio y la Tarea 0 ya commiteada):

```powershell
git worktree add ..\sigs-opencode -b agente/opencode-ui-chatbot
git worktree add ..\sigs-codex -b agente/codex-postgres
```

- **Al terminar ambos frentes:** fusionar las dos ramas en `main`, revisar conflictos (los puntos de contacto probables son `Composicion.cs` y la pantalla de Configuración) y correr la suite completa.

---

## 6. Bitácora

> Reglas: cada agente edita **solo su sección**. Cada entrada lleva fecha, qué se hizo (con commits), qué quedó pendiente, decisiones tomadas y el siguiente paso exacto.

### Bitácora: Claude (chat de planificación)

**2026-12-08**
- Se leyeron las 16 notas de `docs/` (zip entregado) y se generaron estos 2 archivos globales para sustituirlas.
- Se definieron los 3 frentes (A UI, B chatbot, C Postgres) y el reparto entre opencode y Codex.
- **Decisiones:** 2 archivos globales como única documentación viva; notas antiguas a `docs/_archivo/` sin borrar; una rama y un worktree por agente; Postgres solo por código y migraciones (el MCP solo inspecciona).
- **Estado:** el Prompt 0 (consolidar docs con opencode) quedó **reemplazado** por este documento, porque opencode agotó su cuota. Queda pendiente la Tarea 0 (sección 0).
- **Siguiente paso:** ejecutar la Tarea 0 y lanzar el Frente C en Codex.

### Bitácora: opencode

*(sin entradas todavía; asignado a Frentes A y B en la rama `agente/opencode-ui-chatbot`)*

### Bitácora: codex

*(sin entradas todavía; asignado al Frente C en la rama `agente/codex-postgres`)*

## 7. Guion de sustentación

> Verificado contra el código de `main` el 2026-12-08. Las rutas son relativas a la raíz del repositorio; los números son líneas actuales al redactar esta sección. En la arquitectura académica de tres capas, el dominio (`Entidades`) acompaña a la capa de lógica/negocio y la persistencia es `Datos`; técnicamente la solución separa esos elementos en cuatro proyectos, más el proyecto de pruebas.

### 7.1 Fichas para explicar

#### SRP (responsabilidad única)
1. **Qué es:** una clase debería tener una razón principal para cambiar.
2. **Dónde:** `ServicioVentas` en `Supermercado.Logica/Ventas.cs:18` y `Venta` en `Supermercado.Entidades/Ventas.cs:8`.
3. **Flujo:** al cobrar, `ServicioVentas.RegistrarVentaAsync` verifica permiso/turno, resuelve productos y cliente, crea y cierra la venta, descuenta inventario y guarda (`Ventas.cs:55-127`). `Venta` concentra reglas propias del estado y del total (`Entidades/Ventas.cs:43-101`).
4. **Conexiones:** GUI `PosViewModel` → `ServicioVentas` → entidades `Venta`, `Producto`, `Pago` → repositorio/Datos e `ServicioInventario`.
5. **Claridad:** **aceptable**. `Venta` tiene foco de agregado, pero `ServicioVentas` coordina muchos colaboradores y operaciones; para explicar SRP conviene distinguir coordinación de caso de uso de las reglas de la entidad.

#### OCP (abierto a extensión, cerrado a modificación)
1. **Qué es:** poder agregar comportamiento nuevo extendiendo el diseño y evitando editar lo estable.
2. **Dónde:** métodos abstractos/virtuales en `Producto` (`Supermercado.Entidades/Productos.cs:6-25`), `Pago` (`Supermercado.Entidades/Ventas.cs:155-167`) e `Impuesto` (`Supermercado.Entidades/Finanzas.cs:76-87`); implementaciones debajo de esas bases.
3. **Flujo:** en una venta, `DetalleVenta.Crear` llama a `producto.CalcularSubtotal(...)` e `impuesto.Calcular(...)` (`Entidades/Ventas.cs:120-137`); `Venta.AgregarPago` invoca `pago.Validar()` (`Entidades/Ventas.cs:57-62`). Esos puntos aceptan distintos subtipos.
4. **Conexiones:** Entidades define los contratos; Lógica los usa; Datos configura los tipos derivados; la GUI construye y muestra algunos tipos concretos.
5. **Claridad:** **aceptable, con límites demostrables**. El cálculo es extensible por herencia, pero la creación desde la aplicación y el modelo EF contienen listas/tipos concretos; el OCP no es completo de extremo a extremo.

#### LSP (sustitución de Liskov)
1. **Qué es:** cualquier subtipo debe poder ocupar el lugar de su base y respetar lo que el cliente espera.
2. **Dónde:** `ProductoPesado` y `ProductoUnitario` (`Supermercado.Entidades/Productos.cs:53-70`); `PagoEfectivo`, `PagoTarjeta`, `PagoTransferencia` (`Supermercado.Entidades/Ventas.cs:169-205`); `Iva` y `Retencion` (`Supermercado.Entidades/Finanzas.cs:89-115`).
3. **Flujo:** `DetalleVenta.Crear(Producto, cantidad)` no necesita conocer el producto concreto para obtener subtotal; `Venta` guarda `Pago` y delega la validación polimórficamente.
4. **Conexiones:** consumidor de dominio `Venta`/`DetalleVenta` → abstracciones `Producto`, `Pago`, `Impuesto` → subclases.
5. **Claridad:** **aceptable**. El cálculo de subtotal y `Validar` muestran sustitución. Hay ramas `is ProductoPesado` en logística/GUI (`Logica/Ventas.cs:223`, `GUI/ViewModels/PosViewModel.cs:439`) y comprobaciones concretas en reportes, así que agregar subtipos aún puede exigir cambios.

#### GRASP: Experto en Información
1. **Qué es:** asignar una operación a quien ya tiene los datos necesarios para hacerla.
2. **Dónde:** `Venta.Total`, `TotalPagado`, `Cambio` (`Supermercado.Entidades/Ventas.cs:27-32`) y `DetalleVenta.Crear` (`:120-138`); `TurnoCaja.CalcularEfectivoEsperado` en `Supermercado.Entidades/Caja.cs`.
3. **Flujo:** al cerrar una venta, la propia `Venta` suma detalles y pagos, calcula el faltante/cambio y valida invariantes; el servicio no duplica esos cálculos.
4. **Conexiones:** entidades de dominio calculan usando sus detalles/pagos; servicios de Lógica coordinan con repositorios y otras entidades.
5. **Claridad:** **fuerte** para `Venta` y `DetalleVenta`: los datos y la regla están juntos. Es un buen ejemplo oral de bajo acoplamiento accidental.

#### GRASP: Polimorfismo
1. **Qué es:** llamar la misma operación sobre una base y obtener la respuesta del subtipo real.
2. **Dónde:** `Producto.CalcularSubtotal`, `Pago.Validar`, `Impuesto.Calcular` en las rutas de Entidades ya citadas.
3. **Flujo:** `DetalleVenta.Crear` calcula sin preguntar si el producto es unitario o pesado; el despacho ejecuta la implementación concreta.
4. **Conexiones:** `ServicioVentas` → `Venta`/`DetalleVenta` → bases abstractas y tipos concretos en Entidades.
5. **Claridad:** **fuerte** para los cálculos de producto e impuesto; **aceptable** para los medios de pago porque la GUI elige explícitamente la clase concreta.

#### Cohesión alta / baja
1. **Qué es:** cohesión alta significa que los miembros de una clase trabajan para el mismo propósito; baja indica tareas poco relacionadas reunidas.
2. **Dónde:** alta: `Venta` en `Supermercado.Entidades/Ventas.cs:8-102`. Baja: `ServicioProductos` en `Supermercado.Logica/Productos.cs:14-475` combina catálogo, impuestos, categorías, proveedores, consultas externas y lotes.
3. **Flujo:** registrar un producto usa validación, búsqueda de duplicado, auditoría y persistencia dentro del servicio; sus métodos de mantenimiento cercanos también crean/actualizan categorías, proveedores y lotes.
4. **Conexiones:** `Venta` usa datos del agregado; `ServicioProductos` conecta entidades, varios repositorios, servicio de inventario, auditoría y consulta de códigos externos.
5. **Claridad:** **fuerte** como comparación. La responsabilidad conjunta de `Venta` está clara; `ServicioProductos` es un candidato visible para separar por casos de uso/módulos.

#### Acoplamiento alto / bajo
1. **Qué es:** acoplamiento bajo significa depender de contratos estables; alto significa depender de detalles concretos que hacen costoso cambiar.
2. **Dónde:** bajo: dashboard contra `IWidget` en `Supermercado.Logica/Dashboard.cs:349-361`, colección inyectada en `ServicioDashboard` (`:14`). Alto: `ServicioVentas` depende de repositorios concretos salvo `IVentaRepositorio` (`Supermercado.Logica/Ventas.cs:20-28`); `App.axaml.cs` importa y usa `InicializadorBaseDatos` de Datos (`Supermercado.GUI/App.axaml.cs:7,14-...`).
3. **Flujo:** al mostrar dashboard, el servicio recorre `IWidget` sin conocer la clase concreta. En el arranque, en cambio, GUI busca la clase concreta del inicializador de base de datos.
4. **Conexiones:** Dashboard Lógica → contrato `IWidget` → widgets concretos; arranque GUI → tipo de Datos expuesto transitivamente por referencia de proyecto.
5. **Claridad:** **aceptable**. Hay límites bien desacoplados en integraciones y widgets, pero varios servicios dependen de repositorios concretos y el arranque enlaza GUI con Datos.

#### Capas
1. **Qué es:** separar presentación, reglas/casos de uso y persistencia para que cada parte tenga un trabajo definido.
2. **Dónde:** GUI `Supermercado.GUI/ViewModels/PosViewModel.Pagos.cs:114-180`; caso de uso `Supermercado.Logica/Ventas.cs:55-127`; dominio `Supermercado.Entidades/Ventas.cs`; persistencia `Supermercado.Datos/Ventas.cs:8-23` y `Contexto.cs:19-65`.
3. **Flujo:** la GUI arma `SolicitudVenta`, Lógica controla permiso y venta, Entidades calcula/valida y Datos consulta/guarda en SQLite.
4. **Conexiones:** GUI → Lógica → Datos; Entidades es compartida por esas capas. `Composicion.cs:24-33` compone servicios y `Contexto.cs:184-196` registra persistencia.
5. **Claridad:** **aceptable**. Las responsabilidades son identificables, pero físicamente son cuatro proyectos si se cuenta Entidades; además `App.axaml.cs` usa directamente el inicializador de Datos. Para la respuesta del curso, explicar la correspondencia conceptual a tres capas sin afirmar que el repositorio tiene exactamente tres proyectos.

#### Interface vs clase abstracta
1. **Qué es:** una interfaz declara un contrato que distintas clases pueden cumplir; una abstracta comparte estado o implementación y puede dejar operaciones incompletas.
2. **Dónde:** interfaces `IWidget` (`Supermercado.Logica/Dashboard.cs:349-361`) e `IVentaRepositorio` (`Supermercado.Datos/Ventas.cs:8-23`); abstractas `Producto` (`Supermercado.Entidades/Productos.cs:6-25`), `Pago` (`Supermercado.Entidades/Ventas.cs:155-167`) e `Impuesto` (`Supermercado.Entidades/Finanzas.cs:76-87`).
3. **Flujo:** Dashboard recibe una lista de widgets de contrato común; `Venta` tiene una lista `Pago`, con datos y validación compartidos que cada medio especializa.
4. **Conexiones:** interfaz sirve de límite entre consumidor e implementación; clase abstracta organiza una familia de entidades del dominio que comparten campos/reglas.
5. **Claridad:** **fuerte**. `IWidget` vs `WidgetBase` (`Supermercado.Logica/DashboardWidgets.cs:16-41`) y `Pago` ofrecen contraste práctico; señalar que interface también puede incluir implementaciones por defecto, aunque aquí se usa como contrato.

#### Validaciones
1. **Qué es:** comprobar entradas e invariantes antes de aceptarlas o guardarlas.
2. **Dónde:** `Validador` en `Supermercado.Logica/Comun.cs:10-169`; `ServicioProductos.Validar` en `Supermercado.Logica/Productos.cs` (buscar `private static void Validar`); `Venta.Cerrar` y `Pago.Validar` en `Supermercado.Entidades/Ventas.cs:57-78, 155-205`.
3. **Flujo:** el POS convierte los campos a una solicitud; Lógica valida producto/código y negocio; Entidades valida cantidad, pago suficiente y cambio; si una regla falla se genera excepción antes de persistir.
4. **Conexiones:** UI puede dar aviso temprano, pero la validación obligatoria está en Lógica/Entidades; Datos aplica restricciones del almacenamiento.
5. **Claridad:** **aceptable**. Las reglas de backend están visibles y evitan depender solo de la pantalla; algunas validaciones de formulario siguen incompletas según backlog P2.

#### Excepciones: catálogo, lanzamientos y traducción
1. **Qué es:** una excepción comunica que una operación no pudo continuar por una regla o fallo; el traductor decide qué mensaje mostrar.
2. **Dónde:** catálogo completo en `Supermercado.Entidades/Excepciones.cs:1-34`; traducción en `Supermercado.Logica/Comun.cs:173-205`; cobro y captura en `Supermercado.GUI/ViewModels/PosViewModel.Pagos.cs:179-215`; login en `GUI/ViewModels/LoginViewModel.cs:163-168`.
3. **Flujo:** si falta turno, Lógica lanza `TurnoInvalidoException` (`Logica/Ventas.cs:74`); si pago no alcanza, dominio lanza `VentaInvalidaException` (`Entidades/Ventas.cs:70-75`); la GUI captura y envía al traductor. El traductor devuelve el mensaje de las excepciones de dominio conocidas; para otras registra el detalle y muestra un texto genérico.
4. **Conexiones:** Entidades define excepciones; Lógica las lanza; ViewModels de GUI las capturan y presentan. `TraductorExcepciones` se registra en `Composicion.cs:83-85`.
5. **Claridad:** **fuerte** para venta/login porque el recorrido es verificable; **débil** como catálogo total: `GeminiNoDisponibleException` existe/lanza fuera de `Excepciones.cs` y no está incluida en el `switch` traductor, por lo que termina como error genérico. También existen `InvalidOperationException`, `ArgumentException`, `HttpRequestException` y otras estándar en código.

**Excepciones propias en `Excepciones.cs`, con un punto representativo de lanzamiento y salida al usuario:**

| Tipo | Lanzamiento representativo | Traducción / presentación |
| :-- | :-- | :-- |
| `AccesoDenegadoException` | `SesionActual.Exigir`, `Supermercado.Logica/Seguridad.cs:428-439` | Incluida; GUI en `LoginViewModel` / ViewModels que llaman `Traducir`. |
| `CredencialesInvalidasException` | autenticación y supervisor, `Logica/Seguridad.cs:36,73-89,119` | Incluida; `GUI/ViewModels/LoginViewModel.cs:163-168`. |
| `CuentaBloqueadaException` | autenticación, `Logica/Seguridad.cs:128` | Incluida; traducción común y mensaje del login. |
| `DebeCambiarClaveException` | `SesionActual.Exigir`, `Logica/Seguridad.cs:437` | Incluida; traducción común en ViewModels. |
| `ParametroFaltanteException` | `ServicioParametros`, `Logica/Seguridad.cs:351` | Incluida; ViewModels traducen al usuario. |
| `ServicioNoConfiguradoException` | `ClientesExternos.cs:77,87` | Incluida; ViewModels traducen al usuario. |
| `SesionNoIniciadaException` | propiedades/guardas de sesión, `Logica/Seguridad.cs:178,415` | Incluida; ViewModels traducen al usuario. |
| `StockInsuficienteException` | salida de inventario, `Logica/InventarioSalidas.cs:22` | Incluida; `InventarioViewModel` traduce, p. ej. `:237,349`. |
| `TurnoInvalidoException` | registrar venta/caja, `Logica/Ventas.cs:74`, `Logica/Caja.cs:38,57,96` | Incluida; POS/caja la traduce en sus ViewModels. |
| `ValidacionException` | `Validador` y servicios; p. ej. `Logica/Productos.cs:63-82` | Incluida; POS/inventario/etc. muestran el mensaje traducido. |
| `VentaInvalidaException` | reglas `Venta.Cerrar/Anular`, `Entidades/Ventas.cs:70-86` y servicio `Logica/Ventas.cs:164-220` | Incluida; `PosViewModel.Pagos.cs:212-215`. |

**Límite del catálogo:** el código no tiene tipos propios `GeminiNoDisponibleException` dentro de `Excepciones.cs` (se lanza en `Supermercado.Logica/TelegramClientes.cs:73,77,209,292`). El traductor solo preserva las once clases de la tabla; excepciones no listadas se registran y reciben el mensaje genérico. La GUI no siempre usa traductor: `RegistroUsuarioViewModel.cs:182` cae a `ex.Message` si no se resuelve.

### 7.2 Prueba OCP: añadir subtipos

| Familia | Archivos que habría que tocar | ¿Se modifica código existente? / evaluación |
| :-- | :-- | :-- |
| Nuevo `Producto` | `Supermercado.Entidades/Productos.cs` (subtipo); `Supermercado.Datos/Contexto.cs:92-93` (alta explícita del tipo EF); `Supermercado.Logica/Productos.cs:30-90` (la fábrica `CrearProductoAsync` hoy siempre crea `ProductoUnitario`); `Supermercado.GUI/ViewModels/PosViewModel.cs:439-441`, `Carrito.cs:135`, `ServiciosGui.cs:344` y reportes si necesita unidades/presentación particular. | **Sí.** Base y despacho del subtotal son extensibles, pero registro EF y creación/UI tienen listas o comprobaciones concretas. Hay que extender archivos existentes; no cumple la consigna estricta de “sin modificar clases existentes”. |
| Nuevo `Pago` | `Supermercado.Entidades/Ventas.cs` (subtipo); `Supermercado.Datos/Contexto.cs:95-97`; `Supermercado.GUI/ViewModels/PosViewModel.Pagos.cs:148-166` y `PosViewModel.cs:70-93` (construcción por `switch`); posiblemente `PosViewModel.cs:187-189,312-314` y `Views/PosView.axaml` para campos/selector. | **Sí.** `Venta.AgregarPago` delega en `Validar`, pero la GUI y el descubrimiento explícito EF deben editarse. Es el ejemplo más débil de OCP integral. |
| Nuevo `Impuesto` | `Supermercado.Entidades/Finanzas.cs` (subtipo); `Supermercado.Datos/Contexto.cs:99-100`; `Supermercado.Datos/Semillas.cs:55-57` solo si debe quedar disponible por defecto. Revisar cálculo agregado/UI si la nueva tarifa no es IVA estándar (`PosViewModel.cs:501-505`, `ServiciosGui.cs:290`). | **Sí en el modelo EF** por alta explícita del subtipo; **no necesariamente en `DetalleVenta`/ServicioFinanzas** si implementa `Calcular`. Lógica de tarifas presenta acoplamiento a rangos DIAN y puede necesitar cambio. |

Conclusión que se puede decir en el parcial: “La jerarquía abstracta permite añadir una clase derivada y aprovechar llamadas polimórficas; para que la aplicación real la descubra, persista y la cree desde la UI hay que tocar registros y fábricas concretas. Entonces OCP se cumple parcialmente en dominio, no como garantía de no modificar ninguna clase del sistema”.

### 7.3 Clases con responsabilidades concentradas en exceso

- `ServicioProductos` (`Supermercado.Logica/Productos.cs:14`): catálogo, alta/edición, impuestos, categorías, proveedores, lotes, consulta externa, auditoría e inventario. **Caso más claro de baja cohesión**.
- `ServicioVentas` (`Supermercado.Logica/Ventas.cs:18`): registrar/anular/suspender/recuperar, datos de cliente, resolución de códigos de balanza, permisos, auditoría y coordinación de inventario. Parte es coordinación esperada del caso de uso, pero es el servicio con mayor abanico de flujos.
- `PosViewModel` y archivos parciales (`Supermercado.GUI/ViewModels/PosViewModel*.cs`): estado del carrito, escaneo, cobro/pagos, comandos, caja, impresión/exportación y presentación de error. Los parciales dividen físicamente el archivo, pero conservan una sola clase/responsabilidad amplia.
- `App` (`Supermercado.GUI/App.axaml.cs:20-...`): inicializa Avalonia, compone DI, crea scope, migra/siembra, ejecuta demo, inicia worker, aplica tema y gestiona cierre. Es infraestructura de arranque con varias tareas.

### 7.4 Contradicciones entre documentación y código

- El contexto (`00`, §3) y README describen cuatro proyectos/capas técnicas; la petición académica habla de tres capas. Son niveles de agrupación distintos: explicar Entidades como dominio dentro del esquema didáctico de tres capas.
- `00`, §3 y README afirman que GUI no referencia/usa Datos. El `.csproj` de GUI no contiene referencia **directa**, pero `App.axaml.cs` importa `Supermercado.Datos` y resuelve `InicializadorBaseDatos` (tipo llegado transitivamente a través de Lógica). Hay dependencia en código y acoplamiento aunque no referencia directa declarada.
- README muestra “contratos en Entidades” en el diagrama (§ Arquitectura), pero `IVentaRepositorio` está declarado en `Supermercado.Datos/Ventas.cs:8` e `IUsuarioRepositorio` en `Supermercado.Datos/Seguridad.cs:10`; el dibujo de ubicación de contratos no coincide con el código. En cambio, `00`, §3 sí dice que Datos conserva esas dos interfaces, lo cual coincide.
- `00`, §8 dice “Prohibido `catch (Exception)` que silencie bugs propios”. Hay capturas amplias con texto genérico, por ejemplo `GUI/App.axaml.cs:44,60`, `GUI/ViewModels/PosViewModel.Pagos.cs:202,212`, y `GUI/ViewModels/MainViewModel.cs:45`; algunas registran o traducen, pero algunas solo escriben en Debug. No es cierto que todo error tenga catálogo específico.
- `00`, §8 enumera el catálogo como si cubriera errores de negocio. El código tiene `GeminiNoDisponibleException` fuera de `Entidades/Excepciones.cs` y no lo traduce expresamente; cae en mensaje genérico. Hay además usos de excepciones estándar que tampoco son clases de dominio.
- `00`, §2 y §3 dice “solo los servicios llaman `GuardarAsync` una vez al final” para el caso de uso. Se observan métodos que persisten en servicios individuales/repositorios; revisar el alcance de esa regla. Para registrar venta sí hay una llamada final (`Logica/Ventas.cs`, método `GuardarAsync` y `Datos/Contexto.cs:240`), pero no se debe presentar como universal sin matices.
- `00`, §4 dice que la GUI resuelve scopes por operación y que `App.axaml.cs` registra ViewModels; esto describe principalmente configuración/ciclo de vida, pero ciertos servicios se resuelven desde cada ViewModel de manera heterogénea y `MainViewModel` también maneja fallos. Presentarlo como regla objetivo, no como uniformidad demostrada en todos los flujos.

### 7.5 Glosario técnico fuera del temario

- **Entity Framework Core (EF Core):** biblioteca que permite consultar y guardar objetos C# usando una base de datos. SIGS la usa en `Datos` para mapear entidades a SQLite.
- **Migración:** archivo/paso versionado que cambia la estructura de la base de datos entre versiones. La inicialización actual crea el esquema desde el modelo; no equivale a una historia incremental completa.
- **TPH:** estrategia de herencia que guarda la clase base y sus subclases en una sola tabla con una columna que distingue el tipo. Evita separar cada subtipo en una tabla, aunque agrega columnas específicas de cada uno.
- **Inyección de dependencias (DI):** técnica para entregar a una clase sus colaboradores desde afuera. La composición registra servicios y luego los constructores reciben repositorios, reloj y contratos.
- **async/await:** sintaxis C# para esperar operaciones que tardan, como acceso a base de datos, sin bloquear el hilo mientras esperan. No significa que el trabajo siempre ocurra en otro hilo.
- **TimeProvider:** contrato de .NET para obtener la hora y temporizadores desde una fuente sustituible. En SIGS facilita usar un reloj fijo en pruebas y evita depender directamente del reloj real.
- **[Flags]:** atributo para que valores de un enum representen bits combinables con OR. SIGS lo usa en permisos; cada permiso se puede combinar en un rol.
- **sealed:** modificador que impide heredar de una clase. Se aplica a tipos hoja como `PagoTarjeta` para indicar que esa especialización termina ahí.
- **MVVM:** patrón de interfaz que separa la vista, el estado/comandos del ViewModel y los datos/modelo. Avalonia enlaza propiedades y comandos sin poner toda la lógica dentro de la vista.
- **Avalonia:** framework multiplataforma de interfaz de escritorio para .NET, similar en propósito a Windows Forms/WPF. SIGS dibuja sus ventanas con archivos AXAML y las ejecuta en .NET 10.
- **BCrypt:** algoritmo para guardar contraseñas como hashes deliberadamente lentos y con salt. Permite verificar una clave sin guardar la clave original.
- **BackgroundService:** clase base de .NET para ejecutar una tarea de larga duración alojada por la aplicación. SIGS la usa para escuchar actualizaciones de Telegram mientras la aplicación está abierta.
- **Telegram/Gemini:** Telegram ofrece el bot y sus mensajes; Gemini es el servicio de IA al que se envía texto para respuestas y herramientas limitadas. En SIGS son una integración externa opcional, separada de la venta local.
- **xUnit:** framework de pruebas automatizadas para .NET. Permite ejecutar métodos que verifican reglas; SIGS lo usa con pruebas de dominio, servicios y persistencia.

### Bitácora: codex

**2026-12-08**
- Se contrastaron los documentos globales contra el código para preparar la sustentación de Programación de Computadores III; se añadió la sección 7 con fichas, rutas/líneas, flujos, límites de OCP, catálogo de excepciones, clases con responsabilidades amplias, contradicciones y glosario.
- Solo se modificó `docs/01-PENDIENTES-Y-BITACORA.md`; no se editaron archivos `.cs` ni `.axaml`.
- Commit: `docs: agregar guion de sustentación SIGS`.
- Verificación: revisión de código y referencias con búsquedas de solo lectura; no se ejecutaron pruebas porque el encargo es documental y de solo lectura sobre el código.
- Siguiente paso: revisar este guion durante la sustentación y corregir las líneas si el código cambia.

**2026-12-08**
- Se rehízo la cuadrícula del Dashboard Ejecutivo con un panel adaptable: conserva columnas relativas según `TamanoWidget`, tarjetas de igual altura por fila y ancho disponible.
- Se centraron los KPI y se separaron valores, barras escaladas y etiquetas con recorte y tooltip; se mantuvieron los tokens de color existentes.
- Archivos de aplicación modificados: solo `Supermercado.GUI`; se agregó `PanelWidgetsAdaptable`. Se añadieron propiedades de presentación sin retirar `Ancho` ni `Alto`.
- Verificación: `dotnet build Supermercado.slnx --no-restore` (0 advertencias, 0 errores); `dotnet test Supermercado.slnx --no-build --no-restore` (429/429). No se abrió la app: su arranque inicializa y siembra la base local, y el repositorio no permite redirigir esa escritura a una copia temporal.
- Commit: `fix(gui): rediseñar cuadrícula y gráficos del dashboard`.
- Siguiente paso: revisar visualmente el dashboard en cuatro combinaciones de tema y tamaño cuando pueda abrirse con una base de prueba aislada.

**2026-12-08**
- Se compactó la presentación del Dashboard Ejecutivo: los KPI se ordenan arriba en columnas adaptadas al ancho, con altura objetivo de 104 px; las tarjetas de gráficos ocupan filas que se reparten el alto disponible.
- Se redujeron márgenes, relleno y separación de la barra superior y las tarjetas; las etiquetas de ejes conservan recorte y tooltip, con colores ligados a recursos dinámicos para ambos temas.
- Archivos de aplicación modificados: solo `Supermercado.GUI/Views/DashboardView.axaml` y `Supermercado.GUI/Views/PanelWidgetsAdaptable.cs`; sin cambios a lógica, datos, entidades, migraciones, base de datos ni otras pantallas.
- Verificación: `dotnet build Supermercado.slnx --no-restore` (0 advertencias, 0 errores); `dotnet test Supermercado.slnx --no-build --no-restore` (429/429).
- Siguiente paso: revisar visualmente el acomodo en 1920x1080 y 1366x768.
