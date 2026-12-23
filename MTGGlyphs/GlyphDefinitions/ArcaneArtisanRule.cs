namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Arcane Artisan, held whole with what it means.</summary>
/// <exampledoc>Arcane Artisan</exampledoc>
[Fallback]
public class ArcaneArtisanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature leaves the battlefield, exile all tokens created with it at the beginning of the next end step"];

    // Dual Nature's exile of all tokens created with it, at the beginning of the next end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([TokenWord.Token], With: [new Ir.Related(Ir.Relation.CreatedWith, ThisCard)])))));
}
