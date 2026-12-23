using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// An amount or a thing the trigger itself gives. "Whenever one or more nonland cards are milled, … where X is the number of nonland cards
/// milled this way" (The Wise Mothman): as many as set it off. "One or more cards are put into your graveyard …, 1 life for each card type
/// among those cards" (Polluted Cistern): those. "Whenever you cast a spell with one or more targets, draw that many cards" (Voracious
/// Bibliophile): as many as its targets. "Tapped for mana of the chosen color, its controller adds an additional one mana of that color"
/// (Gauntlet of Power, Caged Sun): the chosen one, for that player.
/// </summary>
public static class AsTheTriggerCounted
{
    static readonly Regex _theirs = new(@", its controller adds\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text) => string.IsNullOrEmpty(text) ? abilities : abilities.Select(ability => ability switch
    {
        TriggeredAbility { Trigger: ObjectEvent { Events: [{ } moved], Subject: ObjectSelector { Count: Special { Kind: "OneOrMore" } } cards } trigger } triggered when moved.Contains("GraveyardFrom") && moved.EndsWith("Library") => Milled(triggered, trigger, cards),
        TriggeredAbility { Trigger: SpellCastEvent { Spell: ObjectSelector { Filter.With: { } with } spell } cast, Effect: Draw { Count: Special { Kind: "ThatMany" } } draw } triggered when with.Any(x => x is Targeting { Target: null }) =>
            triggered with
            {
                Trigger = cast with { Spell = spell with { Binding = spell.Binding ?? "#1" } },
                Effect = draw with { Count = new CharacteristicOf(new Reference(spell.Binding ?? "#1", "that spell"), "TargetCount") },
            },
        TriggeredAbility { Trigger: ObjectEvent { Events: ["AddsManaOfTheChosenColor"], Subject: ObjectSelector { Binding: var land } }, Effect: AddMana { Options: [ManaChoice { Choice: "ThatColor" } choice] } adds } triggered =>
            triggered with
            {
                Effect = adds with { Options = [choice with { Choice = "TheChosenColor" }] } is var more && land is not null && _theirs.IsMatch(text)
                    ? new PlayerDoes(new PlayerSelector(PlayerKind.ControllerOf, new Reference(land, "its")), more) : more,
            },
        _ => ability,
    }).ToList();

    static Ability Milled(TriggeredAbility triggered, ObjectEvent trigger, ObjectSelector cards)
    {
        var name = cards.Binding ?? "#1";
        var effect = (Effect)SelfReferenceRepair.Rewrite(triggered.Effect, node => node switch
        {
            CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } how } } when how.Any(x => x.Quality == "MilledThisWay") => new Special("ThatMany"),
            DistinctCount { Among: ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null or { Count: 0 }, Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Zone: null } } } kinds => kinds with { Among = new Reference(name, "those cards") },
            _ => node,
        });
        return ReferenceEquals(effect, triggered.Effect) || effect == triggered.Effect ? triggered
            : triggered with { Trigger = cards.Binding is null && !NodeWalker.Nodes(triggered).Any(x => x is ObjectSelector { Binding: "#1" }) ? trigger with { Subject = cards with { Binding = name } } : trigger, Effect = effect };
    }
}
