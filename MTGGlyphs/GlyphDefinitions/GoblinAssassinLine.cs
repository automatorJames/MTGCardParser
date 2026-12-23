namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Goblin Assassin, held whole with what it means.</summary>
/// <exampledoc>Goblin Assassin</exampledoc>
[WholeLine]
public class GoblinAssassinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature or another goblin enters, each player flips a coin. each player whose coin comes up tails sacrifices a creature of their choice"];

    // Each player in turn flips, and sacrifices a creature of their choice on tails.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.Union(
                [ThisCard, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Goblin]), Other: true)],
                Ir.Connective.Or),
            ["EntersTheBattlefield"]),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.FlipCoin(You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "LostFlip"),
                    new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])))))));
}
