namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gaze of Pain, held whole with what it means.</summary>
/// <exampledoc>Gaze of Pain</exampledoc>
[WholeLine]
public class GazeOfPainLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, whenever a creature you control attacks and isn't blocked, you may choose to have it deal damage equal to its power to a target creature. if you do, it assigns no combat damage this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            new Ir.Delayed(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    ["AttacksAndIsntBlocked"]),
                Steps(
                    new Ir.Optional(
                        new Ir.DealDamage(
                            new Ir.Reference("#1", "it", "creature"),
                            [
                                new(
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "its", "creature"), "Power"),
                                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"))]),
                        You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.AssignsNoCombatDamage(new Ir.Reference("#1", "it", "creature"), new Ir.ThisTurn())))),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
