using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Lookahead;

/// <summary>
/// A value written out in full, for comparing two games' events and states by content: records and structs field by
/// field, lists in order, sets and dictionaries sorted, a card by its name. Record equality won't do, as it compares
/// the immutable collections inside by reference, and a record's own text names a list's type rather than its items.
/// </summary>
public static class StructuralText
{
    const int MaxDepth = 40;

    static readonly ConditionalWeakTable<Type, FieldInfo[]> _fields = new();
    static readonly ConditionalWeakTable<IrNode, string> _nodes = new();

    public static string Of(object value)
    {
        var text = new StringBuilder();
        Write(text, value, 0);
        return text.ToString();
    }

    static void Write(StringBuilder text, object value, int depth)
    {
        if (depth > MaxDepth)
        {
            text.Append('…');
            return;
        }
        var type = value?.GetType();
        switch (value)
        {
            case null:
                text.Append("null");
                return;
            case string s:
                text.Append('"').Append(s).Append('"');
                return;
            case CardDefinition card:
                text.Append("card ").Append(card.Name);
                return;
            case IrNode node:
                // The IR is the cards' own, shared and never changed: written once per node.
                text.Append(_nodes.GetValue(node, n =>
                {
                    var inner = new StringBuilder();
                    WriteFields(inner, n, n.GetType(), depth);
                    return inner.ToString();
                }));
                return;
            case Enum or decimal:
                text.Append(value);
                return;
            case IFormattable when type!.IsPrimitive:
                text.Append(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
                return;
            case bool or char:
                text.Append(value);
                return;
        }

        if (type!.IsGenericType && type.GetGenericTypeDefinition() == typeof(ImmutableArray<>) && (bool)type.GetProperty("IsDefault")!.GetValue(value)!)
        {
            text.Append("default");
            return;
        }

        if (value is IDictionary dictionary)
        {
            var entries = new List<string>();
            foreach (DictionaryEntry entry in dictionary)
            {
                var inner = new StringBuilder();
                Write(inner, entry.Key, depth + 1);
                inner.Append(": ");
                Write(inner, entry.Value, depth + 1);
                entries.Add(inner.ToString());
            }
            entries.Sort(StringComparer.Ordinal);
            text.Append('{').AppendJoin(", ", entries).Append('}');
            return;
        }

        if (value is IEnumerable items)
        {
            var written = new List<string>();
            foreach (var item in items)
            {
                var inner = new StringBuilder();
                Write(inner, item, depth + 1);
                written.Add(inner.ToString());
            }
            if (IsSet(type))
                written.Sort(StringComparer.Ordinal);
            text.Append('[').AppendJoin(", ", written).Append(']');
            return;
        }

        WriteFields(text, value, type, depth);
    }

    static void WriteFields(StringBuilder text, object value, Type type, int depth)
    {
        text.Append(type.Name).Append('{');
        var first = true;
        foreach (var field in _fields.GetValue(type, Fields))
        {
            if (!first)
                text.Append(", ");
            first = false;
            text.Append(Name(field)).Append('=');
            Write(text, field.GetValue(value), depth + 1);
        }
        text.Append('}');
    }

    static FieldInfo[] Fields(Type type)
    {
        List<FieldInfo> fields = [];
        for (var t = type; t is not null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType)
            fields.InsertRange(0, t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(x => !typeof(Delegate).IsAssignableFrom(x.FieldType)));
        return [.. fields];
    }

    /// <summary>A field by its property's name, for a property's backing field ("&lt;Life&gt;k__BackingField" is Life).</summary>
    static string Name(FieldInfo field) =>
        field.Name.StartsWith('<') && field.Name.IndexOf('>') is > 0 and var end ? field.Name[1..end] : field.Name;

    static bool IsSet(Type type) =>
        type.GetInterfaces().Any(x => x.IsGenericType && (x.GetGenericTypeDefinition() == typeof(ISet<>) || x.GetGenericTypeDefinition() == typeof(IReadOnlySet<>)));
}
