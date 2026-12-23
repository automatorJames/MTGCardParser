namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Legion Angel, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Legion Angel</exampledoc>
[Dependent]
public class LegionAngelEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may reveal a card you own named", Nib.This, "from outside the game and put it into your hand"];

    public Ir.IrNode Means => new Ir.Optional(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Distinction.NamedThis], new(You, "Own"), Zone: new("OutsideTheGame")),
                    1,
                    Binding: "#1")),
            new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Hand", You))),
        You);
}
