namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Missy, held whole with what it means.</summary>
/// <exampledoc>Missy</exampledoc>
[WholeLine]
public class MissyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another nonartifact creature dies, return it to the battlefield under your control face down and tapped. it's a 2/2 cyberman artifact creature"];

    // Face down as a Cyberman.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], [Not(CardType.Artifact)]),
                Other: true,
                Binding: "#1"),
            ["Dies"]),
        Steps(
            new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Battlefield"), true, You, ["FaceDown"]),
            new Ir.Animate(
                new Ir.Reference("#1", "it"),
                2,
                2,
                Subtypes: ["Cyberman"],
                Types: ["Artifact", "Creature"],
                Duration: new Ir.While(new Ir.ObjectIs(new Ir.Reference("#1", "it"), [PermanentDesignation.FaceDown], Tense: "Is")))));
}
