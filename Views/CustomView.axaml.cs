using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.TextMate;
using TextMateSharp.Grammars;

namespace jsonpath.Views;

public partial class CustomView : UserControl
{
    private bool ignoreNextChange = false;

    private object? parsed;
    private JsonSerializerOptions jsonOptions;
    private JsonSerializerOptions jsonOptionsIgnoreNull;

    public CustomView()
    {
        InitializeComponent();
        // Do NOT write code here, instead use OnLoaded method
    }

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        jsonOptions = CreateOptions();
        jsonOptionsIgnoreNull = CreateOptions();
        jsonOptionsIgnoreNull.Converters.Add(new JsonObjectConverter());
        jsonOptionsIgnoreNull.Converters.Add(new JsonArrayConverter());

        SetJsonLanguage(richTextBox);
        SetJsonLanguage(richTextBox2);

        errorMessage.Content = "";

        richTextBox.TextChanged += (sender, eventArgs) =>
        {
            if (ignoreNextChange)
            {
                ignoreNextChange = false;
                return;
            }

            try
            {
                errorMessage.Content = "";
                if (string.IsNullOrEmpty(richTextBox.Text))
                    return;
                parsed = Deserialize(richTextBox.Text);
                ignoreNextChange = true;
                richTextBox.Document.Text = JsonSerializer.Serialize(parsed, jsonOptions);
            }
            catch (Exception e)
            {
                errorMessage.Content = $"Cannot parse json: {e.Message}";
                return;
            }

            RerenderJson();
        };

        jsonPathTextBox.KeyDown += (sender, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && e.KeyModifiers == Avalonia.Input.KeyModifiers.None)
            {
                e.Handled = true;
                RerenderJson();
            }

