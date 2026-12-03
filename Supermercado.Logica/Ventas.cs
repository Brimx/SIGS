using System.Text.Json;
using Supermercado.Entidades.Clientes;
using Supermercado.Entidades.Configuracion;
using Supermercado.Datos.Repositorios;
using Supermercado.Entidades.Contratos;
using Supermercado.Entidades.Excepciones;
using Supermercado.Entidades.Personal;
using Supermercado.Entidades.Productos;
using Supermercado.Entidades.Seguridad;
using Supermercado.Entidades.Ventas;
using Supermercado.Logica.Comunes;
using Supermercado.Logica.Inventario;
using Supermercado.Logica.Productos;
using Supermercado.Logica.Seguridad;

namespace Supermercado.Logica.Ventas
{
public class ServicioVentas
{
    private readonly ProductoRepositorio _productos;
    private readonly IVentaRepositorio _ventas;
    private readonly TurnoCajaRepositorio _turnos;
    private readonly ServicioInventario _inventario;
    private readonly ClienteRepositorio _clientes;
    private readonly ServicioParametros _parametros;
    private readonly ServicioAuditoria _auditoria;
    private readonly SesionActual _sesion;
    private readonly TimeProvider _reloj;
    private readonly VentaEnEsperaRepositorio? _ventasEnEspera;

    public ServicioVentas(
        ProductoRepositorio productos,
        IVentaRepositorio ventas,
        TurnoCajaRepositorio turnos,
        ServicioInventario inventario,
        ClienteRepositorio clientes,
        ServicioParametros parametros,
        ServicioAuditoria auditoria,
        SesionActual sesion,
        TimeProvider reloj,
        VentaEnEsperaRepositorio? ventasEnEspera = null)
    {
        _productos = productos;
        _ventas = ventas;
        _turnos = turnos;
        _inventario = inventario;
        _clientes = clientes;
        _parametros = parametros;
        _auditoria = auditoria;
        _sesion = sesion;
        _reloj = reloj;
        _ventasEnEspera = ventasEnEspera;
    }

    public virtual async Task<Venta> RegistrarVentaAsync(SolicitudVenta solicitud)
    {
        _sesion.Exigir(Permiso.Vender);

        if (!string.IsNullOrWhiteSpace(solicitud.ClaveIdempotencia))
        {
            var existente = await _ventas
                .ObtenerPorClaveIdempotenciaAsync(solicitud.ClaveIdempotencia.Trim());
            if (existente != null)
                return existente;
        }

        TurnoCaja? turno;
        if (solicitud.CajaId.HasValue)
            turno = await _turnos.ObtenerAbiertoPorCajaAsync(solicitud.CajaId.Value);
        else
            turno = await _turnos.ObtenerAbiertoPorEmpleadoAsync(_sesion.EmpleadoId);

        if (turno == null)
            throw new TurnoInvalidoException("Abre un turno primero.");

        var venta = new Venta
        {
            Fecha = _reloj.AhoraUtc(),
            TurnoCajaId = turno.Id,
            ClaveIdempotencia = string.IsNullOrWhiteSpace(solicitud.ClaveIdempotencia)
                ? null
                : solicitud.ClaveIdempotencia.Trim()
        };

        foreach (var linea in solicitud.Lineas)
        {
            var resultado = await BuscarYResolverCantidadAsync(linea);
            venta.AgregarProducto(resultado.Producto, resultado.Cantidad);
        }

        // Si el negocio no es responsable de IVA, se deja en 0 en cada línea.
        var responsableIva = await _parametros.ObtenerBoolAsync(
            ClavesParametro.ResponsableIva, porDefecto: true);
        if (!responsableIva)
        {
            foreach (var detalle in venta.Detalles)
            {
                detalle.Iva = 0;
                detalle.PuntosBasicosIva = 0;
            }
        }

        var cliente = await BuscarClienteAsync(solicitud);
        if (cliente != null)
            venta.ClienteId = cliente.Id;

        // Ley 1581 / Habeas Data: sin autorización se factura a Consumidor Final.
        if (cliente != null && cliente.AutorizaTratamientoDatos)
        {
            venta.DocumentoAdquirente = cliente.Documento;
            venta.NombreAdquirente = cliente.NombreCompleto;
        }
        else
        {
            venta.DocumentoAdquirente = Venta.DocumentoConsumidorFinal;
            venta.NombreAdquirente = Venta.NombreConsumidorFinal;
        }

        foreach (var pago in solicitud.Pagos)
            venta.AgregarPago(pago);

        venta.Cerrar();

        await _ventas.AgregarAsync(venta);

        foreach (var detalle in venta.Detalles)
            await _inventario.DescontarVentaAsync(
                detalle.ProductoId, detalle.Cantidad, venta);

        await GuardarAsync();
        return venta;
    }

