namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jaya's Phoenix, held whole with what it means.</summary>
/// <exampledoc>Jaya's Phoenix</exampledoc>
[WholeLine]
public class JayasPhoenixLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player or planeswalker, copy the next loyalty ability you activate this turn when you activate it. you may choose new targets for the copy"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayerOrPlaneswalker"]),
        new Ir.Delayed(
            new Ir.PlayerAction(
                You,
                "Activate",
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Ability], [AbilityKindWord.Loyalty]), Binding: "#1"),
                NextThisTurn: true),
            new Ir.CopySpell(new Ir.Reference("#1", "that ability"), NewTargets: true)));
}
