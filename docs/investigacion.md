# Investigación del proyecto SIGS

**Alcance de esta entrega:** puntos 1 y 2, según la instrucción de avanzar en ese orden. No se ha programado ni probado el proyecto; las versiones se contrastaron en la documentación/metadatos enlazados, no ejecutando una compilación. Para compatibilidad, tomo como objetivo Avalonia 12.1 y .NET 10.

## 1. Temas y estilos de Avalonia

Avalonia separa la biblioteca base de sus temas. Los temas definen recursos, plantillas y estilos de los controles. La animación puede venir del propio sistema de Avalonia (transiciones, keyframes, composición); no asumir que un tema comunitario aporta animaciones propias salvo que lo documente. [Temas de Avalonia](https://docs.avaloniaui.net/docs/styling/themes) · [Animaciones](https://docs.avaloniaui.net/docs/graphics-animation/animations)

| Opción | Versión y compatibilidad comprobada en fuentes | Ventajas | Desventajas / cautelas | Animaciones y mantenimiento |
|---|---|---|---|---|
| **Fluent oficial** (`Avalonia.Themes.Fluent`) | **12.1.4** en NuGet; paquete requiere Avalonia ≥12.1.4 y declara compatibilidad con net10.0. Si el proyecto queda en 12.1.0–12.1.3, no fijar 12.1.4 sin actualizar Avalonia. [NuGet](https://www.nuget.org/packages/Avalonia.Themes.Fluent/12.1.4) | Incluido en el ecosistema oficial; estilo moderno inspirado en Fluent; soporte y documentación en el mismo proyecto. | Menos distintivo; SIGS necesitaría personalizar paleta, densidad y jerarquía visual. | Usa animaciones generales de Avalonia; el tema no garantiza animaciones de flujo POS. Mantenimiento activo junto con la línea Avalonia 12. [Temas](https://docs.avaloniaui.net/docs/styling/themes) |
| **FluentAvaloniaUI** | **3.1.0**, NuGet declara target net10.0 y dependencias Avalonia ≥12.1.0; coincide con el objetivo 12.1. [NuGet](https://www.nuget.org/packages/FluentAvaloniaUI/3.1.0) | Fluent con controles adicionales inspirados en WinUI; opción si se busca una interfaz más cercana a Windows Fluent. | Mayor superficie de controles/estilos que evaluar; puede imponer decisiones visuales y requiere revisar cada control necesario y sus versiones. | Basado en estilos de Avalonia; animaciones propias no verificadas como característica de paquete. Publicación 3.1.0 reciente en metadatos consultados; el repositorio aún advierte que la galería Android/iOS/browser no recibe mantenimiento, aunque SIGS es desktop. [Repositorio](https://github.com/amwx/FluentAvalonia) |
| **Material.Avalonia** | **3.21.0**, NuGet declara target net8.0, dependencia Avalonia ≥12.1.1 y compatibilidad calculada con net10.0; compatible por metadatos con Avalonia 12.1.1+. [NuGet](https://www.nuget.org/packages/Material.Avalonia/) | Paleta configurable, controles adicionales (p. ej. snackbar, tarjetas, diálogos) y demo; puede encajar para avisos de inventario/caja. | README del repositorio todavía advierte “alpha stage”; hay que tratar madurez/estabilidad con cautela pese a las publicaciones recientes. DataGrid y otros controles pueden requerir paquetes separados. [README](https://github.com/AvaloniaCommunity/Material.Avalonia) | Tiene componente `Material.Ripple`; no sustituye el sistema de animación de Avalonia. NuGet publica 3.21.0, pero el estado “alpha” indicado por el propio README exige evaluar antes de producción. |
| **Semi.Avalonia** | **12.1.0.1**, NuGet declara targets net8.0/net10.0 y dependencia Avalonia ≥12.1.0. Verificado para el objetivo. [NuGet](https://www.nuget.org/packages/Semi.Avalonia/) | Tema basado en Semi Design; ofrece recursos adicionales, y temas separados para DataGrid/TreeDataGrid. | Los temas de algunos componentes (Dock, Tabalonia y AvaloniaEdit) se distribuyen aparte y el repositorio avisa que no son open source; revisar licencia si se usan. [Repositorio](https://github.com/irihitech/Semi.Avalonia) | Animación detallada del tema no confirmada; usar el sistema de Avalonia. Publicó 12.1.0.1 el 31-07-2026 según Releases: señal reciente de actividad, no garantía de SLA. [Releases](https://github.com/irihitech/Semi.Avalonia/releases) |

**Selección inicial sugerida (inferencia para SIGS):** empezar comparando Fluent oficial y Material.Avalonia. Fluent reduce dependencias comunitarias; Material ofrece más componentes de interfaz, con la cautela de madurez declarada por el proyecto. Hacer un prototipo visual de caja, grilla de productos y alertas antes de decidir. No mezclar temas completos simultáneamente: pueden competir por las plantillas de controles. La compatibilidad indicada arriba es la publicada en NuGet; no ejecuté restore/compilación ni una prueba visual.

## 2. APIs de Avalonia que usaremos

### Data binding y MVVM

Los bindings conectan controles con propiedades/comandos del ViewModel; en Avalonia 12 los compiled bindings son predeterminados y `x:DataType` permite detectar rutas inválidas durante compilación. [Compiled bindings](https://docs.avaloniaui.net/docs/data-binding/compiled-bindings) · [MVVM](https://docs.avaloniaui.net/docs/fundamentals/the-mvvm-pattern)

Ejemplo mínimo (el ViewModel implementa `INotifyPropertyChanged`; `x:DataType` corresponde a compiled binding):

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:SIGS.ViewModels"
             x:DataType="vm:VentaViewModel">
  <StackPanel>
    <TextBox Text="{Binding CodigoProducto}" />
    <TextBlock Text="{Binding Total}" />
    <Button Content="Cobrar" Command="{Binding CobrarCommand}" />
  </StackPanel>
</UserControl>
```

El ViewModel mantiene estado y acciones de pantalla; servicios/repositorios realizan operaciones de aplicación. La vista no debe acceder directamente a PostgreSQL ni contener reglas de caja/inventario (recomendación arquitectónica para separar responsabilidades).

### Estilos

Los estilos usan selectores tipo CSS, pueden definirse en `Application.Styles` o en una vista y aplicar clases/estados. [Estilos](https://docs.avaloniaui.net/docs/styling/styles) · [Selectores](https://docs.avaloniaui.net/docs/styling/style-selectors)

```xml
<UserControl.Styles>
  <Style Selector="Button.accion">
    <Setter Property="MinHeight" Value="40" />
  </Style>
  <Style Selector="Button.accion:pointerover">
    <Setter Property="Opacity" Value="0.85" />
  </Style>
</UserControl.Styles>
<Button Classes="accion" Content="Registrar venta" />
```

Para SIGS conviene centralizar colores de estado (stock bajo, error, operación completada), tipografía y espaciado como recursos; evitar definir estilos repetidos por pantalla.

### Animaciones

Avalonia ofrece **transiciones** cuando cambia una propiedad y **keyframes** para una secuencia; también animaciones de composición controladas por código. Para una caja POS usar con moderación y sin retrasar acciones o confirmaciones. [Animaciones](https://docs.avaloniaui.net/docs/graphics-animation/animations) · [Transiciones](https://docs.avaloniaui.net/docs/graphics-animation/control-transitions)

```xml
<Style Selector="Border.aviso">
  <Setter Property="Opacity" Value="1" />
  <Setter Property="Transitions">
    <Transitions>
      <DoubleTransition Property="Opacity" Duration="0:0:0.15" />
    </Transitions>
  </Setter>
</Style>
```

### Navegación entre vistas

Patrón mínimo: una propiedad `CurrentPage` en el ViewModel raíz, un `ContentControl` y `DataTemplate` para asociar cada ViewModel a su vista. Agregar `TransitioningContentControl` si se desea transición al cambiar de pantalla. Para menú fijo de módulos, `TabControl` puede ser suficiente; navegación con pila requiere mantener historial explícitamente. [Guía de navegación](https://docs.avaloniaui.net/docs/how-to/navigation-how-to)

```xml
<Window.DataTemplates>
  <DataTemplate DataType="vm:InventarioViewModel"><views:InventarioView /></DataTemplate>
  <DataTemplate DataType="vm:CajaViewModel"><views:CajaView /></DataTemplate>
</Window.DataTemplates>
<TransitioningContentControl Content="{Binding CurrentPage}">
  <TransitioningContentControl.PageTransition>
    <CrossFade Duration="0:0:0.2" />
  </TransitioningContentControl.PageTransition>
</TransitioningContentControl>
```

```csharp
public object CurrentPage { get; private set; } = new InventarioViewModel();
public void AbrirCaja() => CurrentPage = new CajaViewModel();
```

**Pendiente para implementación:** confirmar la versión exacta de Avalonia del `.csproj` antes de fijar los paquetes temáticos; usar una sola librería de tema; validar los compiled bindings y el registro de ViewModels/servicios al crear la solución.

---

**Herramientas solicitadas:** Context7 y Firecrawl fueron solicitados para la investigación, pero no están conectados en esta sesión. Se contrastaron los datos con documentación de Avalonia, NuGet y repositorios oficiales accesibles; esta investigación no equivale a pruebas de ejecución.

## Resumen para selección visual (31-10-2026)

| Tema | Versión | Compila | DataGrid | Problemas |
|---|---|---|---|---|
| Fluent oficial | Avalonia.Themes.Fluent 12.1.4 | Sí, verificado localmente | Sí, 12.1.2 | Hex de paleta no verificado |
| Semi.Avalonia | 12.1.0.1 | Sí, verificado localmente | Sí, Semi.Avalonia.DataGrid 12.1.0.1 | Hex de paleta no verificado; temas de algunos controles se distribuyen aparte |
| FluentAvaloniaUI | 3.1.0 | Pendiente; compatible por metadatos | DataGrid oficial ≥12.1.0 | Imágenes disponibles son de versiones anteriores; README del repo puede estar desfasado |
| Material.Avalonia | 3.21.0 | Pendiente; compatible por metadatos | Material.Avalonia.DataGrid 3.21.0 | README declara etapa alpha |
| CCSWE.Avalonia.Material | 12.1.13 | Pendiente; compatible por metadatos | Sin extensión temática localizada | Soporte visual de DataGrid no verificado |
| SukiUI | 7.0.1 | Pendiente; compatible por metadatos | DataGrid oficial ≥12.0.0 | Imágenes son de release 6.0 |
| Ursa + tema Semi | 2.2.0 + 2.2.0 | Pendiente; compatible por metadatos NuGet | Sin extensión Ursa localizada | README de Ursa mantiene nota de Avalonia 11.x que contradice NuGet |
| Citrus.Avalonia | 2.1.1 | Descartado por TFM: publica netstandard2.0, aunque NuGet calcula compatibilidad con net10.0 | Sin extensión temática localizada | Experimental y antiguo; no satisface literalmente el filtro net8/net10 |
| Avalonia.Themes.Simple | 12.1.4 | Pendiente; compatible por metadatos | DataGrid oficial 12.1.2 | Issue antiguo reportó fondos ausentes al cambiar desde Fluent; vigencia no verificada |

Galería imprimible/autónoma: [catalogo/catalogo-seleccion.html](catalogo/catalogo-seleccion.html). Los candidatos solo se compararon por metadatos estables de NuGet; no se compilaron en esta etapa. Estado: 2 compilados y verificados, 6 compatibles por versión pendientes de compilar y 1 descartado. Citrus existe con dependencia que permite Avalonia 12, así que no se sustituyó; se descarta únicamente por TFM.

## 3. PostgreSQL, Supabase y concurrencia

### Topología y respaldo en un solo sentido

**Propuesta para SIGS (inferencia):** PostgreSQL en un servidor del supermercado es la única base de escritura para todas las cajas por LAN. Avalonia conecta a ese servidor; ninguna caja escribe directamente en Supabase. Las cajas comparten existencias y siguen operando si cae Internet, mientras el servidor local esté disponible.

Para enviar una copia a Supabase, usar una **tabla outbox** en la misma transacción que registra venta, inventario y movimientos. Un servicio trabajador local lee eventos pendientes y los envía por HTTPS a la API REST de Supabase o por Npgsql/TLS. Marca cada evento enviado solo después de confirmar el destino; reintenta fallos con espera creciente. UUID/idempotency key única y upsert hacen seguros los reenvíos. Protege credenciales en el servicio del servidor, nunca en el cliente Avalonia. Supabase genera la API REST desde el esquema PostgreSQL: [Data REST API](https://supabase.com/docs/guides/api); modos de conexión, TLS y pooler: [conexión PostgreSQL](https://supabase.com/docs/guides/database/connecting-to-postgres).

La copia es **asíncrona**: tiene retraso y puede perder eventos aún no sincronizados si falla el servidor local; no sustituye backups recuperables. Mantén copias independientes rotadas y prueba restaurarlas. `pg_dump` es respaldo lógico; recuperación a un instante requiere respaldo base y archivado WAL, con más operación/almacenamiento: [respaldo PostgreSQL](https://www.postgresql.org/docs/18/backup.html) · [PITR/WAL](https://www.postgresql.org/docs/18/continuous-archiving.html).

Alternativas: lotes periódicos (más simples, con más retraso) o replicación lógica nativa (más compleja; slots retienen WAL y exigen supervisión). Supabase documenta replicar desde Supabase hacia una base externa, pero que el proyecto administrado pueda recibir la base local como suscriptor está **no verificado**. [Replicación](https://supabase.com/docs/guides/database/replication) · [ejemplo Supabase → PostgreSQL externo](https://supabase.com/docs/guides/database/postgres/setup-replication-external).

**Plan Free consultado (cambia con el tiempo):** dos proyectos activos; 500 MB de base por proyecto; 1 GB de almacenamiento; 5 GB de egreso cacheado + 5 GB no cacheado; 50.000 usuarios activos mensuales; recursos compartidos (500 MB RAM). Los proyectos con poca actividad se pausan tras una semana. Las cuotas de egreso se agregan por organización. No depender de que Free esté siempre activo para operar caja; validar límites/precios antes de producción. [Precios](https://supabase.com/pricing) · [cuotas](https://supabase.com/docs/guides/platform/billing-on-supabase) · [pausa por inactividad](https://supabase.com/kb/faqs/platform/free-project-pausing).

### Evitar y resolver deadlocks

PostgreSQL detecta el deadlock y aborta una transacción (SQLSTATE `40P01`); no se debe asumir cuál. La defensa principal es que todos los flujos tomen bloqueos en el mismo orden. [Bloqueos y deadlocks](https://www.postgresql.org/docs/18/explicit-locking.html).

Orden propuesto: **fila de caja si aplica → filas de inventario ordenadas por (producto_id, ubicación_id) → detalles/movimientos**.

- **Dos cajas venden el mismo producto:** ambas usan `SELECT ... FOR UPDATE` en la fila de existencias, comprueban y descuentan dentro de una transacción. La segunda espera y lee el valor actualizado. Para carritos de varios productos, bloquear por `producto_id` ascendente evita A→B contra B→A. Añadir `CHECK (existencia >= 0)`.
- **Venta contra traslado bodega-estante:** ambos bloquean existencias según el mismo orden `(producto_id, ubicación_id)`. El traslado bloquea origen y destino antes de descontar/sumar y registra ambos movimientos atómicamente.
- **Cierre contra ventas en curso:** cada venta primero bloquea la fila abierta de caja con `SELECT ... FOR SHARE`, luego inventario. El cierre bloquea esa fila con `FOR UPDATE` antes de sumar y cerrar. Espera ventas iniciadas; las nuevas ya no obtienen una caja abierta. Toda ruta respeta caja antes de inventario.

Transacciones cortas: nunca esperar al cajero, imprimir ni llamar APIs dentro del bloqueo. `SET LOCAL lock_timeout = '2s'` acota cada espera; al vencer, PostgreSQL cancela la sentencia (SQLSTATE `55P03`). Mostrar ocupado o reintentar brevemente con límite. No confundir con `deadlock_timeout`, que controla cuándo se revisa si existe deadlock. [lock_timeout](https://www.postgresql.org/docs/18/runtime-config-client.html).

**Aislamiento:** `READ COMMITTED` (predeterminado) suele bastar con bloqueos explícitos, actualizaciones atómicas y restricciones. `REPEATABLE READ` da una instantánea estable, pero una escritura concurrente puede abortar. `SERIALIZABLE` ayuda con invariantes de varias filas a costa de más abortos; reintentar la transacción completa ante `40001`. Ningún nivel reemplaza el orden fijo. [Aislamiento y reintentos](https://www.postgresql.org/docs/18/mvcc.html).

Ejemplo mínimo Npgsql. En producción, guardar venta/detalle y una clave única de solicitud en esta misma transacción. Reintenta deadlock/serialización, no errores de negocio; una conexión perdida durante COMMIT puede dejar resultado ambiguo, por eso se necesita idempotencia.

```csharp
using System.Data;
using Npgsql;

static async Task DescontarAsync(
    NpgsqlDataSource db, int productoId, int cantidad, CancellationToken ct)
{
    for (var intento = 1; ; intento++)
    {
        try
        {
            await using var cn = await db.OpenConnectionAsync(ct);
            await using var tx =
                await cn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            await using (var timeout = new NpgsqlCommand(
                "SELECT set_config('lock_timeout', '2s', true)", cn, tx))
                await timeout.ExecuteNonQueryAsync(ct);

            await using var leer = new NpgsqlCommand("""
                SELECT existencia FROM inventario
                WHERE producto_id = @id FOR UPDATE
                """, cn, tx);
            leer.Parameters.AddWithValue("id", productoId);
            var valor = await leer.ExecuteScalarAsync(ct);
            if (valor is null) throw new InvalidOperationException("Producto inexistente");
            if (Convert.ToInt32(valor) < cantidad)
                throw new InvalidOperationException("Stock insuficiente");

            await using var actualizar = new NpgsqlCommand("""
                UPDATE inventario SET existencia = existencia - @cantidad
                WHERE producto_id = @id AND existencia >= @cantidad
                """, cn, tx);
            actualizar.Parameters.AddWithValue("cantidad", cantidad);
            actualizar.Parameters.AddWithValue("id", productoId);
            if (await actualizar.ExecuteNonQueryAsync(ct) != 1)
                throw new InvalidOperationException("Stock cambió");

            await tx.CommitAsync(ct);
            return;
        }
        catch (PostgresException ex) when (
            intento < 4 &&
            (ex.SqlState == PostgresErrorCodes.DeadlockDetected ||
             ex.SqlState == PostgresErrorCodes.SerializationFailure))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(
                40 * intento + Random.Shared.Next(10, 80)), ct);
        }
    }
}
```

Npgsql expone el SQLSTATE en `PostgresException`: `40P01` deadlock, `40001` fallo de serialización. Reintentar la transacción completa con límite/espera aleatoria. [Códigos Npgsql](https://www.npgsql.org/doc/api/Npgsql.PostgresErrorCodes.html) · [transacciones Npgsql](https://www.npgsql.org/doc/basic-usage.html).

### Caída del servidor local

Si cae PostgreSQL local, las cajas pierden el punto común de lectura/escritura. No promover Supabase automáticamente: dos bases podrían aceptar ventas divergentes. Opciones: UPS y reinicio/reemplazo; servidor de repuesto con standby local y promoción probada; modo desconectado con ventas UUID por caja y conciliación posterior (riesgo de sobreventa/conflictos); restaurar backup/PITR. Una réplica asíncrona puede perder cambios recientes. Definir RPO/RTO y probar el procedimiento. [Standby](https://www.postgresql.org/docs/18/warm-standby.html) · [PITR](https://www.postgresql.org/docs/18/continuous-archiving.html). Costo y pérdida tolerable: **suposición pendiente**.

## 2B. APIs externas candidatas para SIGS

La necesidad indicada es una **estimación/suposición**: no se verificaron obligaciones tributarias, pagos contratados ni modelos de periféricos.

| Candidata | Uso en SIGS | Necesidad estimada |
|---|---|---|
| **Correo transaccional — SendGrid Web API** | Enviar comprobantes, restablecimientos o alertas; HTTPS y API key. [Mail Send](https://www.twilio.com/docs/sendgrid/api-reference/mail-send/mail-send) | Baja/condicional si SIGS debe enviar comprobantes/avisos. **Suposición**; proveedor/costo sin elegir. |
| **Facturación electrónica — DIAN gratuita, software propio o proveedor autorizado** | Generar y transmitir facturas/notas. DIAN ofrece esas modalidades y publica proveedores habilitados. [Modos DIAN](https://micrositios.dian.gov.co/sistema-de-facturacion-electronica/requerimientos-para-ser-facturador-electronico/) · [proveedores autorizados](https://micrositios.dian.gov.co/sistema-de-facturacion-electronica/proveedores-tecnologicos/) | Alta si la empresa está obligada; aplicabilidad exacta **no verificada**. Confirmar API, soporte y costo del proveedor elegido. |
| **Pagos — Wompi API** | Iniciar/consultar cobros digitales; opción para pagos web o domicilios. [Inicio rápido](https://docs.wompi.co/docs/colombia/inicio-rapido/) | Opcional si caja solo registra efectivo/datáfono externo; útil si SIGS inicia o concilia pagos electrónicos. **Suposición**; contrato/métodos no verificados. |
| **Lector — USB HID/Keyboard Wedge (p. ej. Zebra)** | Introducir el código como pulsaciones en el campo de producto. [Interfaz Zebra Keyboard Wedge](https://docs.zebra.com/us/en/scanners/general/sm72-ig/c-sm72-getting-started/c-sp72-host-interfaces.html) | Conveniente si el inventario usa códigos de barras; normalmente no requiere API web. Probar modelo, caracteres y Enter. **Suposición**; hardware no verificado. |
| **Impresora térmica — ESC/POS (p. ej. Epson TM)** | Imprimir recibos/cierres localmente con comandos o controlador del modelo. [Referencia Epson ESC/POS](https://download4.epson.biz/sec_pubs/pos/reference_en/escpos/) | Alta si se exige recibo físico; podría omitirse con comprobante electrónico. No es API cloud; interfaz/modelo no verificados. |
| **Supabase Postgres / Data REST API** | Copiar eventos/catálogos en un sentido desde PostgreSQL local y consultar copia remota. [REST API](https://supabase.com/docs/guides/api) | Requerida por el contexto como destino de respaldo, no para vender localmente; considerar retraso, límites Free y restauración. |

**Pendiente de confirmar:** datáfono bancario, PSE, WhatsApp/SMS, básculas, cajón monedero y software contable. Existencia de API, compatibilidad, tarifas y aplicabilidad legal: **no verificado**. DIAN ofrece facturación gratuita; software propio/proveedor debe completar pruebas de habilitación (fuente: [DIAN, modos y pruebas](https://micrositios.dian.gov.co/sistema-de-facturacion-electronica/requerimientos-para-ser-facturador-electronico/)).