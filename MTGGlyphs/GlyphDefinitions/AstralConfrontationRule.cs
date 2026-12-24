namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Astral Confrontation, held whole with what it means.</summary>
/// <exampledoc>Astral Confrontation</exampledoc>
[Fallback]
public class AstralConfrontationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {1} less to cast for each opponent you're attacking"];

    // The one opponent, attacked themself: a creature attacking their planeswalker isn't attacking them (508.6).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            ThisCard,
            new(["{1}"]),
            "Less",
            "Cast",
            Condition: new Ir.ThereAre(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl, With: [new Ir.InCombatWith(Player(Ir.PlayerKind.AnyOpponent), "Attacking")])))));
}
