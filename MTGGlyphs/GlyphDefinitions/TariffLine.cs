namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tariff, held whole with what it means.</summary>
/// <exampledoc>Tariff</exampledoc>
[WholeLine]
public class TariffLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player sacrifices the creature they control with the greatest mana value unless they pay that creature's mana cost. if two or more creatures a player controls are tied for greatest, that player chooses one"];

    // Each player sacrifices the creature they control with greatest mana value unless they pay its mana cost.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.ChooseCards(
                    You,
                    1,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasExtreme("ManaValue", "Greatest")]),
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))),
                new Ir.UnlessPaid(
                    new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature]))),
                    new(new Ir.PayManaCostOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature]))), You)))));
}
