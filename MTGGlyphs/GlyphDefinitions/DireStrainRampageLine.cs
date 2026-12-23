namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dire-Strain Rampage, held whole with what it means.</summary>
/// <exampledoc>Dire-Strain Rampage</exampledoc>
[WholeLine]
public class DireStrainRampageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target artifact, enchantment, or land. if a land was destroyed this way, its controller may search their library for up to two basic land cards, put them onto the battlefield tapped, then shuffle. otherwise, its controller may search their library for a basic land card, put it onto the battlefield tapped, then shuffle"];

    // Its controller may search for two basic lands if a land was destroyed, else one; tapped, then shuffle.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Artifact, CardType.Enchantment, CardType.Land]),
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land])), "Destroyed"),
                new Ir.SearchLibrary(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                            2,
                            true)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true),
                    Ending: new Ir.Shuffle(),
                    Optional: true),
                new Ir.SearchLibrary(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                            1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true),
                    Ending: new Ir.Shuffle(),
                    Optional: true))));
}
