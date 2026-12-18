using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Scripting;

public interface IScriptValueFormatter
{
    bool TryFormat(object value, out JsonNode? node);
}

public interface IScriptModelDescription
{
    JsonNode? Describe(object? model);

    string Json(object? model);
}

public sealed class MeasurementScriptFormatter : IScriptValueFormatter
{
    public bool TryFormat(object value, out JsonNode? node)
    {
        node = value switch
        {
            Twip twip => JsonValue.Create(Math.Round(twip.ToCentimeters() * 10, 2)),
            _ => null,
        };
        return node is not null;
    }
}

public sealed class ScriptModelDescription(IEnumerable<IScriptValueFormatter> formatters) : IScriptModelDescription
{
    private const int MaximumDepth = 9;
    private const int MaximumItems = 500;
    private const int MaximumNodes = 40_000;

    private readonly IReadOnlyList<IScriptValueFormatter> _formatters = [.. formatters];

    private readonly IReadOnlyList<string> _sensitive =
        ["Password", "Hash", "Salt", "Secret", "Credential", "Token", "ConnectionString", "PrivateKey"];

    private readonly IReadOnlySet<string> _backReferences = new HashSet<string>(StringComparer.Ordinal)
    {
        "Owner", "Parent", "EqualityContract", "SyncRoot",
    };

    public JsonNode? Describe(object? model) => new Walk(this).Node(model, 0);

    public string Json(object? model) => Describe(model)?.ToJsonString() ?? "null";

    private bool Hidden(PropertyInfo property) =>
        _backReferences.Contains(property.Name)
        || _sensitive.Any(word => property.Name.Contains(word, StringComparison.OrdinalIgnoreCase))
        || property.GetIndexParameters().Length > 0
        || property.GetMethod is not { IsPublic: true }
        || Opaque(property.PropertyType);

    private static bool Opaque(Type type) =>
        typeof(Delegate).IsAssignableFrom(type) || typeof(Type).IsAssignableFrom(type) || typeof(Stream).IsAssignableFrom(type)
        || typeof(Task).IsAssignableFrom(type) || typeof(MemberInfo).IsAssignableFrom(type) || type.IsByRefLike
        || type == typeof(IntPtr) || type == typeof(CancellationToken) || type.IsPointer
        || type.Namespace?.StartsWith("Avalonia", StringComparison.Ordinal) == true;

    private sealed class Walk(ScriptModelDescription owner)
    {
        private readonly HashSet<object> _path = new(ReferenceEqualityComparer.Instance);
        private int _nodes;

        public JsonNode? Node(object? value, int depth)
        {
            if (value is null) return null;
            if (++_nodes > MaximumNodes) return JsonValue.Create("…");

            foreach (var formatter in owner._formatters)
                if (formatter.TryFormat(value, out var formatted)) return formatted;

            switch (value)
            {
                case string text: return JsonValue.Create(text);
                case bool flag: return JsonValue.Create(flag);
                case char character: return JsonValue.Create(character.ToString());
                case double number: return Number(number);
                case float number: return Number(number);
                case decimal number: return JsonValue.Create(number);
                case Enum choice: return JsonValue.Create(choice.ToString());
                case byte or sbyte or short or ushort or int or uint or long or ulong:
                    return JsonValue.Create(Convert.ToDecimal(value, CultureInfo.InvariantCulture));
                case DateTime moment: return JsonValue.Create(moment.ToString("O", CultureInfo.InvariantCulture));
                case DateTimeOffset moment: return JsonValue.Create(moment.ToString("O", CultureInfo.InvariantCulture));
                case DateOnly day: return JsonValue.Create(day.ToString("O", CultureInfo.InvariantCulture));
                case TimeOnly time: return JsonValue.Create(time.ToString("O", CultureInfo.InvariantCulture));
                case TimeSpan span: return JsonValue.Create(span.ToString("c", CultureInfo.InvariantCulture));
                case Guid identifier: return JsonValue.Create(identifier.ToString("N"));
                case Uri address: return JsonValue.Create(address.ToString());
                case byte[] bytes: return new JsonObject { ["Bytes"] = bytes.Length };
                case ReadOnlyMemory<byte> memory: return new JsonObject { ["Bytes"] = memory.Length };
                case Memory<byte> memory: return new JsonObject { ["Bytes"] = memory.Length };
            }

            if (depth >= MaximumDepth || Opaque(value.GetType())) return null;
            if (!value.GetType().IsValueType && !_path.Add(value)) return null;
            try
            {
                return value switch
                {
                    System.Runtime.CompilerServices.ITuple tuple when value.GetType().IsValueType => Tuple(tuple, null, depth),
                    IDictionary dictionary => Dictionary(dictionary, depth),
                    IEnumerable sequence => Sequence(sequence, depth),
                    _ => Object(value, depth),
                };
            }
            finally
            {
                if (!value.GetType().IsValueType) _path.Remove(value);
            }
        }

        private static JsonNode Number(double number) =>
            double.IsFinite(number) ? JsonValue.Create(number) : JsonValue.Create(number.ToString(CultureInfo.InvariantCulture));

        private JsonObject Dictionary(IDictionary dictionary, int depth)
        {
            var result = new JsonObject();
            var count = 0;
            foreach (DictionaryEntry entry in dictionary)
            {
                if (++count > MaximumItems)
                {
                    result["…"] = dictionary.Count;
                    break;
                }
                var key = Node(entry.Key, depth + 1)?.ToString() ?? string.Empty;
                if (Node(entry.Value, depth + 1) is { } node && !result.ContainsKey(key)) result[key] = node;
            }
            return result;
        }

        private JsonArray Sequence(IEnumerable sequence, int depth)
        {
            var result = new JsonArray();
            var count = 0;
            foreach (var item in sequence)
            {
                if (++count > MaximumItems)
                {
                    result.Add(JsonValue.Create("…"));
                    break;
                }
                result.Add(Node(item, depth + 1));
            }
            return result;
        }

        private JsonObject Tuple(System.Runtime.CompilerServices.ITuple tuple, IList<string?>? names, int depth)
        {
            var result = new JsonObject();
            for (var index = 0; index < tuple.Length; index++)
                if (Node(tuple[index], depth + 1) is { } node)
                    result[names is not null && index < names.Count && names[index] is { } name ? name : $"Item{index + 1}"] = node;
            return result;
        }

        private JsonObject Object(object value, int depth)
        {
            var result = new JsonObject();
            foreach (var property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (owner.Hidden(property)) continue;
                object? content;
                try
                {
                    content = property.GetValue(value);
                }
                catch (TargetInvocationException)
                {
                    continue;
                }
                catch (NotSupportedException)
                {
                    continue;
                }
                var node = content is System.Runtime.CompilerServices.ITuple tuple && content.GetType().IsValueType
                    ? Tuple(tuple, property.GetCustomAttribute<System.Runtime.CompilerServices.TupleElementNamesAttribute>()?.TransformNames, depth + 1)
                    : Node(content, depth + 1);
                if (node is null) continue;
                if (node is JsonArray { Count: 0 } or JsonObject { Count: 0 } && content is IEnumerable and not string) continue;
                result[property.Name] = node;
            }
            return result;
        }
    }
}
