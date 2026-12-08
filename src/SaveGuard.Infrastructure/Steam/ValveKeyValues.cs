namespace SaveGuard.Infrastructure.Steam;

/// <summary>
/// Разобранный узел формата Valve KeyValues (VDF/ACF).
/// Может быть как значением (строка), так и объектом (набор пар ключ-значение).
/// </summary>
public sealed class ValveKeyValues
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ValveKeyValues> _children = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Возвращает значение по ключу или null, если ключа нет.</summary>
    public string? GetValue(string key) => _values.TryGetValue(key, out var value) ? value : null;

    /// <summary>Возвращает вложенный объект по ключу или null, если ключа нет.</summary>
    public ValveKeyValues? GetChild(string key) => _children.TryGetValue(key, out var child) ? child : null;

    /// <summary>Все пары ключ-значение текущего узла.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>Все вложенные узлы текущего узла.</summary>
    public IReadOnlyDictionary<string, ValveKeyValues> Children => _children;

    internal void SetValue(string key, string value) => _values[key] = value;

    internal void AddChild(string key, ValveKeyValues child) => _children[key] = child;
}
