namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gaea's Balance, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Gaea's Balance</exampledoc>
[Fallback]
public class GaeasBalanceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for a land card of each basic land type, put those cards onto the battlefield, then shuffle"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], [LandType.Plains], Zone: new("Library")), 1),
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], [LandType.Island], Zone: new("Library")), 1),
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], [LandType.Swamp], Zone: new("Library")), 1),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [LandType.Mountain], Zone: new("Library")),
                    1),
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], [LandType.Forest], Zone: new("Library")), 1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield")),
            Ending: new Ir.Shuffle()));
}
