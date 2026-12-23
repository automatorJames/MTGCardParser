namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Harsh Mentor, held whole with what it means.</summary>
/// <exampledoc>Harsh Mentor</exampledoc>
[WholeLine]
public class HarshMentorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent activates an ability of an artifact, creature, or land on the battlefield, if it isn't a mana ability, this creature deals 2 damage to that player"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            new Ir.PlayerSelector(Ir.PlayerKind.AnyOpponent, Binding: "#1"),
            "Activate",
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Ability],
                    [Not(AbilityKindWord.Mana)],
                    With: [
                        new Ir.Related(
                            Ir.Relation.AbilityOf,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CardType.Artifact, CardType.Creature, CardType.Land], Zone: new("Battlefield"))))]))),
        new Ir.DealDamage(ThisCard, [new(2, new Ir.Reference("#1", "that player"))]));
}
