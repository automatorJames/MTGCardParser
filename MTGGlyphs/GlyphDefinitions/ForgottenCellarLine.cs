namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Forgotten Cellar, held whole with what it means.</summary>
/// <exampledoc>Forgotten Cellar</exampledoc>
[WholeLine]
public class ForgottenCellarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you unlock this door, you may cast spells from your graveyard this turn, and if a card would be put into your graveyard from anywhere this turn, exile it instead"];

    // Yawgmoth's Will for spells, on unlocking.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.NamedEvent("UnlockThisDoor"),
        Steps(
            new Ir.Lasting(
                new Ir.Optional(
                    new Ir.MayPlayFrom(
                        You,
                        [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                        new("Graveyard", You)),
                    You),
                new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Replacement(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])),
                    ["IsPutIntoAGraveyard"],
                    ZoneOwner: You),
                new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                new Ir.ThisTurn())));
}
