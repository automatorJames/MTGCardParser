namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cosmic Intervention, held whole with what it means.</summary>
/// <exampledoc>Cosmic Intervention</exampledoc>
[WholeLine]
public class CosmicInterventionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a permanent you control would be put into a graveyard from the battlefield this turn, exile it instead. return it to the battlefield under its owner's control at the beginning of the next end step"];

    // As Feather, the Redeemed.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl)),
                ["IsPutIntoAGraveyardFromTheBattlefield"]),
            Steps(
                new Ir.Exile(new Ir.Reference(null, "it")),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                    new Ir.ChangeZone(
                        new Ir.Reference(null, "it"),
                        new("Battlefield"),
                        UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))),
            new Ir.ThisTurn()));
}
