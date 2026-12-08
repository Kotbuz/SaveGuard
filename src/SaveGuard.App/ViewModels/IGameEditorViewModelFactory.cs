using SaveGuard.Core.Models;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// Создаёт экземпляры <see cref="GameEditorViewModel"/> с внедрёнными зависимостями.
/// </summary>
public interface IGameEditorViewModelFactory
{
    /// <summary>Создаёт ViewModel редактора для указанного профиля игры.</summary>
    GameEditorViewModel Create(GameProfile game);
}
