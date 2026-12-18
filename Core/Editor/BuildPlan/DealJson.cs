using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Mustaverse.DEAL.EditorTools.BuildPlan
{
    /// <summary>
    /// A small JSON reader for build plans. A plan's shape is not fixed (a block's fields are whatever
    /// that block declares), so it is read into plain values instead of typed classes:
    /// object → <see cref="Dictionary{TKey,TValue}"/> (keys in file order), array → <see cref="List{T}"/>,
    /// string, <see cref="long"/> or <see cref="double"/>, <see cref="bool"/>, null.
    /// Line comments (<c>// …</c>) are allowed so a plan can explain itself.
    /// </summary>
    public static class DealJson
    {
        public sealed class ParseException : Exception
        {
            public readonly int Line;
            public ParseException(string message, int line) : base($"line {line}: {message}") { Line = line; }
        }

        /// <summary> A JSON object that remembers the order its keys were written in. </summary>
        public sealed class Obj : Dictionary<string, object>
        {
            public readonly List<string> Order = new List<string>();
            public Obj() : base(StringComparer.Ordinal) { }

            public void Put(string key, object value)
            {
                if (!ContainsKey(key)) Order.Add(key);
                this[key] = value;
            }
        }

        public static object Parse(string text)
        {
            var reader = new Reader(text ?? "");
            reader.SkipSpace();
            object value = reader.Value();
            reader.SkipSpace();
            if (!reader.AtEnd) throw reader.Error("text after the end of the document");
            return value;
        }

        /// <summary> A copy that shares nothing with the original, so one named value can be used in many places. </summary>
        public static object DeepCopy(object value)
        {
            switch (value)
            {
                case Obj obj:
                    var copy = new Obj();
                    foreach (string key in obj.Order) copy.Put(key, DeepCopy(obj[key]));
                    return copy;
                case List<object> list:
                    var items = new List<object>(list.Count);
                    foreach (object item in list) items.Add(DeepCopy(item));
                    return items;
                default:
                    return value;
            }
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _at;
            private int _line = 1;

            public Reader(string text) { _text = text; }
            public bool AtEnd => _at >= _text.Length;
            public ParseException Error(string message) => new ParseException(message, _line);

            public void SkipSpace()
            {
                while (_at < _text.Length)
                {
                    char c = _text[_at];
                    if (c == '\n') { _line++; _at++; }
                    else if (c == ' ' || c == '\t' || c == '\r' || c == '﻿') _at++;
                    else if (c == '/' && _at + 1 < _text.Length && _text[_at + 1] == '/')
                    {
                        while (_at < _text.Length && _text[_at] != '\n') _at++;
                    }
                    else break;
                }
            }

            public object Value()
            {
                if (AtEnd) throw Error("unexpected end of the document");
                char c = _text[_at];
                if (c == '{') return Object();
                if (c == '[') return Array();
                if (c == '"') return String();
                if (c == '-' || (c >= '0' && c <= '9')) return Number();
                if (Word("true")) return true;
                if (Word("false")) return false;
                if (Word("null")) return null;
                throw Error($"unexpected '{c}'");
            }

            private bool Word(string word)
            {
                if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0) return false;
                _at += word.Length;
                return true;
            }

            private Obj Object()
            {
                var obj = new Obj();
                _at++; // {
                SkipSpace();
                if (Peek('}')) { _at++; return obj; }
                while (true)
                {
                    SkipSpace();
                    if (!Peek('"')) throw Error("a name in quotes was expected");
                    string key = String();
                    SkipSpace();
                    if (!Peek(':')) throw Error($"':' was expected after \"{key}\"");
                    _at++;
                    SkipSpace();
                    if (obj.ContainsKey(key)) throw Error($"\"{key}\" is given twice");
                    obj.Put(key, Value());
                    SkipSpace();
                    if (Peek(',')) { _at++; SkipSpace(); if (Peek('}')) { _at++; return obj; } continue; }
                    if (Peek('}')) { _at++; return obj; }
                    throw Error("',' or '}' was expected");
                }
            }

            private List<object> Array()
            {
                var list = new List<object>();
                _at++; // [
                SkipSpace();
                if (Peek(']')) { _at++; return list; }
                while (true)
                {
                    SkipSpace();
                    list.Add(Value());
                    SkipSpace();
                    if (Peek(',')) { _at++; SkipSpace(); if (Peek(']')) { _at++; return list; } continue; }
                    if (Peek(']')) { _at++; return list; }
                    throw Error("',' or ']' was expected");
                }
            }

            private bool Peek(char c) => _at < _text.Length && _text[_at] == c;

            private string String()
            {
                var text = new StringBuilder();
                _at++; // opening quote
                while (true)
                {
                    if (AtEnd) throw Error("a string is not closed");
                    char c = _text[_at++];
                    if (c == '"') return text.ToString();
                    if (c == '\n') throw Error("a string is not closed before the end of the line");
                    if (c != '\\') { text.Append(c); continue; }
                    if (AtEnd) throw Error("a string is not closed");
                    char e = _text[_at++];
                    switch (e)
                    {
                        case '"': text.Append('"'); break;
                        case '\\': text.Append('\\'); break;
                        case '/': text.Append('/'); break;
                        case 'n': text.Append('\n'); break;
                        case 't': text.Append('\t'); break;
                        case 'r': text.Append('\r'); break;
                        case 'b': text.Append('\b'); break;
                        case 'f': text.Append('\f'); break;
                        case 'u':
                            if (_at + 4 > _text.Length) throw Error("a \\u escape is cut short");
                            if (!int.TryParse(_text.Substring(_at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw Error("a \\u escape needs four hex digits");
                            text.Append((char)code);
                            _at += 4;
                            break;
                        default: throw Error($"unknown escape '\\{e}'");
                    }
                }
            }

            private object Number()
            {
                int start = _at;
                if (Peek('-')) _at++;
                while (_at < _text.Length && char.IsDigit(_text[_at])) _at++;
                bool whole = true;
                if (Peek('.')) { whole = false; _at++; while (_at < _text.Length && char.IsDigit(_text[_at])) _at++; }
                if (Peek('e') || Peek('E'))
                {
                    whole = false; _at++;
                    if (Peek('+') || Peek('-')) _at++;
                    while (_at < _text.Length && char.IsDigit(_text[_at])) _at++;
                }
                string token = _text.Substring(start, _at - start);
                if (whole && long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l)) return l;
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
                throw Error($"'{token}' is not a number");
            }
        }
    }
}
