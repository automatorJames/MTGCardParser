namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Descendants' Fury, held whole with what it means.</summary>
/// <exampledoc>Descendants' Fury</exampledoc>
[WholeLine]
public class DescendantsFuryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures you control deal combat damage to a player, you may sacrifice one of them. if you do, reveal cards from the top of your library until you reveal a creature card that shares a creature type with the sacrificed creature. put that card onto the battlefield and the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Optional(
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]))),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Reveal",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [CardType.Creature],
                                    With: [
                                        new Ir.SharesCharacteristic(
                                            "CreatureType",
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Those,
                                                new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay])))])))),
                    new Ir.ChangeZone(new Ir.Reference(null, "that card"), new("Battlefield")),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Bottom", "RandomOrder"))))));
}
