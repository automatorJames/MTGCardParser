using System.Collections;
using System.Reflection;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace ConsoleUtility;

/// <summary>
/// <c>irsource in.jsonl out.txt</c>: IR written as the C# that a card-specific glyph states its meaning in
/// (<c>ICardSpecific.Means</c>). Each line of the input is a name and a node (<c>{"Name": …, "Node": {…}}</c>, with <c>"Effect": true</c> for an
/// effect); each output line is the name, a tab, and the expression, its line breaks written as <c>\n</c>.
/// </summary>
static class IrSource
{
    const int Width = 130;

    public static void Run(string inPath, string outPath)
    {
        using var writer = new StreamWriter(outPath);
        foreach (var line in File.ReadLines(inPath))
        {
            using var row = System.Text.Json.JsonDocument.Parse(line);
            var node = row.RootElement.GetProperty("Node").GetRawText();
            IrNode read = row.RootElement.TryGetProperty("Effect", out var effect) && effect.GetBoolean() ? IrJson.Deserialize<Effect>(node) : IrJson.Deserialize<Ability>(node);
            writer.WriteLine($"{row.RootElement.GetProperty("Name").GetString()}\t{Of(read, typeof(IrNode), 1).Replace("\n", "\\n")}");
        }
    }

    /// <summary><paramref name="value"/> as an expression for a slot of type <paramref name="slot"/>, broken over lines at <paramref name="indent"/> levels in where it is long.</summary>
    static string Of(object value, Type slot, int indent) => value switch
    {
        null => "null",
        bool flag => flag ? "true" : "false",
        int number => number.ToString(),
        string text => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"",
        Enum member => (member.GetType().Namespace == typeof(IrNode).Namespace ? "Ir." : "") + member.GetType().Name + "." + member,
        Fixed { Value: var amount } when slot == typeof(Quantity) => amount.ToString(),
        PlayerSelector { Kind: PlayerKind.You, Of: null, Binding: null, Where: null } => "You",
        PlayerSelector { Of: null, Binding: null, Where: null } player => $"Player({Of(player.Kind, null, 0)})",
        Self => "ThisCard",
        Controlled { Player: PlayerSelector { Kind: PlayerKind.You, Of: null, Binding: null, Where: null }, Relation: "Control", Negated: false } => "YouControl",
        Term term when Member(term.Value, term.Vocabulary) is { } member => member,
        Qualifier quality when Member(quality.Quality, quality.Vocabulary) is { } member => quality.Negated ? $"Not({member})" : member,
        AbilityGroup { Abilities.Count: 0 } => "Nothing",
        Sequence steps => Call("Steps", [.. steps.Steps.Select(x => (Func<int, string>)(at => Of(x, typeof(Effect), at)))], indent),
        IEnumerable list => List(list, slot, indent),
        IrNode node => Record(node, slot, indent),
        _ => throw new NotSupportedException(value.GetType().Name),
    };

    static string Member(string word, string vocabulary) =>
        word is not null && Vocabularies.Find(vocabulary) is { } type && Enum.IsDefined(type, word)
            ? (type.Assembly == typeof(IrNode).Assembly ? "Ir." : "") + type.Name + "." + word : null;

    static string List(IEnumerable list, Type slot, int indent)
    {
        var item = slot.IsGenericType ? slot.GetGenericArguments()[0] : typeof(object);
        return Broken("[", list.Cast<object>().Select(x => (Func<int, string>)(at => Of(x, item, at))).ToList(), "]", indent);
    }

    static string Record(IrNode node, Type slot, int indent)
    {
        var type = node.GetType();
        var parameters = type.GetConstructors().OrderByDescending(x => x.GetParameters().Length).First().GetParameters();
        List<Func<int, string>> given = [];
        var skipped = false;
        foreach (var parameter in parameters)
        {
            var value = type.GetProperty(parameter.Name).GetValue(node);
            if (parameter.HasDefaultValue && Same(value, parameter))
            {
                skipped = true;
                continue;
            }
            var name = skipped ? parameter.Name + ": " : "";
            given.Add(at => name + Of(value, parameter.ParameterType, at));
        }
        return Call(slot == type ? "new" : $"new Ir.{type.Name}", given, indent);
    }

    static bool Same(object value, ParameterInfo parameter) =>
        parameter.DefaultValue is null ? value is null
            : value is not null && Convert.ToString(value) == Convert.ToString(value is Enum ? Enum.ToObject(value.GetType(), parameter.DefaultValue) : parameter.DefaultValue);

    static string Call(string name, List<Func<int, string>> given, int indent) => Broken(name + "(", given, ")", indent);

    static string Broken(string open, List<Func<int, string>> parts, string close, int indent)
    {
        var flat = open + string.Join(", ", parts.Select(x => x(indent))) + close;
        if (!flat.Contains('\n') && flat.Length + indent * 4 <= Width || parts.Count == 0)
            return flat;
        var margin = "\n" + new string(' ', (indent + 1) * 4);
        return open + margin + string.Join("," + margin, parts.Select(x => x(indent + 1))) + close;
    }
}
