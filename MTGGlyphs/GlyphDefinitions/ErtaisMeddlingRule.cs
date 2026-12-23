namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ertai's Meddling, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ertai's Meddling</exampledoc>
[Fallback]
public class ErtaisMeddlingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target spell's controller exiles it with x delay counters on it"];

    // The exiled spell loses a delay counter each of its owner's upkeeps and is cast free with none left.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1"),
                WithCounters: new("delay", new Ir.Variable("X"))),
            new Ir.Lasting(
                new Ir.Delayed(
                    new Ir.PhaseEvent(
                        new(
                            "Upkeep",
                            "Beginning",
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "it")))),
                    new Ir.Conditional(
                        new Ir.IsInZone(new Ir.Reference(null, "it"), new("Exile", State: "Exiled")),
                        Steps(
                            new Ir.RemoveCounters(new Ir.Reference(null, "it"), new("delay", 1)),
                            new Ir.Conditional(
                                new Ir.HasCountersCondition(new Ir.Reference(null, "it"), new("delay", 0), Tense: "Has"),
                                new Ir.PlayCard(
                                    new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "it")),
                                    new Ir.Reference(null, "it"),
                                    Free: true))))),
                new Ir.RestOfGame())));
}
