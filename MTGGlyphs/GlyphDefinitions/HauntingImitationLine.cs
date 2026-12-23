namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Haunting Imitation, held whole with what it means.</summary>
/// <exampledoc>Haunting Imitation</exampledoc>
[WholeLine]
public class HauntingImitationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player reveals the top card of their library. for each creature card revealed this way, create a token that's a copy of that card, except it's 1/1, it's a spirit in addition to its other types, and it has flying. if no creature cards were revealed this way, return ", Nib.This, " to its owner's hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                    1)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([Ir.ObjectKind.Card], [CardType.Creature, Ir.AffectedThisWay.RevealedThisWay]))),
                    Ir.Comparison.Equal,
                    0),
                new Ir.ChangeZone(ThisCard, new("Hand", You)),
                new Ir.ForEachOf(
                    new Ir.CreateTokens(
                        new Ir.TokenCopy(
                            new Ir.Reference(null, "it"),
                            Exceptions: [
                                new Ir.Animate(new Ir.Reference(null, "it"), 1, 1, Subtypes: ["Spirit"], InAddition: true),
                                new Ir.Pump(new Ir.Reference(null, "it"), Keywords: [new("Flying")])]),
                        new Ir.Special("OneOrMore")),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([Ir.ObjectKind.Card], [CardType.Creature, Ir.AffectedThisWay.RevealedThisWay])))))));
}
