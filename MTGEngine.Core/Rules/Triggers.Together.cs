namespace MTGEngine.Core;

public static partial class Triggers
{
    /// <summary>
    /// "Whenever a land card is put into a graveyard from anywhere, … return this card from your graveyard" (Centaur Vinecrasher) of a card put into the
    /// graveyard together with the land, but after it in the log: it is there as the event has happened, and sees it. (One about something that dies or
    /// leaves the battlefield looks back instead, to when it wasn't in the graveyard yet: Nether Traitor.)
    /// </summary>
    internal static IEnumerable<PendingTrigger> OfThoseBuriedWith(IReadOnlyList<(GameEvent Event, GameState Before, GameState After)> events, int at)
    {
        if (events[at] is not { Event: ZoneMoved { To: Zone.Graveyard } buried, Before: var before, After: var then })
            yield break;
        for (var i = at + 1; i < events.Count && events[i].Event is not (ResolutionBegan or Resolved or Triggered or SpellCast or AbilityActivated or PriorityGiven or StepBegan or TurnBegan or CombatEnded); i++)
        {
            if (events[i] is not { Event: ZoneMoved { To: Zone.Graveyard, Object: var id }, After: var after } || id == buried.Object || then.Object(id) is { Zone: Zone.Graveyard }
                || after.Object(id) is not { Zone: Zone.Graveyard } card || !HasGraveyardTriggers(card.Card) || Characteristics.Of(after, card).LostAbilities)
                continue;
            var source = card with { Controller = card.Owner };
            for (var index = 0; index < card.Card.Abilities.Count; index++)
                if (card.Card.Abilities[index] is TriggeredAbility { Trigger: ObjectEvent { Events: ["PutIntoAGraveyardFromAnywhere"] } } ability && WorksFromGraveyard(ability)
                    && Match(ability.Trigger, buried, source, after, before) is { Fires: true } matched)
                    yield return new PendingTrigger(source, ability, matched.Subject, source.Controller, Bound: matched.Bound, AbilityIndex: index, Amount: matched.Amount);
        }
    }
}
