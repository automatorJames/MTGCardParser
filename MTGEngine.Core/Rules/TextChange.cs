using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// "Change the text of target spell or permanent by replacing all instances of one color word with another", "… one basic
/// land type with another", "… one creature type with another". The object's card is rewritten: every word of that kind
/// in its abilities, including landwalk keywords ("swampwalk") and type-line subtypes for land and creature types. Its
/// colors are not text, so they stay. Applied as the object becoming a copy of its rewritten self (<see cref="BecameCopy"/>),
/// indefinitely or until end of turn. A spell's stack item has its effects rewritten too.
/// </summary>
public sealed partial class Game
{
    public const string ColorWord = "Color", BasicLandTypeWord = "BasicLandType", CreatureTypeWord = "CreatureType";

    static readonly string[] _colorWords = ["White", "Blue", "Black", "Red", "Green"];
    static readonly string[] _basicLandWords = ["Plains", "Island", "Swamp", "Mountain", "Forest"];

    /// <summary>The words of <paramref name="kind"/> in a card's text and, for types, its type line: what could be replaced.</summary>
    public static ImmutableList<string> WordsIn(CardDefinition card, string kind)
    {
        HashSet<string> found = new(StringComparer.OrdinalIgnoreCase);
        void Walk(JsonNode node, string vocabulary)
        {
            switch (node)
            {
                case JsonObject obj:
                    // "Create two 1/1 red goblin creature tokens", "becomes a 3/3 elemental creature": what a token or an animated permanent is.
                    if (kind == CreatureTypeWord && obj["Subtypes"] is JsonArray made && obj["Types"] is JsonArray types && types.Any(x => x?.ToString() == "Creature"))
                        found.UnionWith(made.Select(x => x.ToString()).Where(Characteristics.IsCreatureType));
                    var vocab = obj["Vocabulary"]?.GetValueKind() == JsonValueKind.String ? obj["Vocabulary"].GetValue<string>() : null;
                    // (Not the IR's own labels: "CreatureType", naming what kind of word the value is, isn't one.)
                    foreach (var (key, child) in obj)
                        if (key is not ("$kind" or "Vocabulary"))
                            Walk(child, vocab);
                    break;
                case JsonArray array:
                    foreach (var child in array)
                        Walk(child, vocabulary);
                    break;
                case JsonValue value when value.GetValueKind() == JsonValueKind.String:
                    var text = value.GetValue<string>();
                    if (kind == ColorWord)
                        found.UnionWith(ColorsListed(text));
                    else if (kind == BasicLandTypeWord && _basicLandWords.FirstOrDefault(x => text.Equals(x, StringComparison.OrdinalIgnoreCase) || text.Equals(x + "walk", StringComparison.OrdinalIgnoreCase)) is { } land)
                        found.Add(land);
                    else if (kind == CreatureTypeWord && vocabulary == "CreatureType")
                        found.Add(text);
                    break;
            }
        }
        // Each ability as written in the IR; one an expanded keyword built of the engine's own nodes (crew's TapCreaturesWithPower)
        // has no IR form, and its words are the keyword's, found through the card's lines and subtypes.
        foreach (var ability in card.Abilities)
        {
            JsonNode node;
            try { node = JsonSerializer.SerializeToNode(ability, IrJson.Options); }
            catch (NotSupportedException) { continue; }
            Walk(node, null);
        }
        if (kind == BasicLandTypeWord)
            found.UnionWith(card.Subtypes.Where(x => _basicLandWords.Contains(x)));
        if (kind == CreatureTypeWord && (card.Types.Contains("Creature") || card.Types.Contains("Kindred")))
            found.UnionWith(card.Subtypes);
        return found.Select(x => kind == ColorWord || kind == BasicLandTypeWord ? Capitalized(x) : x).Distinct().Order(StringComparer.Ordinal).ToImmutableList();
    }

