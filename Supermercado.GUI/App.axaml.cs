using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Supermercado.Datos;
using Supermercado.GUI.Servicios.Impresion;
using Supermercado.GUI.Servicios.Legal;
using Supermercado.GUI.Servicios.Preferencias;
using Supermercado.GUI.Servicios.Tema;
using Supermercado.GUI.ViewModels;
using Supermercado.GUI.Views;
using Supermercado.Logica;
using Supermercado.Logica.DatosDemo;

namespace Supermercado.GUI;

public partial class App : Application
{
    public IServiceProvider? Services { get; private set; }
    private IServiceScope? _appScope;
    private IReadOnlyList<IHostedService> _serviciosHospedados = [];

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var coleccion = new ServiceCollection();
        ConfigurarServicios(coleccion);

        Services = coleccion.BuildServiceProvider();
        _appScope = Services.CreateScope();

        // Asegura esquema y semillas básicas en SQLite antes de renderizar vistas
        try
        {
            var inicializador = _appScope.ServiceProvider.GetRequiredService<InicializadorBaseDatos>();
            inicializador.CrearYSembrarAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Services.GetService<ILogger<App>>()?
                .LogError(ex, "Error crítico al inicializar la base de datos local.");
            System.Diagnostics.Debug.WriteLine($"[SIGS DB] Error al inicializar BD: {ex.Message}");
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (desktop.Args?.Contains("--demo", StringComparer.OrdinalIgnoreCase) == true)
            {
                try
                {
                    var demo = _appScope.ServiceProvider.GetRequiredService<GeneradorDatosDemo>();
                    demo.GenerarAsync().GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SIGS DEMO] Advertencia al sembrar demo: {ex.Message}");
                }
            }

            // El tema se aplica antes de crear la ventana para evitar el destello del tema por defecto.
            var preferencias = _appScope.ServiceProvider.GetRequiredService<IServicioPreferencias>();
            TemaSigs.Aplicar(preferencias.LeerTema());

            _serviciosHospedados = Services.GetServices<IHostedService>().ToArray();
            foreach (var servicio in _serviciosHospedados)
                servicio.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

            var mainVm = _appScope.ServiceProvider.GetRequiredService<MainViewModel>();
            desktop.MainWindow = new MainWindow
            {
                DataContext = mainVm,
            };
            desktop.Exit += (_, _) =>
            {
                foreach (var servicio in _serviciosHospedados.Reverse())
                    servicio.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
                _appScope?.Dispose();
                (Services as IDisposable)?.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static void ConfigurarServicios(IServiceCollection servicios)
    {
        servicios.AgregarLogica();

        // Preferencias visuales de la máquina (tema persistido) y textos legales empaquetados
        servicios.AddSingleton<IServicioPreferencias, ServicioPreferencias>();
        servicios.AddSingleton<IServicioTextosLegales, ServicioTextosLegales>();

        // Adaptador de impresión térmica ESC/POS 80mm por defecto
        servicios.AddScoped<IImpresorTicket, ImpresorTicketEscPos>();
        servicios.AddScoped<ImpresorTicketPdf>();

        // ViewModels (Operación POS, Shell y Back-Office P2)
        servicios.AddTransient(sp => new RegistroUsuarioViewModel(
            sp.GetRequiredService<IServiceScopeFactory>()));
        servicios.AddTransient(sp => new LoginViewModel(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<Supermercado.Logica.Seguridad.SesionActual>()));
        servicios.AddTransient(sp => new PosViewModel(
            sp.GetRequiredService<IServiceScopeFactory>()));
        servicios.AddTransient(sp => new InventarioViewModel(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<Supermercado.Logica.Seguridad.SesionActual>()));
        servicios.AddTransient(sp => new CajaTurnoViewModel(
            sp.GetRequiredService<IServiceScopeFactory>()));
        servicios.AddTransient(sp => new DashboardViewModel(
            sp.GetRequiredService<IServiceScopeFactory>()));
        servicios.AddTransient(sp => new PersonalRolesViewModel(
            sp.GetRequiredService<IServiceScopeFactory>()));
        servicios.AddTransient(sp => new ComprasProveedoresViewModel(
            sp.GetRequiredService<IServiceScopeFactory>()));
        servicios.AddTransient(sp => new ContabilidadDianViewModel(
            sp.GetRequiredService<IServiceScopeFactory>()));
        servicios.AddTransient<ConfiguracionViewModel>();
        servicios.AddTransient<ShellViewModel>();
        servicios.AddTransient<MainViewModel>();
    }
}