namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kitesail Skirmisher, held whole with what it means.</summary>
/// <exampledoc>Kitesail Skirmisher</exampledoc>
[Fallback]
public class KitesailSkirmisherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, another target creature attacking the same player or planeswalker gains flying until end of turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], [new("AttackingTheSame", Vocabulary: "CombatState")]),
                Other: true),
            Keywords: [new("Flying")],
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
