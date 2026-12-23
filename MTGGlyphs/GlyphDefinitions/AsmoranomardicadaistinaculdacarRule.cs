namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Asmoranomardicadaistinaculdacar, held whole with what it means.</summary>
/// <exampledoc>Asmoranomardicadaistinaculdacar</exampledoc>
[Fallback]
public class AsmoranomardicadaistinaculdacarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as you've discarded a card this turn, you may pay {b/r} to cast this spell"];

    // As Archive Trap.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.Happened(new Ir.PlayerAction(You, "Discarded"), "ThisTurn"),
            new Ir.AlternativeCostOffer(new(new Ir.PayMana(["{b/r}"]), "ThisSpellsManaCost"))));
}
