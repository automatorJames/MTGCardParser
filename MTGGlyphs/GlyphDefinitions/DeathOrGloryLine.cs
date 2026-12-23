namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Death or Glory, held whole with what it means.</summary>
/// <exampledoc>Death or Glory</exampledoc>
[WholeLine]
public class DeathOrGloryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["separate all creature cards in your graveyard into two piles. exile the pile of an opponent's choice and return the other to the battlefield"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                    Binding: "#1"),
                2,
                By: You),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.AnyOpponent))]),
                    1)),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Battlefield"))));
}
