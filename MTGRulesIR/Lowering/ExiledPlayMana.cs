using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>"Mana of any type can be spent to cast that spell" modifies the permission on the exiled cards.</summary>
static class ExiledPlayMana
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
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

    static Sequence Grant(LookAt look, Exile exile, PlayCard play) =>
        new([look, exile, play with { Duration = new While(new Did(new Remains(new Reference(null, "it"), "Exiled"))) }, AnyMana(play)]);

    static SpendManaAsThough AnyMana(PlayCard play) =>
        new(play.Player, AsThough: "Type", For: [new Playable("Cast", play.Card)]);
}
