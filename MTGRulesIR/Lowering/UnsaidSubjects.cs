using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "It has "whenever this creature deals damage to an opponent, draw a card"" (Helm of the Ghastlord), "it gains haste and
/// "whenever this creature deals combat damage to a player or battle, create a Treasure token"" (Furnace Reins): a verb with nobody
/// named to do it is done by you. It had been done by the "it" of the words before the quotes, which is no player, and the engine
/// took whoever was at hand. "Destroy up to X target creatures …. They can't be regenerated" (Vile Requiem): they are the creatures
/// destroyed, and not the permanent whose ability it is.
/// </summary>
public static class UnsaidSubjects
{
    static readonly Regex _they = new(@"\bthey can't be regenerated\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        var they = _they.IsMatch(text ?? "");
        // "You may pay {1} and exile it. If you do, create a 1/1 black Bat …. It gains "when this token deals combat damage to a player,
        // sacrifice it and return the exiled card …"" (Timothar, Baron of Bats): the card just exiled, and not what the token exiled.
        if (text?.Contains("the exiled card", StringComparison.OrdinalIgnoreCase) == true)
            abilities = abilities.Select(ability => NodeWalker.Nodes(ability, n => n is not TokenSpec).OfType<Exile>().Select(x => x.Objects).OfType<Reference>().FirstOrDefault(x => x.Binding is not null) is not { } gone ? ability
                : (Ability)SelfReferenceRepair.Rewrite(ability, node => node is not TokenSpec { Abilities: { } own } spec ? node
                    : spec with { Abilities = own.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, n =>
                        n is ObjectSelector { Quantifier: Quantifier.Those, Filter.With: [Related { Relation: Relation.ExiledWith, To: Self }] } ? new Reference(gone.Binding, "the exiled card") : n)).ToList() })).ToList();
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Draw { Player: Reference { Text: "it" } } draw => draw with { Player = new PlayerSelector(PlayerKind.You) },
            CreateTokens { Player: Reference { Text: "it" } } create => create with { Player = null },
            Sacrifice { Player: Reference { Text: "it" } } sacrifice => sacrifice with { Player = new PlayerSelector(PlayerKind.You) },
            // "Target creature … gains trample and "whenever this creature deals combat damage to a player, draw that many cards""
            // (Hunter's Prowess): the same of what the creature is given; who draws or looks is QuotedSteps.Yours.
            Sacrifice { Player: ObjectSelector { Filter: var kind } } sacrifice when !Players(kind) => sacrifice with { Player = new PlayerSelector(PlayerKind.You) },
            CreateTokens { Player: ObjectSelector { Filter: var kind } } create when !Players(kind) => create with { Player = null },
            // "Whenever this creature deals damage, destroy target Equipment attached to it" (Shackles of Treachery): to the creature.
            GrantAbility { Ability: TriggeredAbility { Trigger: ObjectEvent { Subject: Self } } } grant => grant with { Ability = (Ability)SelfReferenceRepair.Rewrite(grant.Ability, x =>
                x is Related { Relation: Relation.AttachedTo, To: Reference { Binding: null, Text: "it" } } attached ? attached with { To = new Self() } : x) },
            // "Until end of turn, target creature … gain "this creature can't block"" (Incite Hysteria) on a sorcery: what a creature is
            // given is a rule about it, and no spell's effect, which a creature never carries out.
            GrantAbility { Objects: not (null or Self), Ability: SpellAbility { Effect: (CombatRestriction { Objects: Self } or CanBlock { Objects: Self } or MustCombat { Objects: Self }) and var rule } } grant => grant with { Ability = new StaticAbility(rule) },
            Sequence sequence when they => Regenerated(sequence),
            _ => node,
        })).ToList();
    }

    static bool Players(ObjectFilter filter) => filter?.Kinds?.Any(x => x.Value is "Player" or "Opponent") == true;

    static Effect Regenerated(Sequence sequence)
    {
        var at = sequence.Steps.ToList().FindIndex(x => x is CantBeRegenerated { Objects: Self });
        if (at < 1 || NodeWalker.Nodes(sequence.Steps[at - 1]).OfType<Destroy>().LastOrDefault() is not { Objects: ObjectSelector { Binding: { } destroyed } })
            return sequence;
        var steps = sequence.Steps.ToList();
        steps[at] = ((CantBeRegenerated)steps[at]) with { Objects = new Reference(destroyed, "they") };
        return new Sequence(steps);
    }
}
