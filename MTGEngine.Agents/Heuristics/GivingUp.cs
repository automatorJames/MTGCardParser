using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Search;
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
    /// What a permanent of its own costs it when given up, sacrificed or returned to its owner's hand, <paramref name="worth"/> being
    /// what it's worth by itself. What the spell or ability paid for aims at, last of all (Dissection Tools' equip sacrificed the
    /// creature it was to go on); an aura on what the spell removes, nothing, for it falls off anyway; one that holds a creature of
    /// the opponent's down, that creature (Unable to Scream sacrificed from Arabella, Abandoned Doll, which then won the game); a
    /// creature borrowed for the turn, nothing but its attack (Vengeful Possession's went back, and Disturbing Mirth was sacrificed).
    /// Returned, a tapped land it can play again this turn costs nothing and a permanent only the mana to cast it again, where a token
    /// is gone (Fear of Isolation returned a Glimmer).
    /// </summary>
    public static double Cost(GameState state, PlayerId me, GameObject obj, double worth, CostPayment paying = null)
    {
        if (paying?.Targets.Contains(TargetRef.Of(obj.Id)) == true)
            return 50;
        worth += ForOthers(state, me, obj);
        var returned = paying?.Action is ChangeZone { To.Zone: "Hand" };
        // (Nor what the opponent is about to take for good.)
        if (Thefts.Lost(state, me, obj))
            return -0.5;
        if (obj.Controller != obj.Owner && state.ControlEffectList.Any(x => x.Object == obj.Id && x.Player == me && x.ExpiresAfterTurn is { } last && last <= state.Turn))
            return state.ActivePlayer == me && state.Step < Step.DeclareAttackers && !obj.Tapped ? 0.3 * Math.Max(0, Characteristics.Of(state, obj).Power) : -0.5;
        if (obj.AttachedTo is { } on && state.Object(on) is { Zone: MTGEngine.Core.Zone.Battlefield } bearer && Characteristics.Of(state, bearer) is { IsCreature: true } traits)
        {
            if (paying?.Targets.Contains(TargetRef.Of(on)) == true && state.Object(paying.Source)?.Card is { } card
                && card.Abilities.SelectMany(NodeWalker.Nodes).Any(n => n is Destroy or Exile { Objects: ObjectSelector { Quantifier: Quantifier.Target } } or ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Target } }))
                return 0.1;
            if (bearer.Controller != me && !obj.Card.IsEquipment)
                worth = Math.Max(worth, 0.4) + Math.Max(0, (bearer.FaceDown ? 1.4 : Spending.Printed(bearer.Card) + Worths.Extra(bearer.Card))
                    - EvaluationTerms.CreatureValue(bearer, traits) * Standing.Share(state, bearer, traits));
        }
        if (!returned || obj.IsToken)
            return worth;
        var player = state.Player(me);
        if (!obj.Card.IsLand)
            return Math.Min(worth, 0.3 + 0.25 * obj.Card.ManaCost.ManaValue);
        var again = state.ActivePlayer == me && state.Step <= Step.Main2 && player.LandsPlayedThisTurn == 0;
        var waiting = player.Hand.Any(x => state.Object(x)?.Card.IsLand == true);
        // (With lands enough one more or less is little: a Swamp of seven, another in hand, before a 1/1.)
        var spare = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand) > 6;
        return (again && !waiting ? 0 : spare ? 0.3 : waiting ? 1 : 0.4) + (obj.Tapped ? 0 : 0.4);
    }

    /// <summary>
    /// What its other creatures lose with it: The Swarmweaver, whose Insects were 2/2 with deathtouch for it, was sacrificed to Sporogenic Infection before one of the four, for a 2/2
    /// that flies and kills what it touches is worth more than a 2/3 by itself.
    /// </summary>
    static double ForOthers(GameState state, PlayerId me, GameObject obj)
    {
        if (!Characteristics.AbilitiesOf(state, obj).Any(a => NodeWalker.Nodes(a).Any(n => n is StaticAbility) && NodeWalker.Nodes(a).Any(n => n is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each })))
            return 0;
        double Others(GameState now) => now.Battlefield.Where(x => x.Controller == me && x.Id != obj.Id).Select(x => (Object: x, Traits: Characteristics.Of(now, x))).Where(x => x.Traits.IsCreature)
            .Sum(x => EvaluationTerms.CreatureValue(x.Object, x.Traits));
        return Math.Max(0, Others(state) - Others(state with { Objects = state.Objects.SetItem(obj.Id, obj with { Zone = Core.Zone.Exile }) }));
    }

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
    /// "This creature deals damage equal to its power to each opponent who didn't sacrifice a permanent or discard a card" (Osseous Sticktwister,
    /// which it paid each turn: at 18 life with an empty hand it gave up its only creature rather than take 2). Whether to pay, and whether by
    /// the discard: when the least it can give up is worth less than that life, which counts for more the less of it there is, and by half
    /// again where the source gains it. Null when what is asked isn't life against a permanent or a card.
    /// </summary>
    public static (bool Pay, bool Discard)? Toll(GameState state, PlayerId me, Func<CardDefinition, double> keeping, Func<GameObject, double> lost)
    {
        if (state.Stack.Count == 0 || state.Stack[^1] is not { } resolving
            || resolving.Effects.SelectMany(NodeWalker.Nodes).OfType<UnlessPaid>().FirstOrDefault(x => x.Payment?.Cost is CostChoice or ActionCost) is not { } unless)
            return null;
        var source = resolving.Spell ?? resolving.Source;
        int? By(Quantity amount) => Quantities.Evaluate(amount, EffectContext.Snapshot(state, resolving.Controller, source));
        if (unless.Effect switch { LoseLife lose => By(lose.Amount), DealDamage { Divided: null, Portions: [var only] } deal => By(only.Amount), _ => null } is not (> 0 and var amount))
            return null;
        double Least(IEnumerable<double> worth, int count) => worth.Order().Take(count).ToList() is var least && least.Count == count ? least.Sum() : double.MaxValue;
        var (discard, sacrifice) = (double.MaxValue, double.MaxValue);
        foreach (var cost in unless.Payment.Cost is CostChoice choice ? choice.Options : [unless.Payment.Cost])
            switch (cost)
            {
                case ActionCost { Action: Discard { Count: Fixed { Value: var cards } } }:
                    discard = Least(state.Player(me).Hand.Select(state.Object).Where(x => x is not null).Select(x => keeping(x.Card)), cards);
                    break;
                case ActionCost { Action: Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Any } what } }:
                    // (Less the words of who chooses it: that's who is asked.)
                    var filter = what.Filter with { With = what.Filter.With?.Where(x => x is not ChosenBy).ToList() };
                    sacrifice = Least(state.Battlefield.Where(x => x.Controller == me && Filters.Matches(state, filter, x, me, source)).Select(lost), 1);
                    break;
                default:
                    return null;
            }
        var life = state.Player(me).Life;
        var toll = amount >= life ? double.MaxValue : 3.5 * amount / life * (source is { } from && state.Object(from) is { } dealer && unless.Effect is DealDamage && Characteristics.Of(state, dealer).HasKeyword("Lifelink") ? 1.5 : 1);
        return (Math.Min(discard, sacrifice) <= toll, discard <= sacrifice);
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
            .Any(x => CardRoles.CountsCardTypes(x.Card));
    }
}
