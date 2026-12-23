namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Optimus Prime, Hero, held whole with what it means.</summary>
/// <exampledoc>Optimus Prime, Hero // Optimus Prime, Autobot Leader</exampledoc>
[Fallback]
public class OptimusPrimeHeroRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when optimus prime dies, return it to the battlefield converted under its owner's control"];

    // Converted is transformed.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.ChangeZone(
            ThisCard,
            new("Battlefield"),
            UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard),
            States: ["Transformed"]));
}
