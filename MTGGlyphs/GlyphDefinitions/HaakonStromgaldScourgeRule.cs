namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Haakon, Stromgald Scourge, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Haakon, Stromgald Scourge</exampledoc>
[Fallback]
public class HaakonStromgaldScourgeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast this card from your graveyard, but not from anywhere else"];

    // 'not from anywhere else' written as a hand restriction.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(new Ir.MayPlayFrom(You, [new("Cast", ThisCard)], new("Graveyard", You))),
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    You,
                    "Cast",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [Ir.Distinction.NamedThis], Zone: new("Hand", You)))))]);
}
