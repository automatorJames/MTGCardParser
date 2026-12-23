namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player casting a spell, as one of the events of an <see cref="EitherTrigger"/>: "a player casts a spell", "you cast a spell from anywhere other than your hand".</summary>
/// <exampledoc>Norin the Wary</exampledoc>
/// <examplecapture>a player casts a spell</examplecapture>
[Dependent]
[TokenizationOrder(-1)]
public class PlayerCasts : Glyph
{
    public override Nib[] Nibs => [Prop(Caster), Prop(Verb), Prop(Spell), Prop(Narrowed)];

    public WhichPlayer Caster { get; set; }

    public CastVerb Verb { get; set; }

    public OneOf<IndefiniteSpell, NthSpellThisTurn> Spell { get; set; }

    [Optional]
    public SpellNarrowing Narrowed { get; set; }
}
