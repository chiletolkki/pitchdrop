using Wpf.Ui.Abstractions;

namespace PitchDrop.Desktop.Services;

/// <summary>
/// Resuelve instancias de páginas de navegación mediante el contenedor de inyección de dependencias.
/// </summary>
/// <param name="serviceProvider">Proveedor de servicios de la aplicación.</param>
public sealed class ServiceProviderPageProvider(IServiceProvider serviceProvider) : INavigationViewPageProvider
{
    /// <inheritdoc />
    public object? GetPage(Type pageType)
    {
        return serviceProvider.GetService(pageType);
    }
}
