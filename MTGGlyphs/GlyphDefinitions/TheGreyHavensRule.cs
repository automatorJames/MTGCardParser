namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Grey Havens, held whole with what it means.</summary>
/// <exampledoc>The Grey Havens</exampledoc>
[Fallback]
public class TheGreyHavensRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add one mana of any color among legendary creature cards in your graveyard"];

    // Any color among legendary creature cards in your graveyard.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.AddMana(
            [
                new Ir.ManaChoice(
                    1,
                    "AnyColorAmong",
                    Producer: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [Supertype.Legendary, CardType.Creature], Zone: new("Graveyard", You)),
                        Binding: "#1"))]));
}
