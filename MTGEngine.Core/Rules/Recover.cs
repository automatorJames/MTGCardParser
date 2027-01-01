namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// Recover [cost] (702.59a): "when a creature is put into your graveyard from the battlefield, you may pay [cost]. If you do, return this card
    /// from your graveyard to your hand. Otherwise, exile this card." The cost may be no mana: "recover—pay half your life, rounded up" (Garza's Assassin).
    /// </summary>
    internal static TriggeredAbility RecoverFor(CardDefinition card)
    {
        if (KeywordCost(card, "Recover") is not { } printed)
            return null;
        var cost = KeywordAbilities.CostOf(printed);
        var you = new PlayerSelector(PlayerKind.You);
        var paying = new Optional(new PayCost(cost, you), you);
        var text = CostText(cost);
        Interpreter.MayText.Add(paying, $"you may {(text.StartsWith("pay ", StringComparison.Ordinal) ? text : $"pay {text}")}{(text.Contains(',') ? "," : "")} to return {{this}} from your graveyard to your hand; otherwise it's exiled");
        return new TriggeredAbility(new NamedEvent("Recover"), new Sequence([paying,
            new Conditional(new OutcomeCondition(you, "Did"), new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Hand))), new Exile(new Self()))]));
    }
}
