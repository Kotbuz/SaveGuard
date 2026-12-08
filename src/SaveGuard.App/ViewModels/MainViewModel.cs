using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// ViewModel главного окна.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ILogger<MainViewModel> _logger;

    [ObservableProperty]
    private string _title = "SaveGuard";

    public MainViewModel(ILogger<MainViewModel> logger)
    {
        _logger = logger;
        _logger.LogDebug("MainViewModel создан");
    }
}
