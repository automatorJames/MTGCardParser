namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Benthic Anomaly, held whole with what it means.</summary>
/// <exampledoc>Benthic Anomaly</exampledoc>
[WholeLine]
public class BenthicAnomalyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, for each opponent, choose a creature that player controls. create a token that's a copy of one of those creatures, except its power is equal to the total power of those creatures, its toughness is equal to the total toughness of those creatures, and it's a colorless eldrazi creature"];

    // One opponent: one creature, its own stats.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Cast"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#1")]),
            new Ir.CreateTokens(
                new Ir.TokenCopy(
                    new Ir.Reference("#1", "it"),
                    Exceptions: [
                        new Ir.SetStats(
                            new Ir.Reference(null, "it"),
                            "Power",
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Power")),
                        new Ir.SetStats(
                            new Ir.Reference(null, "it"),
                            "Toughness",
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Toughness")),
                        new Ir.Animate(
                            new Ir.Reference(null, "it"),
                            Colors: ["Colorless"],
                            Subtypes: ["Eldrazi"],
                            Types: ["Creature"])]),
                1)));
}
