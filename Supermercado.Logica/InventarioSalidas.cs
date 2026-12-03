using Supermercado.Entidades.Inventario;
using Supermercado.Entidades.Productos;
using Supermercado.Entidades.Ventas;
using Supermercado.Entidades.Excepciones;

namespace Supermercado.Logica.Inventario
{
public record AlertaStockMinimo(Producto Producto, int CantidadEnEstante);

public static class PlanDeSalida
{
    public static List<(T Fila, int Tomar)> Repartir<T>(
        List<T> filas,
        int cantidad) where T : StockLote
    {
        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad));

        var disponible = filas.Sum(f => f.Cantidad);

        if (disponible < cantidad)
            throw new StockInsuficienteException(
                $"se pidieron {cantidad} y hay {disponible}");

        var plan = new List<(T Fila, int Tomar)>();
        var pendiente = cantidad;

        foreach (var fila in filas)
        {
            var tomar = Math.Min(pendiente, fila.Cantidad);
            if (tomar > 0)
                plan.Add((fila, tomar));
            pendiente -= tomar;
        }

        return plan;
    }
}

public abstract class EstrategiaSalida
{
    public abstract IEnumerable<T> Ordenar<T>(IEnumerable<T> stocks, DateOnly hoy)
        where T : StockLote;
}

public class SalidaFefo : EstrategiaSalida
{
    public override IEnumerable<T> Ordenar<T>(IEnumerable<T> stocks, DateOnly hoy)
    {
        // Descarta lotes vencidos y ordena del vencimiento más próximo al más lejano.
        var vigentes = stocks.Where(s => !s.Lote.EstaVencido(hoy));
        return vigentes
            .OrderBy(s => s.Lote.FechaVencimiento)
            .ThenBy(s => s.LoteId);
    }
}
}
