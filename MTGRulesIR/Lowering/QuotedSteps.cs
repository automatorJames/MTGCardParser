using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "You get an emblem with "whenever you cast an Elf spell, it gains haste until end of turn and you draw two cards"" (Tyvar Kell),
/// "this artifact has "whenever a creature you control dies, each opponent loses 1 life and you gain 1 life"" (Relic Vial): where the
/// quotes end the line, a step after the one that gives the quoted ability is said inside them. It had been done once, by the card,
/// and never by the ability. (A sentence of its own inside the quotes is SelfReferenceRepair.GrantedTail's.)
/// </summary>
public static class QuotedSteps
{
    static readonly Regex _aside = new(@"\([^()]*\)");

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var said = _aside.Replace(text, "").TrimEnd(' ', '.');
        if (!said.EndsWith('"') || said.Count(x => x == '"') != 2)
            return abilities;
        return abilities.Select(ability =>
        {
            var joined = (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Joined(sequence)
                // "An emblem with "whenever you cast …, copy it twice"" (Jaya, Fiery Negotiator): one emblem, two copies.
                : node is ForEachOf { Effect: CreateEmblem { Ability: TriggeredAbility each } emblem } times ? emblem with { Ability = each with { Effect = times with { Effect = each.Effect } } } : node);
            // What is left of a line that only gives an ability is what such a line always is.
            return joined is EffectLine { Effect: GrantAbility { } grant } && !ReferenceEquals(joined, ability) ? new StaticAbility(grant) : joined;
        }).ToList();
    }

    /// <summary>
    /// "Target creature gets +3/+3 and gains trample and "whenever this creature deals combat damage to a player, draw that many
    /// cards"" (Hunter's Prowess): nobody is named inside the quotes, so it's whoever has the ability. The creature it was given to had
    /// been taken for the one who draws, and no one drew.
    /// </summary>
    public static List<Ability> Yours(List<Ability> abilities)
    {
        // (Or for the card itself: "as long as you control another Wizard, this creature has "when this creature dies, draw a card"",
        // Expedition Diviner.)
        static bool Thing(Selector player) => player is Self || player is ObjectSelector { Filter.Kinds: { Count: > 0 } kinds } && kinds.All(x => x.Value is not (nameof(ObjectKind.Player) or "Opponent"));
        var you = new PlayerSelector(PlayerKind.You);
        Ability Said(Ability quoted) => (Ability)SelfReferenceRepair.Rewrite(quoted, node => node switch
        {
            Draw draw when Thing(draw.Player) => draw with { Player = you },
            Discard discard when Thing(discard.Player) => discard with { Player = you },
            Mill mill when Thing(mill.Player) => mill with { Player = you },
            GainLife gain when Thing(gain.Player) => gain with { Player = you },
            LoseLife lose when Thing(lose.Player) => lose with { Player = you },
            LookAt look when Thing(look.Player) => look with { Player = you },
            Reveal reveal when Thing(reveal.Player) => reveal with { Player = you },
            RevealUntil until when Thing(until.Player) => until with { Player = you },
            SearchLibrary search when Thing(search.Searcher) => search with { Searcher = you },
            _ => node,
        });
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is GrantAbility { Ability: { } quoted } grant && Said(quoted) is var said && !ReferenceEquals(said, quoted) ? grant with { Ability = said } : node)).ToList();
    }

    static Effect Joined(Sequence sequence)
    {
        var at = sequence.Steps.ToList().FindLastIndex(x => Given(x) is not null);
        if (at < 0 || at == sequence.Steps.Count - 1)
            return sequence;
        var given = Given(sequence.Steps[at]);
        var rest = sequence.Steps.Skip(at + 1).ToList();
        Effect With(Effect first) => new Sequence([.. first is Sequence { Steps: var steps } ? steps : [first], .. rest]);
        Ability whole = given switch
        {
            TriggeredAbility triggered => triggered with { Effect = With(triggered.Effect) },
            ActivatedAbility activated => activated with { Effect = With(activated.Effect) },
            LoyaltyAbility loyalty => loyalty with { Effect = With(loyalty.Effect) },
            _ => null,
        };
        var host = (Effect)SelfReferenceRepair.Rewrite(sequence.Steps[at], node => ReferenceEquals(node, given) ? whole : node);
        return at == 0 ? host : new Sequence([.. sequence.Steps.Take(at), host]);
    }

    /// <summary>The ability in quotes that a step gives: to permanents, for a time, or as an emblem's.</summary>
    static Ability Given(Effect step) => step switch
    {
        GrantAbility { Ability: TriggeredAbility or ActivatedAbility or LoyaltyAbility } grant => grant.Ability,
        CreateEmblem { Ability: TriggeredAbility or ActivatedAbility } emblem => emblem.Ability,
        Lasting { Effect: { } inner } => Given(inner),
        // "If Kellan is a Scout, it becomes a Human Faerie Detective and gains "…. You may play that card this turn"."
        Conditional { Then: { } then, Else: null } => Given(then),
        Sequence { Steps: [.., var last] } => Given(last),
        _ => null,
    };
}
