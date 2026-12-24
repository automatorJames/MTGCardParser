namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Equipoise, held whole with what it means.</summary>
/// <exampledoc>Equipoise</exampledoc>
[WholeLine]
public class EquipoiseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, for each land target player controls in excess of the number you control, choose a land that player controls, then the chosen permanents phase out. repeat this process for artifacts and creatures. (while they're phased out, they're treated as though they don't exist. they phase in before that player untaps during their next untap step"];

    // Their lands in excess of yours, which phase out; then their artifacts; then their creatures, counted without those already gone (ruling).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Land], Controller: new(new Ir.Reference("#1", "that player"))),
                        new Ir.Arithmetic(
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))))),
                            "Minus",
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))))]),
            new Ir.Phasing(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Permanent], [Ir.Provenance.Chosen])),
                "Out"),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Artifact], Controller: new(new Ir.Reference("#1", "that player"))),
                        new Ir.Arithmetic(
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: new(new Ir.Reference("#1", "that player"))))),
                            "Minus",
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: YouControl)))))]),
            new Ir.Phasing(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Permanent], [Ir.Provenance.Chosen])),
                "Out"),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], Controller: new(new Ir.Reference("#1", "that player"))),
                        new Ir.Arithmetic(
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: new(new Ir.Reference("#1", "that player"))))),
                            "Minus",
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)))))]),
            new Ir.Phasing(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Permanent], [Ir.Provenance.Chosen])),
                "Out")));
}
