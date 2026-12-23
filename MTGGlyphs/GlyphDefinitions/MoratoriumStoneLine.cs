namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Moratorium Stone, held whole with what it means.</summary>
/// <exampledoc>Moratorium Stone</exampledoc>
[WholeLine]
public class MoratoriumStoneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{w}{b}, {t}, sacrifice this artifact: exile target nonland card from a graveyard, all other cards from graveyards with the same name as that card, and all permanents with that name"];

    // Exile target nonland card from a graveyard, all other cards from graveyards with its name and all permanents with that name: Maelstrom Pulse's union, all chosen before any moves.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{w}", "{b}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        new Ir.Exile(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [Not(CardType.Land)], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                        Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that card", "card"))],
                            Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                        Binding: "#2"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Permanent],
                            With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that card", "card"))]),
                        Binding: "#3")])));
}
