using Avalonia;
using Avalonia.Controls;
using Supermercado.GUI.ViewModels;

namespace Supermercado.GUI.Views;

/// <summary>Prioriza los KPI y distribuye los gráficos en el alto disponible.</summary>
public sealed class PanelWidgetsAdaptable : Panel
{
    private const double Espacio = 8;
    private const double AltoKpi = 104;
    private const double AltoGrafico = 220;
    private const double AnchoKpiMinimo = 176;
    private const double AnchoGraficoMinimo = 250;

    private readonly List<(Control Tarjeta, bool EsKpi, int Fila, int Columna)> _posiciones = [];
    private int _columnasKpi;
    private int _columnasGrafico;
    private int _filasGrafico;
    private double _altoKpiReal;

    protected override Size MeasureOverride(Size availableSize)
    {
        var ancho = double.IsFinite(availableSize.Width) ? availableSize.Width : 960;
        var alto = double.IsFinite(availableSize.Height) ? availableSize.Height : 640;
        var kpis = Children.Where(EsKpi).ToList();
        var graficos = Children.Where(c => !EsKpi(c)).ToList();
        _columnasKpi = Math.Max(1, Math.Min(kpis.Count, (int)Math.Floor((ancho + Espacio) / (AnchoKpiMinimo + Espacio))));
        _columnasGrafico = Math.Max(1, (int)Math.Floor((ancho + Espacio) / (AnchoGraficoMinimo + Espacio)));
        _filasGrafico = (int)Math.Ceiling(graficos.Count / (double)_columnasGrafico);
        _altoKpiReal = kpis.Count == 0 ? 0 : Math.Min(AltoKpi, Math.Max(76, (alto - Espacio * 2) * .19));
        // Keep chart cards compact instead of stretching them to fill the window.
        var altoGrafico = graficos.Count == 0 ? 0 : AltoGrafico;
        _posiciones.Clear();

        var anchoKpi = (ancho - Espacio * (_columnasKpi - 1)) / _columnasKpi;
        for (var i = 0; i < kpis.Count; i++)
        {
            var fila = i / _columnasKpi;
            var columna = i % _columnasKpi;
            _posiciones.Add((kpis[i], true, fila, columna));
            kpis[i].Measure(new Size(anchoKpi, _altoKpiReal));
        }

        var filasKpi = kpis.Count == 0 ? 0 : (int)Math.Ceiling(kpis.Count / (double)_columnasKpi);
        var anchoGrafico = (ancho - Espacio * (_columnasGrafico - 1)) / _columnasGrafico;
        for (var i = 0; i < graficos.Count; i++)
        {
            var fila = i / _columnasGrafico;
            var columna = i % _columnasGrafico;
            _posiciones.Add((graficos[i], false, fila, columna));
            graficos[i].Measure(new Size(anchoGrafico, altoGrafico));
        }

        var total = filasKpi * _altoKpiReal + Math.Max(0, filasKpi - 1) * Espacio;
        if (graficos.Count > 0)
            total += Espacio + _filasGrafico * altoGrafico + Math.Max(0, _filasGrafico - 1) * Espacio;
        return new Size(ancho, total);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var kpis = Children.Where(EsKpi).ToList();
        var filasKpi = kpis.Count == 0 ? 0 : (int)Math.Ceiling(kpis.Count / (double)_columnasKpi);
        var anchoKpi = (finalSize.Width - Espacio * (_columnasKpi - 1)) / _columnasKpi;
        var anchoGrafico = (finalSize.Width - Espacio * (_columnasGrafico - 1)) / _columnasGrafico;
        var altoGrafico = _posiciones.Any(posicion => !posicion.EsKpi) ? AltoGrafico : 0;

        foreach (var (tarjeta, esKpi, fila, columna) in _posiciones)
        {
            var x = columna * ((esKpi ? anchoKpi : anchoGrafico) + Espacio);
            var y = esKpi
                ? fila * (_altoKpiReal + Espacio)
                : filasKpi * (_altoKpiReal + Espacio) + Espacio + fila * (altoGrafico + Espacio);
            tarjeta.Arrange(new Rect(x, y, esKpi ? anchoKpi : anchoGrafico, esKpi ? _altoKpiReal : altoGrafico));
        }

        return finalSize;
    }

    private static bool EsKpi(Control control) =>
        control.DataContext is WidgetCardViewModel tarjeta && tarjeta.Filas.Count == 0;
}
