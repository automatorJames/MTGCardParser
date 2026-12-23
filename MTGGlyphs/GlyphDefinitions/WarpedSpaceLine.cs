namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Warped Space, held whole with what it means.</summary>
/// <exampledoc>Warped Space</exampledoc>
[WholeLine]
public class WarpedSpaceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["once each turn, you may pay {0} rather than pay the mana cost for a spell you cast from exile"];

    // {0} for a spell cast from exile, once each turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.AlternativeCost(
                new Ir.PayMana(["{0}"]),
                "Mana",
                If: new Ir.IsInZone(ThisCard, new("Exile")),
                Spells: new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.CastBy(You, "Cast")]))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true)]);
}
