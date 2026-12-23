namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Planar Overlay, held whole with what it means.</summary>
/// <exampledoc>Planar Overlay</exampledoc>
[WholeLine]
public class PlanarOverlayLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses a land they control of each basic land type. return those lands to their owners' hands"];

    // Each player in turn chooses a land of each basic land type they control, each a different land; then all the chosen lands return to their owners' hands.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachPlayer),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], [LandType.Plains], new(new Ir.Reference(null, "they")))),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], [LandType.Island], new(new Ir.Reference(null, "they")))),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], [LandType.Swamp], new(new Ir.Reference(null, "they")))),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], [LandType.Mountain], new(new Ir.Reference(null, "they")))),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], [LandType.Forest], new(new Ir.Reference(null, "they"))))]),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Land])),
                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their"))))));
}