    public virtual Task AnularVentaAsync(int ventaId, string motivo)
    {
        return AnularVentaAsync(ventaId, motivo, null);
    }

    public virtual async Task AnularVentaAsync(int ventaId, string motivo, string? origen)
    {
        _sesion.Exigir(Permiso.AnularVenta);
        await EjecutarAnulacionAsync(ventaId, motivo, origen);
    }

    public virtual async Task AnularVentaConSupervisorAsync(
        int ventaId,
        string motivo,
        Empleado supervisor)
    {
        if (supervisor == null || !supervisor.Activo
            || supervisor.Rol == null || !supervisor.Rol.Tiene(Permiso.AnularVenta))
            throw new AccesoDenegadoException(Permiso.AnularVenta);

        await EjecutarAnulacionAsync(
            ventaId,
            motivo,
            $"Supervisor {supervisor.NombreCompleto} (ID {supervisor.Id})");
    }

    private async Task EjecutarAnulacionAsync(int ventaId, string motivo, string? origen)
    {
        var venta = await _ventas.ObtenerPorIdAsync(ventaId);
        if (venta == null)
            throw new VentaInvalidaException("La venta no existe.");

        if (venta.Estado == EstadoVenta.Anulada)
            throw new VentaInvalidaException("La venta ya está anulada.");

        venta.Anular(motivo);
        await _inventario.ReintegrarVentaAsync(ventaId);
        _ventas.Actualizar(venta);

        var detalleAuditoria = string.IsNullOrWhiteSpace(origen)
            ? motivo
            : $"Origen: {origen} | Motivo: {motivo}";

        await _auditoria.RegistrarAsync(
            AccionAuditoria.VentaAnulada,
            nameof(Venta),
            ventaId,
            detalleAuditoria);

        await GuardarAsync();
    }

    private async Task<Cliente?> BuscarClienteAsync(SolicitudVenta solicitud)
    {
        if (solicitud.ClienteId == null)
            return null;

        var cliente = await _clientes.ObtenerPorIdAsync(solicitud.ClienteId.Value);
        if (cliente == null)
            throw new VentaInvalidaException("El cliente no existe.");

        if (!cliente.Activo)
            throw new VentaInvalidaException($"{cliente.NombreCompleto} está inactivo.");

        return cliente;
    }

    private async Task<(Producto Producto, int Cantidad)> BuscarYResolverCantidadAsync(
        LineaVenta linea)
    {
        var balanza = ParserCodigoBalanza.Parsear(linea.CodigoBarras);
        var producto = await _productos
            .ObtenerPorCodigoBarrasAsync(linea.CodigoBarras);

        if (producto == null && balanza.EsCodigoBalanza)
        {
            // Intentar buscar por PLU directo (ej: 20890) o sin ceros iniciales.
            producto = await _productos.ObtenerPorCodigoBarrasAsync(balanza.Plu);
            if (producto == null)
                producto = await _productos.ObtenerPorCodigoBarrasAsync(balanza.Plu.TrimStart('0'));
        }

        if (producto == null)
            throw new VentaInvalidaException($"No existe el código {linea.CodigoBarras}.");

        if (!producto.Activo)
            throw new VentaInvalidaException($"{producto.Nombre} no está activo.");

        var cantidad = linea.Cantidad;
        if (producto is ProductoPesado && balanza.EsCodigoBalanza && balanza.Gramos > 0 && cantidad <= 1)
        {
            cantidad = balanza.Gramos;
        }

        return (producto, cantidad);
    }

    // --- Ventas en Espera ---

