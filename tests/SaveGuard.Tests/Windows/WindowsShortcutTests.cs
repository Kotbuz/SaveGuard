using SaveGuard.Platform.Windows;

namespace SaveGuard.Tests.Windows;

public class WindowsShortcutTests
{
    [Theory]
    [InlineData(null, 0, 0)]
    [InlineData("Ctrl+Shift+F9", 6, 120)]
    [InlineData("control + Alt + a", 3, 65)]
    [InlineData("Win+1", 8, 49)]
    [InlineData("Meta+VK176", 8, 176)]
    [InlineData("MediaNextTrack", 0, 176)]
    public void ReadsSavedKeys(string? text, int modifiers, int key)
    {
        Assert.True(WindowsShortcut.TryParse(text, name => name switch
        {
            "F9" => 120, "MediaNextTrack" => 176, _ => 0
        }, out var result));
        Assert.Equal(new WindowsShortcut((uint)modifiers, (uint)key), result);
    }

    [Theory]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+VK0")]
    [InlineData("Ctrl+VK255")]
    [InlineData("Ctrl+VK16")]
    [InlineData("Ctrl+BadKey")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Alt++A")]
    public void RejectsInvalidCombinations(string text)
    {
        Assert.False(WindowsShortcut.TryParse(text, _ => 0, out _));
    }
}