            if (e.Key == Avalonia.Input.Key.Tab && e.KeyModifiers == Avalonia.Input.KeyModifiers.None)
            {
                void SetNewText(string newText)
                {
                    jsonPathTextBox.Text = newText;
                    jsonPathTextBox.CaretIndex = newText.Length;
                }

                static bool AllSameChars(IEnumerable<char> chars)
                {
                    var e = chars.GetEnumerator();
                    e.MoveNext();
                    var first = e.Current;
                    while (e.MoveNext())
                    {
                        if (first != e.Current)
                            return false;
                    }
                    return true;
                }

                e.Handled = true;
                var text = jsonPathTextBox.Text ?? "";
                var idx = text.LastIndexOf('.');
                if (idx < 0)
                    return;

                var first = text[0..idx];
                var second = text[(idx + 1)..];

                bool ignoreNull = ignoreNullCheckBox.IsChecked ?? false;
                bool nullIfNotExistent = nullIfNotExistentCheckBox.IsChecked ?? false;
                var currentList = ApplyJsonPath(this.parsed, first, nullIfNotExistent, ignoreNull);
                var keys = GetUniqueKeys(currentList, ignoreNull);

                var matchingKeys = keys.Where(x => x.StartsWith(second)).ToList();
                if (matchingKeys.Count == 1)
                {
                    SetNewText($"{first}.{matchingKeys[0]}");
                }
                else if (matchingKeys.Count > 1)
                {
                    var minKeyLength = matchingKeys.Min(x => x.Length);
                    int i = 0;
                    for (; i < minKeyLength; i++)
                    {
                        var ch = matchingKeys[0][i];
                        if (!AllSameChars(matchingKeys.Select(k => k[i])))
                            break;
                    }
                    if (i != second.Length)
                    {
                        SetNewText($"{first}.{matchingKeys[0][..i]}");
                    }
                }
            }
        };

        nullIfNotExistentCheckBox.IsCheckedChanged += (sender, eventArgs) =>
        {
            RerenderJson();
        };
        ignoreNullCheckBox.IsCheckedChanged += (sender, eventArgs) =>
        {
            RerenderJson();
        };
        wordWrapCheckBox.IsCheckedChanged += (sender, eventArgs) =>
        {
            richTextBox.WordWrap = wordWrapCheckBox.IsChecked ?? false;
            richTextBox2.WordWrap = wordWrapCheckBox.IsChecked ?? false;
        };
    }

    private static void SetJsonLanguage(AvaloniaEdit.TextEditor editor)
    {
        editor.Foreground = Brushes.White;
        editor.WordWrap = false;

        var _registryOptions = new RegistryOptions(ThemeName.DarkPlus);
        var _textMateInstallation = editor.InstallTextMate(_registryOptions);
        _textMateInstallation.SetGrammar(_registryOptions.GetScopeByLanguageId(_registryOptions.GetLanguageByExtension(".json").Id));
    }

    private JsonSerializerOptions CreateOptions()
    {
        return new()
        {
            WriteIndented = true,
            IndentCharacter = ' ',
            IndentSize = 2,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
    }

    class JsonObjectConverter : JsonConverter<Dictionary<string, object?>>
    {
        public override Dictionary<string, object?> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotImplementedException();
        }

        public override void Write(Utf8JsonWriter writer, Dictionary<string, object?> map, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var pair in map)
            {
                if (pair.Value == null)
                    continue;

                writer.WritePropertyName(pair.Key);
                JsonSerializer.Serialize(writer, pair.Value, options);
            }
            writer.WriteEndObject();
        }
    }

    class JsonArrayConverter : JsonConverter<List<object?>>
    {
        public override List<object?>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotImplementedException();
        }

        public override void Write(Utf8JsonWriter writer, List<object?> list, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var item in list)
            {
                if (item == null)
                    continue;

                JsonSerializer.Serialize(writer, item, options);
            }
            writer.WriteEndArray();
        }
    }

    private void RerenderJson()
    {
        bool ignoreNull = ignoreNullCheckBox.IsChecked ?? false;
        bool nullIfNotExistent = nullIfNotExistentCheckBox.IsChecked ?? false;
        try
        {
            errorMessage.Content = "";
            var jsonPath = jsonPathTextBox.Text ?? "";
            if (jsonPath == "")
            {
                richTextBox2.Text = JsonSerializer.Serialize(this.parsed, ignoreNull ? jsonOptionsIgnoreNull : jsonOptions);
                return;
            }

            var parsedList = ApplyJsonPath(this.parsed, jsonPath, nullIfNotExistent, ignoreNull);

            var text = JsonSerializer.Serialize(parsedList, ignoreNull ? jsonOptionsIgnoreNull : jsonOptions);
            richTextBox2.Text = text;
            richTextBox2.TextArea.Caret.BringCaretToView();
        }
        catch (Exception e)
        {
            errorMessage.Content = $"Error: {e.Message}";
        }
    }

    private static IEnumerable<object?> ApplyJsonPath(object? parsed, string jsonPath, bool nullIfNotExistent, bool ignoreNull)
    {
        var jsonPathParts = CustomSplit(jsonPath);

        IEnumerable<object?> parsedList = new[] { parsed };

        foreach (var part in jsonPathParts)
        {
            if (part[0] == '.')
                parsedList = GetProperty(part[1..], parsedList, nullIfNotExistent, ignoreNull);
            else if (part[0] == '[' && part[1] == '"')
                parsedList = GetProperty(part[2..^2], parsedList, nullIfNotExistent, ignoreNull);
            else if (part[0] == '%')
                parsedList = ApplyDirective(part[1..], parsedList, ignoreNull);
            else
                parsedList = GetFiltered(part, parsedList, ignoreNull);
        }

        return parsedList;
    }

    private static List<string> CustomSplit(string s)
    {
        if (s[0] != '$')
            throw new Exception();
        var parts = new List<string>();
        int i = 1;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '.')
            {
                int start = i++;
                if (s[i] == '[')
                {
                    while (s[i] != ']')
                        i++;
                    i++;
                    parts.Add(s[start..i]);
                }
                else
                {
                    while (i < s.Length && (s[i] == '_' || IsLetter(s[i]) || IsDigit(s[i])))
                        i++;
                    parts.Add(s[start..i]);
                }
                continue;
            }
            if (c == '%')
            {
                int start = i++;
                while (i < s.Length && (s[i] is '_' or '(' or ')' || IsLetter(s[i]) || IsDigit(s[i])))
                    i++;
                parts.Add(s[start..i]);
                continue;
            }
            if (c == '[')
            {
                int start = i++;
                int count = 1;
                while (true)
                {
                    if (s[i] == ']')
                    {
                        count--;
                        if (count == 0)
                            break;
                    }
                    else if (s[i] == '[')
                        count++;
                    i++;
                }
                i++;
                parts.Add(s[start..i]);
                continue;
            }
            throw new Exception($"Unexpected char: {c}");
        }
        return parts;
    }

    private static IEnumerable<object?> GetProperty(string property, IEnumerable<object?> elements, bool nullIfNotExistent, bool ignoreNull)
    {
        bool isExcludeMapping = false;
        string[]? mappingParts = null;
        if (property[0] == '[')
        {
            isExcludeMapping = property[1] == '-';
            int i = isExcludeMapping ? 2 : 1;
            mappingParts = property[i..^1].Split(",");
        }

        foreach (var item in elements)
        {
            if (mappingParts != null)
            {
                var map = new Dictionary<string, object?>();
                foreach (var pair in EnumerateObject(item))
                {
                    if (mappingParts.Contains(pair.Key) != isExcludeMapping)
                        map[pair.Key] = pair.Value;
                }
                yield return map;
            }
            else if (GetObject(item, out var map) && map.TryGetValue(property, out var value))
            {
                if (value == null && ignoreNull && !nullIfNotExistent)
                    continue;

                yield return value;
            }
            else if (nullIfNotExistent)
                yield return null;
        }
    }

    private static object? GetItemProperty(string property, object? item)
    {
        if (item == null)
            return null;
        else if (GetObject(item, out var map) && map.TryGetValue(property, out var value))
            return value;
        else
            return null;
    }

    private static IEnumerable<object?> ApplyDirective(string type, IEnumerable<object?> elements, bool ignoreNull)
    {
        var i = type.IndexOf('(');
        var typePart = i >= 0 ? type[..i] : type;
        var rest = i >= 0 ? type[i..] : "";
        switch (typePart)
        {
            case "c":
                {
                    var count = ignoreNull ? elements.Count(x => x != null) : elements.Count();
                    return [(double)count];
                }
            case "k":
                {
                    return GetUniqueKeys(elements, ignoreNull);
                }
            case "kc":
                {
                    return GetUniqeKeyCounts(elements, ignoreNull);
                }
            case "u":
                {
                    var set = new HashSet<string>();
                    var returnList = new List<object?>();
                    foreach (var item in elements)
                    {
                        if (item is string s)
                        {
                            if (set.Add(s))
                                returnList.Add(item);
                        }
                        else if (TryGetDouble(item, out var d))
                        {
                            if (set.Add(d + ""))
                                returnList.Add(item);
                        }
                        else if (item is bool b)
                        {
                            if (set.Add(b ? "true" : "false"))
                                returnList.Add(item);
                        }
                        else if (item == null)
                        {
                            if (ignoreNull)
                                continue;

                            if (set.Add("null"))
                                returnList.Add(item);
                        }
                    }
                    return returnList;
                }
            case "uc":
                {
                    var counts = new Dictionary<string, int>();
                    foreach (var item in elements)
                    {
                        if (item is string s)
                        {
                            var key = s;
                            counts.TryGetValue(key, out int n);
                            counts[key] = n + 1;
                        }
                        else if (TryGetDouble(item, out var d))
                        {
                            var key = d + "";
                            counts.TryGetValue(key, out int n);
                            counts[key] = n + 1;
                        }
                        else if (item is bool b)
                        {
                            var key = b ? "true" : "false";
                            counts.TryGetValue(key, out int n);
                            counts[key] = n + 1;
                        }
                        else if (item == null)
                        {
                            if (ignoreNull)
                                continue;

                            var key = "null";
                            counts.TryGetValue(key, out int n);
                            counts[key] = n + 1;
                        }
                    }
                    return [ConvertToSorted(counts)];
                }
            case "jp":
                {
                    return elements.OfType<string>().Select(s => Deserialize(s)).ToList();
                }
            case "o":
                {
                    if (rest == "")
                        return elements.Order();

                    var propName = rest[1..^1];
                    return elements.OrderBy(x => GetItemProperty(propName, x));
                }
            case "od":
                {
                    if (rest == "")
                        return elements.OrderDescending();

                    var propName = rest[1..^1];
                    return elements.OrderByDescending(x => GetItemProperty(propName, x));
                }
        }
        throw new Exception($"Unknown directive: '{type}'");
    }

    private static HashSet<string> GetUniqueKeys(IEnumerable<object?> elements, bool ignoreNull)
    {
        var set = new HashSet<string>();
        foreach (var item in elements)
        {
            foreach (var pair in EnumerateObject(item))
            {
                if (pair.Value == null && ignoreNull)
                    continue;

                set.Add(pair.Key);
            }
        }
        return set;
    }

    private static IEnumerable<object?> GetUniqeKeyCounts(IEnumerable<object?> elements, bool ignoreNull)
    {
        var counts = new Dictionary<string, int>();
        foreach (var item in elements)
        {
            foreach (var pair in EnumerateObject(item))
            {
                if (pair.Value == null && ignoreNull)
                    continue;

                counts.TryGetValue(pair.Key, out int n);
                counts[pair.Key] = n + 1;
            }
        }
        return [ConvertToSorted(counts)];
    }

    private static Dictionary<string, int> ConvertToSorted(Dictionary<string, int> o)
    {
        return o.OrderByDescending(x => x.Value).ToDictionary(x => x.Key, x => x.Value);
    }

    private static object? Deserialize(string s)
    {
        var options = new JsonSerializerOptions
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        var parsed = JsonSerializer.Deserialize<JsonElement>(s, options);
        return JsonElementToObject(parsed);
    }

    static object? JsonElementToObject(JsonElement jsonElement)
    {
        switch (jsonElement.ValueKind)
        {
            case JsonValueKind.Null:
                return null;
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.Number:
                return jsonElement.Deserialize<double>();
            case JsonValueKind.String:
                return jsonElement.Deserialize<string>();
            case JsonValueKind.Array:
                return jsonElement.EnumerateArray().Select(JsonElementToObject).ToList();
            case JsonValueKind.Object:
                var map = new Dictionary<string, object?>();
                foreach (var pair in jsonElement.EnumerateObject())
                {
                    map[pair.Name] = JsonElementToObject(pair.Value);
                }
                return map;
        }
        throw new Exception($"Unexpected json kind: {jsonElement.ValueKind}");
    }

    private static Dictionary<string, object?> EnumerateObject(object? o)
    {
        return (o as Dictionary<string, object?>) ?? throw new Exception("could not cast to map");
    }

    private static bool GetArray(object? o, [MaybeNullWhen(false)] out List<object?> list)
    {
        if (o is List<object?> l)
        {
            list = l;
            return true;
        }
        list = default;
        return false;
    }

    private static bool GetObject(object? o, [MaybeNullWhen(false)] out Dictionary<string, object?> map)
    {
        if (o is Dictionary<string, object?> m)
        {
            map = m;
            return true;
        }
        map = default;
        return false;
    }

    private static IEnumerable<object?> GetFiltered(string filterExpression, IEnumerable<object?> mapped, bool ignoreNull)
    {
        var mappedValues = mapped.SelectMany(x =>
        {
            if (GetArray(x, out var list))
                return list;
            else if (GetObject(x, out var m))
                return m.Select(x => x.Value);
            else
                throw new Exception();
        });

        if (ignoreNull)
            mappedValues = mappedValues.Where(x => x != null);

        if (filterExpression == "[*]")
        {
            return mappedValues;
        }
        else if (filterExpression[1] == '?')
        {
            // Sample expression: [?(@.id < 2)]
            if (filterExpression[2] != '(') throw new Exception();
            if (filterExpression[^2] != ')') throw new Exception();

            var expressionText = filterExpression[3..^2];
            var expression = ToExpressionTree(expressionText);

            return mappedValues.Where(x => IsTruthy(expression.Evaluate(x)));
        }
        else
        {
            // TODO handle filtering
            throw new Exception();
        }
    }

    private static IExpression ToExpressionTree(string s)
    {
        var tokens = GetTokens(s);
        IExpression firstExpr = GetExpression(tokens[0]);
        int i = 1;
        while (i < tokens.Count)
        {
            var op = tokens[i++];
            var precedence = GetPrecedence(op);
            if (op == ".")
            {
                var prop = tokens[i++];
                AddToNode(ref firstExpr, precedence, expression =>
                {
                    return new DotAccessExpression
                    {
                        Expression = expression,
                        Prop = prop
                    };
                });
                continue;
            }

            if (op == "[")
            {
                var prop = tokens[i++];
                prop = prop[1..^1];
                AddToNode(ref firstExpr, precedence, expression =>
                {
                    return new DotAccessExpression
                    {
                        Expression = expression,
                        Prop = prop
                    };
                });
                var end = tokens[i++];
                if (end != "]")
                    throw new Exception();
                continue;
            }

            var expr = GetExpression(tokens[i++]);
            AddToNode(ref firstExpr, precedence, expression =>
            {
                return new TreeExpression
                {
                    First = expression,
                    Precedence = precedence,
                    Rest = [(op, expr)],
                };
            });
        }

        return firstExpr;
    }

    private static char[] singleCharOperators = { '@', '.', '<', '>', '[', ']' };
    private static string[] doubleCharOperators = { "==", "!=", ">=", "<=", "&&", "||" };
    private static List<string> GetTokens(string s)
    {
        var tokens = new List<string>();

        int i = 0;
        while (i < s.Length)
        {
            while (i < s.Length && s[i] == ' ')
                i++;

            if (i < s.Length - 1 && doubleCharOperators.Contains(s[i..(i + 2)]))
            {
                tokens.Add(s[i..(i + 2)]);
                i += 2;
                continue;
            }
            else if (singleCharOperators.Contains(s[i]))
            {
                tokens.Add(s[i].ToString());
                i++;
                continue;
            }
            else if (s[i] == '_' || IsLetter(s[i]))
            {
                var start = i++;
                while (i < s.Length && (s[i] == '_' || IsLetter(s[i]) || IsDigit(s[i])))
                    i++;
                tokens.Add(s[start..i]);
                continue;
            }
            else if ((s[i] >= '0' && s[i] <= '9') || s[i] == '-')
            {
                var start = i++;
                while (i < s.Length && ((s[i] >= '0' && s[i] <= '9') || s[i] == '.'))
                    i++;
                tokens.Add(s[start..i]);
                continue;
            }
            else if (s[i] == '\'' || s[i] == '"')
            {
                var endChar = s[i];
                var start = i++;
                while (s[i] != endChar)
                    i++;
                i++;
                tokens.Add(s[start..i]);
                continue;
            }

            throw new Exception();
        }

        return tokens;
    }

    private static bool IsLetter(char c)
    {
        if (c >= 'a' && c <= 'z') return true;
        if (c >= 'A' && c <= 'Z') return true;
        return false;
    }

    private static bool IsDigit(char c)
    {
        return c >= '0' && c <= '9';
    }

    private static int GetPrecedence(string s)
    {
        return s switch
        {
            "." => 17,
            "[" => 17,
            ">" => 9,
            ">=" => 9,
            "<" => 9,
            "<=" => 9,
            "==" => 9,
            "!=" => 9,
            "has" => 9,
            "hasnot" or "nothas" => 9,
            "&&" => 4,
            "||" => 3,
            _ => throw new Exception($"Unknown operator: '{s}'"),
        };
    }

    private static IExpression GetExpression(string s)
    {
        if (s == "@")
            return new AtExpression();
        if (s == "null")
            return new ValueExpression { Value = null };
        if (s == "true")
            return new ValueExpression { Value = true };
        if (s == "false")
            return new ValueExpression { Value = false };
        if (s[0] == '-' || (s[0] >= '0' && s[0] <= '9'))
            return new ValueExpression { Value = double.Parse(s, CultureInfo.InvariantCulture) };
        if (s[0] == '\'' || s[0] == '"')
            return new ValueExpression { Value = s[1..^1] };
        throw new Exception();
    }

    private static void AddToNode(ref IExpression expression, int precedence, Func<IExpression, IExpression> handler)
    {
        if (expression is TreeExpression treeExpression && precedence >= treeExpression.Precedence)
        {
            TreeExpression lowestTreeExpression = treeExpression;

            while (lowestTreeExpression.Rest[^1].expression is TreeExpression subTree && precedence > subTree.Precedence)
            {
                lowestTreeExpression = subTree;
            }

            var (treeLastElementOperator, treeLastElementExpression) = lowestTreeExpression.Rest[^1];

            if (precedence == treeExpression.Precedence)
            {
                var _ = handler(lowestTreeExpression);
            }
            else
            {
                var newExpression = handler(treeLastElementExpression);
                lowestTreeExpression.Rest[^1] = (treeLastElementOperator, newExpression);
            }
        }
        else
        {
            expression = handler(expression);
        }
    }

    private static bool TryGetDouble(object? o, out double ret)
    {
        if (o is double d)
        {
            ret = d;
            return true;
        }
        if (o is int i)
        {
            ret = (double)i;
            return true;
        }
        ret = 0;
        return false;
    }

    private static bool IsTruthy(object? o)
    {
        if (o == null) return false;
        if (o is bool b) return b;
        if (o is string s) return s.Length > 0;
        if (TryGetDouble(o, out var d)) return d != 0.0;
        return true;
    }

    private static bool Compare(object? o1, string token, object? o2)
    {
        if (TryGetDouble(o1, out var d1) && TryGetDouble(o2, out var d2))
        {
            return token switch
            {
                ">" => d1 > d2,
                "<" => d1 < d2,
                ">=" => d1 >= d2,
                "<=" => d1 <= d2,
                "==" => d1 == d2,
                "!=" => d1 != d2,
                _ => throw new Exception(),
            };
        }

        if (token == "==")
            return object.Equals(o1, o2);
        if (token == "!=")
            return !object.Equals(o1, o2);

        return false;
    }

    private static bool HasKey(object? o1, object? o2)
    {
        var key = o2 as string ?? throw new Exception($"'{o2}' is not a string");

        if (!GetObject(o1, out var map))
            return false;

        return map.ContainsKey(key);
    }

    class TreeExpression : IExpression
    {
        public required int Precedence { get; set; }
        public required IExpression First { get; set; }
        public required List<(string token, IExpression expression)> Rest { get; set; }

        public object? Evaluate(object? at)
        {
            var value = First.Evaluate(at);
            foreach (var (token, expression) in Rest)
            {
                var exprValue = expression.Evaluate(at);
                value = token switch
                {
                    "<" => Compare(value, token, exprValue),
                    ">" => Compare(value, token, exprValue),
                    ">=" => Compare(value, token, exprValue),
                    "<=" => Compare(value, token, exprValue),
                    "==" => Compare(value, token, exprValue),
                    "!=" => Compare(value, token, exprValue),
                    "has" => HasKey(value, exprValue),
                    "hasnot" or "nothas" => !HasKey(value, exprValue),
                    "&&" => IsTruthy(value) && IsTruthy(exprValue),
                    "||" => IsTruthy(value) || IsTruthy(exprValue),
                    _ => throw new Exception(),
                };
            }
            return value;
        }
    }

    interface IExpression
    {
        object? Evaluate(object? at);
    }

    class AtExpression : IExpression
    {
        public object? Evaluate(object? at)
        {
            return at;
        }
    }

    class DotAccessExpression : IExpression
    {
        public required IExpression Expression { get; set; }
        public required string Prop { get; set; }

        public object? Evaluate(object? at)
        {
            var baseValue = Expression.Evaluate(at);
            if (baseValue == null)
                return null;

            if (GetObject(baseValue, out var map) && map.TryGetValue(Prop, out var value))
            {
                return value;
            }
            return null;
        }
    }

    class ValueExpression : IExpression
    {
        public required object? Value { get; set; }

        public object? Evaluate(object? at)
        {
            return Value;
        }
    }
}