    public virtual async Task<VentaEnEspera> SuspenderVentaAsync(
        int cajaId,
        IReadOnlyList<LineaVenta> lineas,
        int? clienteId,
        string identificadorCliente,
        long totalEstimado,
        string? nota = null)
    {
        _sesion.Exigir(Permiso.Vender);

        if (_ventasEnEspera == null)
            throw new InvalidOperationException("Repositorio de ventas en espera no configurado.");

        if (lineas == null || lineas.Count == 0)
            throw new ValidacionException("No se puede suspender una venta sin productos.");

        var ventaEnEspera = new VentaEnEspera
        {
            CajaId = cajaId,
            EmpleadoId = _sesion.EmpleadoId,
            FechaCreacion = _reloj.AhoraUtc(),
            IdentificadorCliente = string.IsNullOrWhiteSpace(identificadorCliente)
                ? $"Ticket-{_reloj.AhoraUtc():HH:mm:ss}"
                : identificadorCliente.Trim(),
            ClienteId = clienteId,
            LineasJson = JsonSerializer.Serialize(lineas),
            TotalEstimado = totalEstimado,
            Nota = nota?.Trim(),
            Recuperada = false
        };

        await _ventasEnEspera.AgregarAsync(ventaEnEspera);
        await _auditoria.RegistrarAsync(
            AccionAuditoria.VentaSuspendida,
            nameof(VentaEnEspera),
            ventaEnEspera.Id,
            $"Venta suspendida en caja {cajaId}. Items: {lineas.Count}, Total: ${totalEstimado:N0}");
        await GuardarAsync();

        return ventaEnEspera;
    }

    public virtual async Task<IReadOnlyList<ItemVentaEnEspera>> ObtenerVentasEnEsperaAsync(int cajaId)
    {
        _sesion.Exigir(Permiso.Vender);

        if (_ventasEnEspera == null)
            return new List<ItemVentaEnEspera>();

        var lista = await _ventasEnEspera.ObtenerTodosAsync();
        var resultado = new List<ItemVentaEnEspera>();

        foreach (var v in lista.Where(x => x.CajaId == cajaId && !x.Recuperada)
                               .OrderByDescending(x => x.FechaCreacion))
        {
            var lineas = DeserializarLineas(v.LineasJson);
            var totalItems = lineas.Sum(l => l.Cantidad);
            resultado.Add(new ItemVentaEnEspera(
                v.Id,
                v.FechaCreacion,
                v.IdentificadorCliente,
                totalItems,
                v.TotalEstimado,
                v.Nota));
        }

        return resultado;
    }

    public virtual async Task<(VentaEnEspera Venta, IReadOnlyList<LineaVenta> Lineas)> RecuperarVentaAsync(int id)
    {
        _sesion.Exigir(Permiso.Vender);

        if (_ventasEnEspera == null)
            throw new InvalidOperationException("Repositorio de ventas en espera no configurado.");

        var venta = await _ventasEnEspera.ObtenerPorIdAsync(id);
        if (venta == null)
            throw new ValidacionException("La venta en espera no existe.");

        if (venta.Recuperada)
            throw new ValidacionException("La venta en espera ya fue recuperada o cancelada.");

        venta.Recuperada = true;
        _ventasEnEspera.Actualizar(venta);
        await GuardarAsync();

        var lineas = DeserializarLineas(venta.LineasJson);
        return (venta, lineas);
    }

    public virtual async Task CancelarVentaEnEsperaAsync(int id)
    {
        _sesion.Exigir(Permiso.Vender);

        if (_ventasEnEspera == null)
            return;

        var venta = await _ventasEnEspera.ObtenerPorIdAsync(id);
        if (venta == null)
            throw new ValidacionException("La venta en espera no existe.");

        venta.Recuperada = true;
        _ventasEnEspera.Actualizar(venta);
        await GuardarAsync();
    }

    public virtual async Task<IReadOnlyList<Venta>> ObtenerVentasCompletadasPorRangoAsync(
        DateTime desde,
        DateTime hasta)
    {
        _sesion.Exigir(Permiso.VerFinanzas);
        var lista = await _ventas.ObtenerPorRangoAsync(desde, hasta);
        return lista
            .Where(v => v.Estado == EstadoVenta.Completada)
            .ToList();
    }

    private Task<int> GuardarAsync()
    {
        if (_ventas != null)
            return _ventas.GuardarAsync();

        return _ventasEnEspera!.GuardarAsync();
    }

    private static IReadOnlyList<LineaVenta> DeserializarLineas(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new List<LineaVenta>();

        try
        {
            var lineas = JsonSerializer.Deserialize<List<LineaVenta>>(json);
            return lineas ?? new List<LineaVenta>();
        }
        catch
        {
            return new List<LineaVenta>();
        }
    }
}

public record ItemVentaEnEspera(
    int Id,
    DateTime FechaCreacion,
    string IdentificadorCliente,
    int TotalItems,
    long TotalEstimado,
    string? Nota);

public record LineaVenta(string CodigoBarras, int Cantidad);

public record SolicitudVenta(
    IReadOnlyList<LineaVenta> Lineas,
    IReadOnlyList<Pago> Pagos,
    int? ClienteId = null,
    string? ClaveIdempotencia = null,
    int? CajaId = null);
}
