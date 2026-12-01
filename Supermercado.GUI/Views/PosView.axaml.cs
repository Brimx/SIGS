using Avalonia.Controls;
using Avalonia.Threading;
using Supermercado.GUI.ViewModels;

namespace Supermercado.GUI.Views;

public partial class PosView : UserControl
{
    private PosViewModel? _vmActual;

    public PosView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += (_, _) => EnfocarLector();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vmActual is not null)
        {
            _vmActual.SolicitarFocoEscaneo -= EnfocarLector;
            _vmActual = null;
        }

        if (DataContext is PosViewModel vm)
        {
            _vmActual = vm;
            vm.SolicitarFocoEscaneo += EnfocarLector;
        }
    }

    private void EnfocarLector()
    {
        Dispatcher.UIThread.Post(() =>
        {
            InputCodigoBarras?.Focus();
        }, DispatcherPriority.Input);
    }
}
