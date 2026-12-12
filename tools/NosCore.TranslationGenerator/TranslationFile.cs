//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NosCore.TranslationGenerator;

public sealed class TranslationEntry
{
    public TranslationEntry(string key, string text, int line)
    {
        Key = key;
        Text = text;
        Line = line;
    }

    public string Key { get; }

    public string Text { get; }

    public int Line { get; }
}

// Reads the one shape a translation file may have: an object whose members are either the text
// or an object with "text" and an optional "note" for the people editing the file.
public sealed class TranslationFile
{
    private readonly string _source;
    private int _position;

    private TranslationFile(string source)
    {
        _source = source;
    }

    public List<TranslationEntry> Entries { get; } = new();

    public string? Error { get; private set; }

    public int ErrorLine { get; private set; }

    public static TranslationFile Parse(string source)
    {
        var file = new TranslationFile(source);
        try
        {
            file.ReadRoot();
        }
        catch (FormatException ex)
        {
            file.Error = ex.Message;
            file.ErrorLine = file.LineAt(file._position);
        }

        return file;
    }

    private void ReadRoot()
    {
        SkipWhitespace();
        if (Peek() == '﻿')
        {
            _position++;
            SkipWhitespace();
        }

        Expect('{');
        var seen = new HashSet<string>();
        SkipWhitespace();
        if (Peek() == '}')
        {
            _position++;
        }
        else
        {
            while (true)
            {
                SkipWhitespace();
                var line = LineAt(_position);
                var key = ReadString();
                if (!seen.Add(key))
                {
                    throw new FormatException($"'{key}' is listed twice");
                }

                SkipWhitespace();
                Expect(':');
                SkipWhitespace();
                Entries.Add(new TranslationEntry(key, Peek() == '{' ? ReadEntryObject(key) : ReadString(), line));
                SkipWhitespace();
                if (Peek() == ',')
                {
                    _position++;
                    continue;
                }

                Expect('}');
                break;
            }
        }

        SkipWhitespace();
        if (_position != _source.Length)
        {
            throw new FormatException("unexpected text after the closing brace");
        }
    }

    private string ReadEntryObject(string key)
    {
        Expect('{');
        string? text = null;
        while (true)
        {
            SkipWhitespace();
            var name = ReadString();
            SkipWhitespace();
            Expect(':');
            SkipWhitespace();
            var value = ReadString();
            switch (name)
            {
                case "text":
                    text = value;
                    break;
                case "note":
                    break;
                default:
                    throw new FormatException($"'{key}' has a '{name}' field; only 'text' and 'note' are allowed");
            }

            SkipWhitespace();
            if (Peek() == ',')
            {
                _position++;
                continue;
            }

            Expect('}');
            break;
        }

        return text ?? throw new FormatException($"'{key}' has no 'text'");
    }

    private string ReadString()
    {
        Expect('"');
        var builder = new StringBuilder();
        while (true)
        {
            var c = Next();
            if (c == '"')
            {
                return builder.ToString();
            }

            if (c != '\\')
            {
                builder.Append(c);
                continue;
            }

            var escaped = Next();
            switch (escaped)
            {
                case '"': builder.Append('"'); break;
                case '\\': builder.Append('\\'); break;
                case '/': builder.Append('/'); break;
                case 'b': builder.Append('\b'); break;
                case 'f': builder.Append('\f'); break;
                case 'n': builder.Append('\n'); break;
                case 'r': builder.Append('\r'); break;
                case 't': builder.Append('\t'); break;
                case 'u':
                    if (_position + 4 > _source.Length
                        || !int.TryParse(_source.Substring(_position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                    {
                        throw new FormatException("bad \\u escape");
                    }

                    builder.Append((char)code);
                    _position += 4;
                    break;
                default:
                    throw new FormatException($"bad escape '\\{escaped}'");
            }
        }
    }

    private void SkipWhitespace()
    {
        while (_position < _source.Length && char.IsWhiteSpace(_source[_position]))
        {
            _position++;
        }
    }

    private char Peek() => _position < _source.Length ? _source[_position] : '\0';

    private char Next() => _position < _source.Length
        ? _source[_position++]
        : throw new FormatException("the file ends inside a string");

    private void Expect(char expected)
    {
        if (Peek() != expected)
        {
            throw new FormatException($"expected '{expected}'");
        }

        _position++;
    }

    private int LineAt(int position)
    {
        var line = 0;
        for (var i = 0; i < position && i < _source.Length; i++)
        {
            if (_source[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }
}
