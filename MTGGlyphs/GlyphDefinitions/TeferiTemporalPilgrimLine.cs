namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Teferi, Temporal Pilgrim, held whole with what it means.</summary>
/// <exampledoc>Teferi, Temporal Pilgrim</exampledoc>
[WholeLine]
public class TeferiTemporalPilgrimLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−12]: target opponent chooses a permanent they control and returns it to its owner's hand. then they shuffle each nonland permanent they control into its owner's library"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -12,
        Steps(
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Permanent], Controller: new(new Ir.Reference("#1", "they"))),
                        1)]),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))),
            new Ir.ShuffleInto(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Permanent], [Not(CardType.Land)], new(new Ir.Reference("#1", "they")))),
                new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))));
}
