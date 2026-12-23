namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Witch-king of Angmar, held whole with what it means.</summary>
/// <exampledoc>Witch-king of Angmar</exampledoc>
[WholeLine]
public class WitchKingOfAngmarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures deal combat damage to you, each opponent sacrifices a creature of their choice that dealt combat damage to you this turn. the ring tempts you"];

    // As Giltspire Avenger, combat damage.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), new Ir.Special("OneOrMore")),
            ["DealsCombatDamageToYou"]),
        Steps(
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [CardType.Creature],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["DealtCombatDamageToYou"]), "ThisTurn"))]))),
            new Ir.KeywordAction([new("TheRingTemptsYou")])));
}
