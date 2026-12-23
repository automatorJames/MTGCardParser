namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Oviya, Automech Artisan, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Oviya, Automech Artisan</exampledoc>
[Fallback]
public class OviyaAutomechArtisanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature that's attacking one of your opponents has trample"];

    // 'attacking one of your opponents' written as attacking.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [CombatState.Attacking])),
            Keywords: [new("Trample")]));
}
