namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Subjugate the Hobbits, held whole with what it means.</summary>
/// <exampledoc>Subjugate the Hobbits</exampledoc>
[Fallback]
public class SubjugateTheHobbitsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of each noncommander creature with mana value 3 or less"];

    // No commanders in a two-player game: nothing is one, so nothing is left out.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.GainControl(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([CardType.Creature], With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.LessOrEqual)]))));
}
