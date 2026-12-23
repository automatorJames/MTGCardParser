namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Geralf, the Fleshwright, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Geralf, the Fleshwright</exampledoc>
[Fallback]
public class GeralfTheFleshwrightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell during your turn other than your first spell that turn, create a 2/2 blue and black zombie rogue creature token"];

    // Any spell of yours after the first, on your own turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], [Not(SpellOrdinal.First), SpellCountPeriod.EachTurn]))),
        new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Zombie", "Rogue"], ["Blue", "Black"], 2, 2, Keywords: []), 1),
        new Ir.ItsPhase(new("Turn", Whose: You)));
}
