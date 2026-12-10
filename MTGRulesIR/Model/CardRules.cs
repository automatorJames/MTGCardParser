using System.Text.Json.Serialization;

namespace MTGRulesIR.Model;

/// <summary>
/// One card's rules, lowered: one <see cref="LineRules"/> per line of its text, and for a two-faced card the back face's
/// rules as a card of their own (named by the back face, so "{this}" and line overrides are the back face's), under
/// <see cref="Back"/>. A card whose text has words in square brackets that one way of casting it removes is lowered a
/// second time without them, under <see cref="Cleaved"/>; that reading is no face and isn't counted with the card's lines.
/// </summary>
public sealed record CardRules(string Name, string Types, IReadOnlyList<LineRules> Lines, CardInfo Info = null, CardRules Back = null, CardRules Cleaved = null)
{
    /// <summary>Whether every line of every face lowered without an opaque node.</summary>
    public bool FullyLowered => AllLines.All(x => x.FullyLowered);

    /// <summary>Whether every line of every face is engine-closed (see <see cref="LineRules.EngineClosed"/>).</summary>
    public bool EngineClosed => AllLines.All(x => x.EngineClosed);

    /// <summary>This face and the back face, where there is one.</summary>
    [JsonIgnore]
    public IEnumerable<CardRules> Faces => Back is null ? [this] : [this, Back];

    /// <summary>
    /// The faces whose lines the corpus counts as this card's: every face but a meld card's back. That face is the melded
    /// permanent both halves of the pair share ("Brisela, Voice of Nightmares" under Gisela and under Bruna), a card of its
    /// own in the corpus whose lines are counted under its own name.
    /// </summary>
    [JsonIgnore]
    public IEnumerable<CardRules> CountedFaces => IsMeldHalf ? [this] : Faces;

    /// <summary>Whether this is half of a meld pair, whose back face is the permanent it melds into (the lowering marks it with the Meld keyword).</summary>
    [JsonIgnore]
    public bool IsMeldHalf => Back is not null && Info?.Keywords?.Any(x => x.Equals("Meld", StringComparison.OrdinalIgnoreCase)) == true;

    /// <summary>The lines of every face.</summary>
    [JsonIgnore]
    public IEnumerable<LineRules> AllLines => Faces.SelectMany(x => x.Lines);
}

/// <summary>
/// One line of a card's text, lowered: the abilities it states (one per top-level glyph, in text order), the glyph
/// types of whatever in them stayed opaque - empty when the line is fully lowered - and the open slots (see
/// <see cref="Lowering.OpenSlots"/>): untyped slots holding a node, and placeholders, each named
/// <c>Record.Property</c> - empty when the line is engine-closed. <see cref="Reminders"/> are the indexes of the abilities
/// that were lowered from text in parentheses: reminder text, which restates a rule and is no ability of the card's own
/// (and is not counted in <see cref="Opaque"/> or <see cref="Open"/>). It is given, if empty, for every line whose text
/// has parentheses; null on such a line means a lowering from before the indexes were kept.
/// </summary>
public sealed record LineRules(int Line, string Text, IReadOnlyList<Ability> Abilities, IReadOnlyList<string> Opaque, IReadOnlyList<string> Open = null, IReadOnlyList<int> Reminders = null)
{
    public bool FullyLowered => Opaque.Count == 0;

    /// <summary>
    /// Whether the engine could act on this line without reading text or guessing: nothing opaque, nothing in an
    /// untyped slot, no placeholder. Fully lowered is the structural measure; this is the stricter, semantic one.
    /// </summary>
    public bool EngineClosed => FullyLowered && (Open?.Count ?? 0) == 0;
}

/// <summary>
/// What a card is besides its text, as the database gives it: mana cost ("{1}{G}"), supertypes, subtypes, power,
/// toughness, loyalty and a battle's defense as printed (so "*" and "X" survive), and the keywords the database lists for it.
/// </summary>
public sealed record CardInfo(string ManaCost = null, string Supertypes = null, string Subtypes = null, string Power = null, string Toughness = null, string Loyalty = null, IReadOnlyList<string> Keywords = null, string Colors = null, string Defense = null);
