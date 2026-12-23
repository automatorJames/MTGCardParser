namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player whose creatures can't attack: "each opponent who cast a spell this turn can't attack with creatures".</summary>
/// <exampledoc>Angelic Arbiter</exampledoc>
/// <examplecapture>can't attack with creatures</examplecapture>
[Dependent]
public class CantAttackWithCreatures : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["can't attack with creatures"];

}