    static string Capitalized(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    /// <summary>A word replaced by another as the original was written: "black" by "blue", "Black" by "Blue", "Swampwalk" by "Islandwalk".</summary>
    static string Replaced(string text, string from, string to, string kind)
    {
        string Cased(string word) => text.Length > 0 && char.IsLower(text[0]) ? word.ToLowerInvariant() : word;
        if (text.Equals(from, kind == CreatureTypeWord ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase))
            return Cased(to);
        if (kind == BasicLandTypeWord && text.Equals(from + "walk", StringComparison.OrdinalIgnoreCase))
            return Cased(to + "walk");
        if (kind == ColorWord && ColorsListed(text).Contains(from, StringComparer.OrdinalIgnoreCase))
            return System.Text.RegularExpressions.Regex.Replace(text, $@"\b{from}\b", x => char.IsLower(x.Value[0]) ? to.ToLowerInvariant() : Capitalized(to), System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return null;
    }

    /// <summary>
    /// The color words a text is made of: one of them, or several in a list, as in the "black and from red" a creature has protection
    /// from (Auriok Champion). None for a text that says anything else, such as a name.
    /// </summary>
    static ImmutableList<string> ColorsListed(string text)
    {
        var words = text.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        return words.All(x => x is "and" or "or" or "from" || _colorWords.Contains(x, StringComparer.OrdinalIgnoreCase))
            ? words.Where(x => _colorWords.Contains(x, StringComparer.OrdinalIgnoreCase)).ToImmutableList() : [];
    }

    /// <summary>The effects (or abilities) with every <paramref name="from"/> word of <paramref name="kind"/> replaced by <paramref name="to"/>.</summary>
    static ImmutableList<T> WithWordReplaced<T>(IEnumerable<T> nodes, string from, string to, string kind) where T : IrNode
    {
        var root = JsonSerializer.SerializeToNode(nodes.ToList(), IrJson.Options);
        void Walk(JsonNode node)
        {
            switch (node)
            {
                case JsonObject obj:
                    foreach (var key in obj.Select(x => x.Key).ToList())
                        if (obj[key] is JsonValue value && value.GetValueKind() == JsonValueKind.String && key != "$kind" && key != "Vocabulary" && Replaced(value.GetValue<string>(), from, to, kind) is { } replaced)
                            obj[key] = replaced;
                        else if (obj[key] is { } child)
                            Walk(child);
                    break;
                case JsonArray array:
                    for (var i = 0; i < array.Count; i++)
                        if (array[i] is JsonValue value && value.GetValueKind() == JsonValueKind.String && Replaced(value.GetValue<string>(), from, to, kind) is { } replaced)
                            array[i] = replaced;
                        else if (array[i] is { } child)
                            Walk(child);
                    break;
            }
        }
        Walk(root);
        return root.Deserialize<List<T>>(IrJson.Options).ToImmutableList();
    }

    /// <summary>A card with its text changed: abilities, keywords, and (for types) its type line's subtypes.</summary>
    public static CardDefinition WithTextChanged(CardDefinition card, string from, string to, string kind)
    {
        var abilities = WithWordReplaced(card.Abilities, from, to, kind);
        ImmutableHashSet<string> KeywordsOf(IEnumerable<Ability> of) => of.OfType<KeywordLine>().SelectMany(x => x.Keywords).SelectMany(KeywordAbilities.NamesOf).ToImmutableHashSet();
        var keywords = card.Keywords.Except(KeywordsOf(card.Abilities)).Union(KeywordsOf(abilities));
        var subtypes = kind is BasicLandTypeWord or CreatureTypeWord && card.Subtypes.Contains(from) ? card.Subtypes.Remove(from).Add(to) : card.Subtypes;
        return card with { Abilities = abilities, Keywords = keywords, Subtypes = subtypes };
    }

    /// <summary>What a card's words are as a spell under the standing changes of color words, by the change.</summary>
    readonly Dictionary<(CardDefinition Card, string To), CardDefinition> _worded = new(ReferenceKeys.Instance);

    sealed class ReferenceKeys : IEqualityComparer<(CardDefinition Card, string To)>
    {
        public static readonly ReferenceKeys Instance = new();
        public bool Equals((CardDefinition Card, string To) x, (CardDefinition Card, string To) y) => ReferenceEquals(x.Card, y.Card) && x.To == y.To;
        public int GetHashCode((CardDefinition Card, string To) x) => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(x.Card), x.To);
    }

    (IEnumerable<GameObject> Of, ImmutableList<string> To) _colorsNamed = (null, []);

    /// <summary>
    /// <paramref name="card"/> as the spell it will be when it is cast, with the color words in its text changed as they are for every spell (Swirl
    /// the Mists): it is one on the stack before its targets are chosen (601.2a, 601.2c), so Doom Blade under "red" is aimed at a nonred creature.
    /// </summary>
    CardDefinition AsWorded(CardDefinition card)
    {
        if (!ReferenceEquals(_colorsNamed.Of, State.Battlefield))
            _colorsNamed = (State.Battlefield, [.. State.Battlefield.Where(x => CardFacts.Of(x.Card).ChangesWords).Select(x => Colors.OfName(x.Chosen("Color") ?? "")).Where(x => x is not null).Select(x => x.Value.ToString())]);
        foreach (var to in _colorsNamed.To)
        {
            if (!_worded.TryGetValue((card, to), out var worded))
            {
                worded = WordsIn(card, ColorWord).Where(x => x != to).Aggregate(card, (said, word) => WithTextChanged(said, word, to, ColorWord));
                _worded[(card, to)] = _worded[(worded, to)] = worded;
            }
            card = worded;
        }
        return card;
    }

    /// <summary>The cards already as a standing text change makes them, by source and word: those it changed and those with nothing to change.</summary>
    readonly Dictionary<(ObjectId Source, string To), HashSet<CardDefinition>> _textSettled = [];

    /// <summary>
    /// "All instances of color words in the text of spells and permanents are changed to the chosen color word": each spell and
    /// permanent not already so is rewritten, a copy of its rewritten self for as long as the source stays on the battlefield
    /// (ended by <see cref="EndLapsedCopies"/>); one entering or cast later is rewritten as it does. True when one was.
    /// </summary>
    bool ApplyStandingTextChanges()
    {
        GiveNames();
        return ApplyStandingColorWords();
    }

    /// <summary>The names statics give a permanent, kept on it as they stand: the one name it has instead, or "+" and those it has besides, "|" between them.</summary>
    public const string GivenNames = "GivenNames";

    internal static IEnumerable<NameGiven> NamesGiven(IEnumerable<Ability> abilities) =>
        abilities.OfType<StaticAbility>().SelectMany(x => x.Effect is Sequence several ? several.Steps : [x.Effect]).OfType<NameGiven>();

    void GiveNames()
    {
        var givers = State.Battlefield.Where(x => CardFacts.Of(x.Card).GivesNames).ToList();
        if (givers.Count == 0 && !State.Battlefield.Any(x => x.Chosen(GivenNames) is { Length: > 0 }))
            return;
        Dictionary<ObjectId, string> names = [];
        foreach (var giver in givers)
            foreach (var gives in NamesGiven(Characteristics.AbilitiesOf(State, giver)))
                foreach (var id in Resolver.Objects(gives.Objects, EffectContext.Snapshot(State, giver.Controller, giver.Id)))
                    if (gives.AllNonlegendaryCreatures)
                        names[id] = names.TryGetValue(id, out var had) && had[0] != '+' ? had : "+" + string.Join("|", NonlegendaryCreatureNames());
                    else if (gives.Name is { Length: > 0 } said)
                        names[id] = said;
                    else if (giver.Chosen("CardName") is { Length: > 0 } chosen)
                        names[id] = chosen;
        foreach (var obj in State.Battlefield.ToList())
            if ((obj.Chosen(GivenNames) ?? "") != names.GetValueOrDefault(obj.Id, ""))
                Emit(new ChoiceRecorded(obj.Id, GivenNames, names.GetValueOrDefault(obj.Id, "")));
    }

    /// <summary>The names of nonlegendary creature cards that anything in this game could ask about: those of its cards, and those chosen.</summary>
    IEnumerable<string> NonlegendaryCreatureNames()
    {
        static bool Fits(CardDefinition card) => card is { IsCreature: true } && !card.Supertypes.Contains("Legendary") && !string.IsNullOrEmpty(card.Name);
        return State.All.Where(x => !x.IsToken).Select(x => x.FrontFace ?? x.Card).Where(Fits).Select(x => x.Name.Split(" // ")[0])
            .Concat(State.All.Select(x => x.Chosen("CardName")).Where(x => !string.IsNullOrEmpty(x) && Fits(CardNamed?.Invoke(x))))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal);
    }

