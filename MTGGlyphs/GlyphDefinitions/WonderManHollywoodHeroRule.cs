namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wonder Man, Hollywood Hero, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wonder Man, Hollywood Hero</exampledoc>
[Fallback]
public class WonderManHollywoodHeroRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each power-up ability of permanents you control can be activated an additional time"];

    // Each power-up ability of permanents you control can be activated an additional time.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.ActivateTwice(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Ability],
                    [AbilityWord.PowerUp],
                    With: [
                        new Ir.Related(
                            Ir.Relation.AbilityOf,
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: YouControl)))]))));
}
