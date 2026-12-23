namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Master of Ceremonies, held whole with what it means.</summary>
/// <exampledoc>Master of Ceremonies</exampledoc>
[WholeLine]
public class MasterOfCeremoniesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, each opponent chooses money, friends, or secrets. for each player who chose money, you and that player each create a treasure token. for each player who chose friends, you and that player each create a 1/1 green and white citizen creature token. for each player who chose secrets, you and that player each draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.ChoiceOf(
            [
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1, Player: Player(Ir.PlayerKind.EachPlayer)),
                new Ir.CreateTokens(
                    new Ir.TokenSpec(["Creature"], ["Citizen"], ["Green", "White"], 1, 1),
                    1,
                    Player: Player(Ir.PlayerKind.EachPlayer)),
                new Ir.Draw(Player(Ir.PlayerKind.EachPlayer), 1)],
            Chooser: Player(Ir.PlayerKind.EachOpponent)));
}