    bool ApplyStandingColorWords()
    {
        var changed = false;
        foreach (var source in State.Battlefield.Where(x => CardFacts.Of(x.Card).ChangesWords).ToList())
        {
            if (Colors.OfName(source.Chosen("Color") ?? "") is not { } color)
                continue;
            var to = color.ToString();
            if (!_textSettled.TryGetValue((source.Id, to), out var settled))
                _textSettled[(source.Id, to)] = settled = new HashSet<CardDefinition>(ReferenceEqualityComparer.Instance);
            var spells = State.Stack.Where(x => x.Spell is not null).Select(x => x.Spell.Value).ToHashSet();
            foreach (var obj in State.All.Where(x => x.Zone == Zone.Battlefield || x.Zone == Zone.Stack && spells.Contains(x.Id)).ToList())
            {
                if (settled.Contains(obj.Card))
                    continue;
                var words = WordsIn(obj.Card, ColorWord).Where(x => x != to).ToList();
                if (words.Count == 0)
                {
                    settled.Add(obj.Card);
                    continue;
                }
                var card = obj.Card;
                foreach (var word in words)
                    card = WithTextChanged(card, word, to, ColorWord);
                settled.Add(card);
                Emit(new BecameCopy(obj.Id, card, null, new CopyLayer(null, Source: source.Id, SourceController: source.Controller, SourceZoneChanges: source.ZoneChangeCount)));
                if (obj.Zone == Zone.Stack && State.Stack.LastOrDefault(x => x.Spell == obj.Id) is { } item)
                {
                    var effects = item.Effects;
                    foreach (var word in words)
                        effects = WithWordReplaced(effects, word, to, ColorWord);
                    Emit(new StackEffectsChanged(item.Id, effects));
                }
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>Changes the text of <paramref name="id"/>, a permanent or a spell, until <paramref name="untilTurn"/> (indefinitely when null).</summary>
    public void ChangeText(ObjectId id, string from, string to, string kind, int? untilTurn)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield or Zone.Stack } obj)
            return;
        Emit(new BecameCopy(id, WithTextChanged(obj.Card, from, to, kind), untilTurn));
        if (obj.Zone == Zone.Stack && State.Stack.LastOrDefault(x => x.Spell == id) is { } item)
            Emit(new StackEffectsChanged(item.Id, WithWordReplaced(item.Effects, from, to, kind)));
    }
}
