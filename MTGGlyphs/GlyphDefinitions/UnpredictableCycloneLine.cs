namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Unpredictable Cyclone, held whole with what it means.</summary>
/// <exampledoc>Unpredictable Cyclone</exampledoc>
[WholeLine]
public class UnpredictableCycloneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a cycling ability of another nonland card would cause you to draw a card, instead exile cards from the top of your library until you exile a card that shares a card type with the cycled card. you may cast that card without paying its mana cost. then put the exiled cards that weren't cast this way on the bottom of your library in a random order"];

    // Draw replacement when a cycling ability of another nonland card causes you to draw (Game.ReplaceDraw binds #cycled); exiles until sharing a card type, may cast free, bottoms the rest still in exile.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.Draw(You, 1), new Ir.DrawCircumstance("CyclingAnotherNonland")),
            Steps(
                new Ir.RevealUntil(
                    You,
                    "Exile",
                    new("Library", You),
                    new Ir.PlayerAction(
                        You,
                        "Exile",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#cycled", "the cycled card"))])))),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference(null, "that card"), Free: true), You),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay], Zone: new("Exile"))),
                    new("Library", You, "Bottom")))));
}
