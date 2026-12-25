using System.Collections.Immutable;
using MTGEngine.Agents.Search;
using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// A creature cast once the attackers are declared, to block one of them. The rollouts' player cast what has flash at the end of the opponent's
/// turn only, so waiting for the attack looked as if it gave the block away, and the search cast Appendage Amalgam before it.
/// </summary>
public static class Ambush
{
    /// <summary>
    /// What a creature the card brings now does to the attack under way, by the block a sensible player makes with it: 3 for the life it keeps the
    /// player, 2 for an attacker killed and the creature left, 1 for either alone; 0 for no block, or one that only loses the creature.
    /// </summary>
    public static int Worth(GameState state, PlayerId me, ObjectId id, CardDefinition card, bool trades = false)
    {
        if (state.ActivePlayer == me || state.Step != Step.DeclareAttackers || !state.Battlefield.Any(x => x.Attacking && x.Controller != me) || With(state, me, id, card) is not { } there)
            return 0;
        var blocks = CombatPlans.Sensible(there, me, trades: trades);
        if (blocks.FindIndex(x => x.Blocker == id) is not (>= 0 and var its) || there.Object(blocks[its].Attacker) is not { Attacking: true } attacker)
            return 0;
        var life = state.Player(me).Life;
        if (CombatPlans.Through(there, me, blocks) < life && CombatPlans.Through(state, me, CombatPlans.Sensible(state, me, trades: trades)) >= life)
            return 3;
        var (can, kills, dies, _) = CombatPlans.Foresee(there, attacker, there.Object(id));
        return !can ? 0 : (kills ? 1 : 0) + (dies ? 0 : 1);
    }

    /// <summary>The position with the creature the card brings already there: itself, a card face down for one it manifests, or its token. Null when it brings none.</summary>
    static GameState With(GameState state, PlayerId me, ObjectId id, CardDefinition card)
    {
        if (state.Object(id) is not { } held)
            return null;
        var there = held with { Zone = Core.Zone.Battlefield, Controller = me, Tapped = false, Card = card };
        if (card.IsCreature)
            return state.WithObject(there);
        var does = (card.IsInstant ? card.Abilities.OfType<SpellAbility>().Select(x => x.Effect)
            : card.Abilities.OfType<TriggeredAbility>().Where(x => x.Trigger is ObjectEvent { Subject: Self, Events: ["EntersTheBattlefield"] }).Select(x => x.Effect)).SelectMany(Done).ToList();
        if (does.OfType<KeywordAction>().Any(x => x.Actions.Any(a => a.Keyword is "ManifestDread" or "Manifest" or "Cloak")))
            return state.WithObject(there with { FaceDown = true });
        return does.OfType<CreateTokens>().Select(x => x.Token).OfType<TokenSpec>()
            .FirstOrDefault(x => x is { Tapped: false, Power: Fixed, Toughness: Fixed } && x.Types?.Contains("Creature") == true && x.Abilities is not { Count: > 0 }) is { } token
            ? state.WithObject(there with
            {
                Card = card with
                {
                    Types = ["Creature"], Abilities = [], Power = ((Fixed)token.Power).Value, Toughness = ((Fixed)token.Toughness).Value,
                    Keywords = [.. token.Keywords?.Select(x => x.Keyword) ?? []], Back = null,
                },
            }) : null;
    }

    /// <summary>What an effect does as it resolves, a mode of its choice too; not what it leaves for later ("when it dies this turn, manifest dread", Turn Inside Out).</summary>
    static IEnumerable<Effect> Done(Effect effect) => effect switch
    {
        Sequence { Steps: var steps } => steps.SelectMany(Done),
        ModalEffect { Modes: var modes } => modes.SelectMany(x => Done(x.Effect)),
        Optional { Effect: var may } => Done(may),
        null => [],
        _ => [effect],
    };
}
