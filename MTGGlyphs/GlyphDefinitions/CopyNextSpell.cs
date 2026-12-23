namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell to be cast yet, copied when it is: "copy the next instant or sorcery spell with mana value 2 or less you cast this turn when you cast it".</summary>
/// <exampledoc>Sea Gate Stormcaller</exampledoc>
/// <examplecapture>copy the next spell you cast this turn when you cast it</examplecapture>
public class CopyNextSpell : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["copy the next", Prop(Spell), "when you cast it"];

    public SpellsCast Spell { get; set; }
}
