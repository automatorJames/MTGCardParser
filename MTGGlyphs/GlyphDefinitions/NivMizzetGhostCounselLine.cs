namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Niv-Mizzet, Ghost Counsel, held whole with what it means.</summary>
/// <exampledoc>Niv-Mizzet, Ghost Counsel</exampledoc>
[WholeLine]
public class NivMizzetGhostCounselLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you gain life, you may pay that much life. if you do, draw that many cards"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "GainsLife"),
        Steps(
            new Ir.LetVariable(
                new Ir.Optional(new Ir.PayCost(new Ir.PayLife(new Ir.Variable("X")), You), You),
                "X",
                new Ir.DamageOrLifeTotal("Life", "Gained", You)),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Draw(You, new Ir.Variable("X")))));
}
