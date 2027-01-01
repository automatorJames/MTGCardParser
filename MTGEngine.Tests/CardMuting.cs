using System.Diagnostics;
using System.Reflection;

namespace MTGEngine.Tests;

/// <summary>
/// For tools/validate/mute_old.py, which asks what the tests notice; without its variables this does nothing. CARD_MUTED names a file of card records
/// that lack something and stand in for the fixture's own. CARD_ASKED names a file that gets each card a test asks for, with the test.
/// </summary>
static class CardMuting
{
    static readonly string _muted = Environment.GetEnvironmentVariable("CARD_MUTED"), _asked = Environment.GetEnvironmentVariable("CARD_ASKED");

    static readonly HashSet<string> _seen = [];

    public static void Mute(Dictionary<string, CardDefinition> cards)
    {
        if (string.IsNullOrEmpty(_muted))
            return;
        foreach (var rules in File.ReadLines(_muted).Select(IrJson.Deserialize<CardRules>))
            try
            {
                cards[rules.Name] = CardDefinition.From(rules);
            }
            catch (Exception)
            {
                // A card that can't be read without the part stays whole, and nothing is noticed.
            }
    }

    public static void Asked(string name)
    {
        if (string.IsNullOrEmpty(_asked))
            return;
        var row = $"{name}\t{Test()}\n";
        lock (_seen)
            if (_seen.Add(row))
                File.AppendAllText(_asked, row);
    }

    /// <summary>The class and the test that runs; a card asked for while a class is set up is that of all its tests (*).</summary>
    static string Test()
    {
        var methods = new StackTrace().GetFrames().Select(x => x.GetMethod()).Where(x => x?.DeclaringType?.Assembly == typeof(CardMuting).Assembly).ToList();
        var made = methods.FirstOrDefault(x => x.IsConstructor);
        var test = made is null ? methods.LastOrDefault(x => x.GetCustomAttribute<FactAttribute>() is not null) : null;
        var type = (made ?? test ?? methods[^1]).DeclaringType;
        while (type.DeclaringType is not null)
            type = type.DeclaringType;
        return $"{type.Name}\t{test?.Name ?? "*"}";
    }
}
