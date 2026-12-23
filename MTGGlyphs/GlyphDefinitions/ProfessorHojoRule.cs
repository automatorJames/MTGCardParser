namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Professor Hojo, held whole with what it means.</summary>
/// <exampledoc>Professor Hojo</exampledoc>
[Fallback]
public class ProfessorHojoRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first activated ability you activate during your turn that targets a creature you control costs {2} less to activate"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Ability],
                    [SpellOrdinal.First, SpellTurnScope.EachTurn],
                    new(You, "Activate"),
                    [new Ir.Targeting(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)))])),
            new(["{2}"]),
            "Less",
            "Activate",
            Condition: new Ir.ItsPhase(new("Turn", Whose: You))));
}
