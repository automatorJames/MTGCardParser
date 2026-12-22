using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>"Mana of any type can be spent to cast that spell" modifies the permission on the exiled cards.</summary>
static class ExiledPlayMana
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        // "You may play those cards for as long as they remain exiled. If you cast a spell this way, you may spend mana as though it were
        // mana of any color to cast it" (Brainstealer Dragon, Elder Brain): asked as the ability resolved, when nothing had been cast yet.
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? AnyColor(sequence) : node)).ToList();
        // "Look at the top card ... then exile it face down." The duration can precede or follow "you may play it".
        if (abilities is [TriggeredAbility { Effect: Sequence { Steps: [LookAt look, Exile { Manner: "FaceDown" } exile, var tail] } } trigger, ..])
        {
            if (abilities is [_, OpaqueAbility { Glyph: "SpendAnyManaRule", Text: "mana of any type can be spent to cast a spell this way" }]
                && tail is Optional { Effect: PlayCard { Duration: While { Condition: Did { Effect: Remains { State: "Exiled" } } } } play })
                return [trigger with { Effect = Grant(look, exile, play) }];
            if (abilities.Count == 1 && tail is Sequence { Steps: [
                OpaqueEffect { Text: "for as long as it remains exiled" }, Optional { Effect: PlayCard permission },
                OpaqueEffect { Glyph: "SpendAnyManaRule", Text: "mana of any type can be spent to cast that spell" }] })
                return [trigger with { Effect = Grant(look, exile, permission) }];
        }

        // "If you cast a spell this way" applies when paying for any of the cards, not as the spell granting permission resolves.
        if (abilities is [SpellAbility { Effect: PlayerDoes { Effect: Exile } exiling },
            SpellAbility { Effect: Lasting { Effect: Optional { Effect: PlayCard cards }, Duration: var duration } },
            SpellAbility { Effect: Conditional { If: Happened { Event: PlayerAction { Action: "Cast" }, Span: "ThisWay" },
                Then: OpaqueEffect { Glyph: "SpendAnyManaRule", Text: "mana of any type can be spent to cast it" }, Else: null } }])
            return [new SpellAbility(new Sequence([exiling, cards with { Duration = duration }, AnyMana(cards)]))];
        return abilities;
    }

    static Sequence AnyColor(Sequence sequence)
    {
        List<Effect> steps = null;
        for (var i = 1; i < sequence.Steps.Count; i++)
            if (sequence.Steps[i] is Conditional { If: Happened { Event: PlayerAction { Player: PlayerSelector { Kind: PlayerKind.You }, Action: "Cast" }, Span: "ThisWay" }, Then: Optional { Effect: SpendManaAsThough { For: [var only] } spend }, Else: null }
                && sequence.Steps[i - 1] is Optional { Effect: PlayCard or MayPlayFrom } permitted
                && (permitted.Effect is MayPlayFrom from ? from.Among : ((PlayCard)permitted.Effect).Card) is { } cards)
            {
                steps ??= [.. sequence.Steps];
                // "For as long as they remain exiled": the cards, not the permanent that exiled them.
                if (permitted.Effect is MayPlayFrom { Among: ObjectSelector { Filter.With: { } with } among, Duration: While { Condition: Did { Effect: Remains { Objects: Self, State: "Exiled" } remains } } } play && with.Any(x => x is Related { Relation: Relation.ExiledWith }))
                {
                    steps[i - 1] = permitted with { Effect = play with { Duration = new While(new Did(remains with { Objects = new Reference(null, "they") })) } };
                    // (Every card exiled with it, since another step came between.)
                    cards = among with { Quantifier = Quantifier.All };
                }
                steps[i] = spend with { For = [only with { What = cards }] };
            }
        return steps is null ? sequence : new Sequence(steps);
    }

    static Sequence Grant(LookAt look, Exile exile, PlayCard play) =>
        new([look, exile, play with { Duration = new While(new Did(new Remains(new Reference(null, "it"), "Exiled"))) }, AnyMana(play)]);

    static SpendManaAsThough AnyMana(PlayCard play) =>
        new(play.Player, AsThough: "Type", For: [new Playable("Cast", play.Card)]);
}
