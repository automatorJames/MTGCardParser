namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Liege of the Hollows, held whole with what it means.</summary>
/// <exampledoc>Liege of the Hollows</exampledoc>
[WholeLine]
public class LiegeOfTheHollowsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, each player may pay any amount of mana. then each player creates a number of 1/1 green squirrel creature tokens equal to the amount of mana they paid this way"];

    // Each player may pay any amount of mana (0 is not paying), then creates that many 1/1 green Squirrels.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.PayCost(new Ir.PayAnyAmount("Mana")),
                new Ir.CreateTokens(
                    new Ir.TokenSpec(["Creature"], ["Squirrel"], ["Green"], 1, 1),
                    new Ir.AmountThisWay("ManaPaid")))));
}
