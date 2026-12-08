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
