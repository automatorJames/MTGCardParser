namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chrome Replicator, held whole with what it means.</summary>
/// <exampledoc>Chrome Replicator</exampledoc>
[WholeLine]
public class ChromeReplicatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, if you control two or more nonland, nontoken permanents with the same name as one another, create a 4/4 colorless construct artifact creature token"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.CreateTokens(new Ir.TokenSpec(["Artifact", "Creature"], ["Construct"], ["Colorless"], 4, 4), 1),
        new Ir.CountCondition(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Permanent],
                    [Not(CardType.Land), Not(TokenWord.Token)],
                    YouControl,
                    [
                        new Ir.SharesCharacteristic(
                            "Name",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Permanent], [Not(CardType.Land), Not(TokenWord.Token)], YouControl)))])),
            Ir.Comparison.GreaterOrEqual,
            2));
}
