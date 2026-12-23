namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Gollum, Obsessed Stalker, held whole with what it means.</summary>
/// <exampledoc>Gollum, Obsessed Stalker</exampledoc>
[Fallback]
public class GollumObsessedStalkerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, each opponent dealt combat damage this game by a creature named ", Nib.This, " loses life equal to the amount of life you gained this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Happened(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.Named("Gollum, Obsessed Stalker")])),
                    ["DealsCombatDamageToAnOpponent"]),
                "ThisGame"),
            new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), new Ir.DamageOrLifeTotal("Life", "Gained", You, "ThisTurn"))));
}
