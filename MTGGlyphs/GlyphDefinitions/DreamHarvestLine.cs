namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dream Harvest, held whole with what it means.</summary>
/// <exampledoc>Dream Harvest</exampledoc>
[WholeLine]
public class DreamHarvestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent exiles cards from the top of their library until they have exiled cards with total mana value 5 or greater this way. until end of turn, you may cast cards exiled this way without paying their mana costs"];

    // Each opponent's cards in turn, the total counted per player (RevealUntil); cast, so lands among them aren't playable.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.RevealUntil(
                    Player(Ir.PlayerKind.EachOpponent),
                    "Exile",
                    new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                    new Ir.PlayerAction(
                        Player(Ir.PlayerKind.ThatPlayer),
                        "Exile",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.CharacteristicBound(["ManaValue"], 5, Ir.Comparison.GreaterOrEqual, true)]))))),
            new Ir.SpellAbility(
                new Ir.Lasting(
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay, Not(CardType.Land)])),
                            Free: true),
                        You),
                    new Ir.UntilPhase(new("EndOfTurn"))))]);
}
