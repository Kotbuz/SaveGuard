namespace SaveGuard.Platform.Windows;

/// <summary>Reads SaveGuard's WPF and Avalonia shortcut names. The UI maps named keys to Win32 codes.</summary>
public readonly record struct WindowsShortcut(uint Modifiers, uint Key)
{
    public static bool TryParse(string? value, Func<string, uint> resolveKey, out WindowsShortcut shortcut)
    {
        shortcut = default;
        if (string.IsNullOrWhiteSpace(value)) return true;
        uint modifiers = 0, key = 0;
        foreach (var token in value.Split('+', StringSplitOptions.TrimEntries))
        {
            switch (token.ToLowerInvariant())
            {
                case "ctrl" or "control": modifiers |= 2; break;
                case "alt": modifiers |= 1; break;
                case "shift": modifiers |= 4; break;
                case "win" or "meta": modifiers |= 8; break;
                default:
                    if (key != 0 || token.Length == 0) return false;
                    if (token.Length == 1 && char.IsAsciiLetterOrDigit(token[0]))
                        key = char.ToUpperInvariant(token[0]);
                    else if (token.StartsWith("VK", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!uint.TryParse(token.AsSpan(2), out key)) return false;
                    }
                    else if (char.IsDigit(token[0])) return false;
                    else key = resolveKey(token);
                    if (key is 0 or >= 255 or 16 or 17 or 18 or 91 or 92 or (>= 160 and <= 165)) return false;
                    break;
            }
        }
        if (key == 0) return false;
        shortcut = new(modifiers, key);
        return true;
    }
}
