using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>What its own cards are worth given up: sacrificed for a cost, discarded for another card, or shuffled back into its library.</summary>
static class GivingUp
{
    /// <summary>
    /// What the permanent brings its owner as it's sacrificed ("when you sacrifice this enchantment, manifest dread", Disturbing Mirth;
    /// "when this creature dies, …"): Final Vengeance took Sporogenic Infection from under a creature of the opponent's with a Mirth,
    /// which had drawn its cards, beside it.
    /// </summary>
    public static double Return(GameState state, GameObject obj) =>
        Characteristics.AbilitiesOf(state, obj).Select(a => a is LabeledAbility labeled ? labeled.Ability : a).OfType<TriggeredAbility>()
            .Where(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Any(e => e is "Dies" or "PutIntoGraveyardFromBattlefield" or "LeavesTheBattlefield")
                || t.Trigger is EffectEvent { Effect: Sacrifice { Objects: Self } })
            .Sum(t => Math.Min(1.8, NodeWalker.Nodes(t.Effect).Sum(n => n switch
            {
                Draw => 0.6,
                CreateTokens => 1.2,
                KeywordAction { Actions: var actions } when actions.Any(k => k.Keyword is "ManifestDread" or "Manifest" or "Cloak") => 1.5,
                DealDamage or GainLife => 0.3,
                _ => 0,
            })));

    /// <summary>
    /// "As an additional cost to cast this spell, sacrifice a creature or enchantment or pay {2}" (Betrayer's Bargain, which chose by
    /// chance): the sacrifice when there's something it would miss little, else the mana. Null when it isn't that choice.
    /// </summary>
    public static int? AdditionalCost(GameState state, ChooseOne cost, Func<GameObject, double> worth)
    {
        var (sacrifice, pay) = (cost.Options.FindIndex(x => x.StartsWith("Sacrifice", StringComparison.OrdinalIgnoreCase)), cost.Options.FindIndex(x => x.StartsWith("Pay {", StringComparison.OrdinalIgnoreCase)));
        if (cost.Prompt != "Choose an additional cost" || cost.Options.Count != 2 || sacrifice < 0 || pay < 0)
            return null;
        var least = state.Battlefield.Where(x => x.Controller == cost.Player && Characteristics.Of(state, x) is { } t && (t.IsCreature || t.Types.Contains("Enchantment")))
            .Select(worth).DefaultIfEmpty(double.MaxValue).Min();
        return least <= 0.6 ? sacrifice : pay;
    }

    /// <summary>
    /// "You may discard a card. If you do, draw a card" (Irreverent Gremlin, for which Derelict Attic went, its only card): only with a
    /// card it would miss less than it hopes for from the next one. Null when that isn't what's asked, or more than one card is drawn.
    /// </summary>
    public static bool? Rummage(GameState state, YesNo may, Func<CardDefinition, double> keeping)
    {
        if (may.Source is not { } source || state.Object(source) is not { } asking || !may.Prompt.Contains("you may discard a card. if you do, draw a card", StringComparison.OrdinalIgnoreCase))
            return null;
        var hand = state.Player(may.Player).Hand.Select(state.Object).Where(x => x is not null).Select(x => keeping(x.Card)).DefaultIfEmpty(double.MaxValue).Min();
        // (A land it can still use counts 1.9, one past that 0.2; a spell 1 and a tenth of its cost.)
        return asking.Controller != may.Player ? null : hand < 1.1;
    }

    /// <summary>
    /// "You may shuffle up to four target cards from your graveyard into your library" (Cathartic Parting): yes, for they're the best of
    /// them, it draws them again, and its library lasts longer; not while it plays for delirium with cards enough. (Ponder's "you may
    /// shuffle", by the card on top, answered for it.)
    /// </summary>
    public static bool? ShuffleBack(GameState state, YesNo may)
    {
        if (!may.Prompt.Contains("from your graveyard into your library", StringComparison.OrdinalIgnoreCase))
            return null;
        var player = state.Player(may.Player);
        return player.Library.Count <= 12 || !state.Battlefield.Where(x => x.Controller == may.Player).Concat(player.Hand.Select(state.Object).OfType<GameObject>())
            .Any(x => x.Card.Keywords.Contains("Delirium"));
    }
}
