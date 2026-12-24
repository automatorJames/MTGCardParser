namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Charmed Griffin, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Charmed Griffin</exampledoc>
[Dependent]
public class CharmedGriffinEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each other player may put an artifact or enchantment card onto the battlefield from their hand"];

    public Ir.IrNode Means => new Ir.Optional(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachOtherPlayer),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Enchantment])],
                        Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer)))),
                new("Battlefield"))),
        Player(Ir.PlayerKind.EachOtherPlayer));
}
