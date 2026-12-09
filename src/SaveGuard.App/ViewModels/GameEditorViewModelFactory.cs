using Microsoft.Extensions.Logging;
using SaveGuard.App.Services;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// Реализация фабрики редактора игры на основе DI.
/// </summary>
public sealed class GameEditorViewModelFactory : IGameEditorViewModelFactory
{
    private readonly ISteamLibraryScanner _steamScanner;
    private readonly IExecutableFinder _executableFinder;
    private readonly IBackupService _backupService;
    private readonly IDialogService _dialogs;
    private readonly ILocalizationService _localization;
    private readonly ILogger<GameEditorViewModel> _logger;

    public GameEditorViewModelFactory(
        ISteamLibraryScanner steamScanner,
        IExecutableFinder executableFinder,
        IBackupService backupService,
        IDialogService dialogs,
        ILocalizationService localization,
        ILogger<GameEditorViewModel> logger)
    {
        _steamScanner = steamScanner;
        _executableFinder = executableFinder;
        _backupService = backupService;
        _dialogs = dialogs;
        _localization = localization;
        _logger = logger;
    }

    public GameEditorViewModel Create(GameProfile game) =>
        new(game, _steamScanner, _executableFinder, _backupService, _dialogs, _localization, _logger);
}
