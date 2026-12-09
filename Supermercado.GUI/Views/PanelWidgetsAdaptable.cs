using Avalonia;
using Avalonia.Controls;
using System.ComponentModel;
using Supermercado.GUI.ViewModels;

namespace Supermercado.GUI.Views;

/// <summary>Acomoda tarjetas en filas uniformes y adapta sus columnas al ancho disponible.</summary>
public sealed class PanelWidgetsAdaptable : Panel
{
    private const double AnchoColumnaMinimo = 240;
    private const double AltoFila = 300;
    private const double Espacio = 16;
    private const double AnchoRespaldo = 960;

    private readonly List<(Control Tarjeta, int Fila, int Columna, int Columnas)> _posiciones = [];
    private readonly Dictionary<INotifyPropertyChanged, PropertyChangedEventHandler> _suscripciones = [];
    private int _columnas;

    protected override Size MeasureOverride(Size availableSize)
    {
        var ancho = double.IsFinite(availableSize.Width) ? availableSize.Width : AnchoRespaldo;
        _columnas = Math.Max(1, (int)Math.Floor((ancho + Espacio) / (AnchoColumnaMinimo + Espacio)));
        var anchoColumna = Math.Max(0, (ancho - Espacio * (_columnas - 1)) / _columnas);
        ActualizarSuscripciones();

        _posiciones.Clear();
        var fila = 0;
        var columna = 0;

        foreach (var tarjeta in Children)
        {
            var columnasSolicitadas = (tarjeta.DataContext as WidgetCardViewModel)?.ColumnasPresentacion ?? 2;
            var columnas = Math.Clamp(columnasSolicitadas, 1, _columnas);

            if (columna + columnas > _columnas)
            {
                fila++;
                columna = 0;
            }

            _posiciones.Add((tarjeta, fila, columna, columnas));
            var anchoTarjeta = anchoColumna * columnas + Espacio * (columnas - 1);
            tarjeta.Measure(new Size(anchoTarjeta, AltoFila));
            columna += columnas;

            if (columna == _columnas)
            {
                fila++;
                columna = 0;
            }
        }

        var filas = _posiciones.Count == 0 ? 0 : _posiciones.Max(p => p.Fila) + 1;
        return new Size(ancho, Math.Max(0, filas * AltoFila + Math.Max(0, filas - 1) * Espacio));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var anchoColumna = Math.Max(0, (finalSize.Width - Espacio * (_columnas - 1)) / _columnas);

        foreach (var (tarjeta, fila, columna, columnas) in _posiciones)
        {
            var x = columna * (anchoColumna + Espacio);
            var y = fila * (AltoFila + Espacio);
            var anchoTarjeta = anchoColumna * columnas + Espacio * (columnas - 1);
            tarjeta.Arrange(new Rect(x, y, anchoTarjeta, AltoFila));
        }

        return finalSize;
    }

    private void ActualizarSuscripciones()
    {
        var modelos = Children
            .Select(c => c.DataContext as INotifyPropertyChanged)
            .Where(m => m is not null)
            .Cast<INotifyPropertyChanged>()
            .ToHashSet();

        foreach (var modelo in _suscripciones.Keys.Except(modelos).ToList())
        {
            modelo.PropertyChanged -= _suscripciones[modelo];
            _suscripciones.Remove(modelo);
        }

        foreach (var modelo in modelos.Except(_suscripciones.Keys))
        {
            PropertyChangedEventHandler manejador = (_, _) => InvalidateMeasure();
            modelo.PropertyChanged += manejador;
            _suscripciones.Add(modelo, manejador);
        }
    }
}
