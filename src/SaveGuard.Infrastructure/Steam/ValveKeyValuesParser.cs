namespace SaveGuard.Infrastructure.Steam;

/// <summary>
/// Простой парсер формата Valve KeyValues (используется в libraryfolders.vdf и appmanifest_*.acf).
/// Поддерживает вложенные объекты, строки в кавычках и экранирование.
/// </summary>
public static class ValveKeyValuesParser
{
    /// <summary>
    /// Разбирает текст формата Valve KeyValues в дерево узлов.
    /// </summary>
    /// <param name="text">Содержимое файла VDF/ACF.</param>
    /// <returns>Корневой узел (виртуальный контейнер верхнего уровня).</returns>
    /// <exception cref="FormatException">При синтаксической ошибке.</exception>
    public static ValveKeyValues Parse(string text)
    {
        var parser = new Parser(text);
        return parser.ParseDocument();
    }

    private sealed class Parser
    {
        private readonly string _text;
        private int _pos;

        public Parser(string text)
        {
            _text = text;
        }

        public ValveKeyValues ParseDocument()
        {
            var root = new ValveKeyValues();
            SkipWhitespaceAndComments();
            while (_pos < _text.Length)
            {
                ParseEntry(root);
                SkipWhitespaceAndComments();
            }

            return root;
        }

        private void ParseEntry(ValveKeyValues target)
        {
            var key = ReadToken();
            SkipWhitespaceAndComments();

            if (_pos < _text.Length && _text[_pos] == '{')
            {
                _pos++; // {
                var child = new ValveKeyValues();
                SkipWhitespaceAndComments();

                while (_pos < _text.Length && _text[_pos] != '}')
                {
                    ParseEntry(child);
                    SkipWhitespaceAndComments();
                }

                if (_pos >= _text.Length)
                {
                    throw new FormatException("Неожиданный конец файла: не закрыта фигурная скобка '}'.");
                }

                _pos++; // }
                target.AddChild(key, child);
            }
            else
            {
                var value = ReadToken();
                target.SetValue(key, value);
            }
        }

        private string ReadToken()
        {
            SkipWhitespaceAndComments();

            if (_pos >= _text.Length)
            {
                throw new FormatException("Неожиданный конец файла: ожидался ключ или значение.");
            }

            if (_text[_pos] == '"')
            {
                return ReadQuotedString();
            }

            // Незакавыченный токен (на всякий случай).
            var start = _pos;
            while (_pos < _text.Length && !char.IsWhiteSpace(_text[_pos]) && _text[_pos] != '{' && _text[_pos] != '}')
            {
                _pos++;
            }

            if (_pos == start)
            {
                throw new FormatException($"Неожиданный символ '{_text[_pos]}' в позиции {_pos}.");
            }

            return _text[start.._pos];
        }

        private string ReadQuotedString()
        {
            _pos++; // открывающая кавычка
            var sb = new System.Text.StringBuilder();

            while (_pos < _text.Length)
            {
                var c = _text[_pos];

                if (c == '\\' && _pos + 1 < _text.Length)
                {
                    var next = _text[_pos + 1];
                    sb.Append(next switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        'r' => '\r',
                        _ => next,
                    });
                    _pos += 2;
                    continue;
                }

                if (c == '"')
                {
                    _pos++; // закрывающая кавычка
                    return sb.ToString();
                }

                sb.Append(c);
                _pos++;
            }

            throw new FormatException("Неожиданный конец файла: не закрыта кавычка '\"'.");
        }

        private void SkipWhitespaceAndComments()
        {
            while (_pos < _text.Length)
            {
                var c = _text[_pos];

                if (char.IsWhiteSpace(c))
                {
                    _pos++;
                }
                else if (c == '/' && _pos + 1 < _text.Length && _text[_pos + 1] == '/')
                {
                    // Строчный комментарий.
                    _pos += 2;
                    while (_pos < _text.Length && _text[_pos] != '\n')
                    {
                        _pos++;
                    }
                }
                else
                {
                    break;
                }
            }
        }
    }
}
