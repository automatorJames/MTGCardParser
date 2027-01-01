using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What a permanent lets its controller play for as long as it's there, said in the words of something done once: "during your turn, you
/// may play cards from your graveyard" (Hades, Sorcerer of Eld), "during your turn, if an opponent lost life this turn, you may play lands
/// and cast spells from among cards exiled with this enchantment" (Theater of Horrors), "you may look at the top card of your library any
/// time, and you may play lands from the top of your library" (Radha, Heart of Keld), an emblem's "you may cast instant and sorcery spells
/// from your graveyard" (Jaya Ballard). Each is a permission that stands, and "if you cast a creature spell this way, that creature enters
/// with …" (Leonardo, Sewer Samurai) is said of every creature so cast. An emblem's "you may play cards exiled with {this}, and you may
/// spend mana as though it were mana of any color to cast those spells" (Tibalt, Cosmic Impostor) is both, and both stand. "During your turn, spells your opponents cast cost {1} more and
/// abilities …" (Tithe Taker) stands the same way.
/// </summary>
public static class StandingPermissions
{
    static readonly PlayerSelector _you = new(PlayerKind.You);

    public static List<Ability> Restore(List<Ability> abilities, bool split)
    {
        List<Ability> result = [];
        foreach (var ability in abilities)
        {
            var standing = Standing(ability);
            result.AddRange(split || standing.Count == 1 ? standing : [ability]);
        }
        for (var i = 1; i < result.Count; i++)
            if (CastThisWay(result[i - 1], result[i]) is { } so)
                result[i] = so;
        return result;
    }

    static List<Ability> Standing(Ability ability)
    {
        switch (ability)
        {
            case FlavorAbility named:
                return Standing(named.Ability).Select(x => ReferenceEquals(x, named.Ability) ? ability : named with { Ability = x }).ToList();
            case LabeledAbility labeled:
                return Standing(labeled.Ability).Select(x => ReferenceEquals(x, labeled.Ability) ? ability : labeled with { Ability = x }).ToList();
            case EffectLine { Effect: Sequence { Steps: [Optional { Effect: LookAt { AnyTime: true } }, Optional { Effect: MayPlayFrom }] steps } }:
                return steps.Select(x => (Ability)new EffectLine(x)).ToList();
            case EffectLine { Effect: Lasting { Effect: { } lasting, Duration: DuringPhase during } }:
            {
                Condition where = null;
                if (lasting is Conditional { Else: null } asked)
                    (where, lasting) = (asked.If, asked.Then);
                if (lasting is Optional { Effect: { } may } && Permission(may) is { } permission)
                    return [new StaticAbility(permission with { Duration = during }, where)];
                if (where is null && lasting is Sequence { Steps: { } parts } && parts.Any(x => x is CostModification) && parts.All(x => x is CostModification or Pump { Duration: null }))
                    return [new StaticAbility(lasting, new ItsPhase(during.Phase))];
                return [ability];
            }
            case StaticAbility { Effect: Optional { Effect: PlayCard played } } fixedly when Permission(played) is { } permission:
                return [fixedly with { Effect = permission }];
            default:
                return [(Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
                {
                    CreateEmblem { Ability: EffectLine { Effect: Optional { Effect: PlayCard played } } } emblem when Permission(played) is { } permission => emblem with { Ability = new EffectLine(permission) },
                    Sequence { Steps: [CreateEmblem { Ability: EffectLine { Effect: MayPlayFrom { Among: { } among } play } } emblem, Optional { Effect: SpendManaAsThough { For: [{ Verb: "Cast" } cast] } spend }] } =>
                        emblem with { Ability = new EffectLine(new Sequence([play, spend with { For = [cast with { What = among }] }])) },
                    _ => node,
                })];
        }
    }

    /// <summary>"You may play cards exiled with this", "you may cast creature spells from your graveyard" as a permission; null for anything done once.</summary>
    internal static MayPlayFrom Permission(Effect may)
    {
        switch (may)
        {
            case MayPlayFrom { Duration: null } already:
                return already;
            case PlayCard { Card: ObjectSelector { Quantifier: Quantifier.All, Count: null, Filter: { Zone: null } filter } all, Duration: null, If: null, Extra: null, LandsEnterTapped: false, OnePerCardType: null } play:
                if (filter is { Kinds: [{ Value: nameof(ObjectKind.Card) }], Qualifiers: null, Controller: null, With: [Related { Relation: Relation.ExiledWith, To: Self }] })
                    return new MayPlayFrom(play.Player, [new Playable("Play", Any("Land", "CardType")), new Playable("Cast", Any("Spell", nameof(ObjectKind)))], null, play.Free, play.ByPaying, Among: all);
                if (play.From == "Graveyard" && filter.Kinds is [{ Value: "Spell" }])
                    return new MayPlayFrom(play.Player, [new Playable("Cast", all)], new ZoneRef("Graveyard", _you), play.Free, play.ByPaying);
                return null;
            default:
                return null;
        }
    }

    static ObjectSelector Any(string kind, string vocabulary) => new(Quantifier.All, new ObjectFilter(Kinds: [new Term(kind, vocabulary)]));

    static Ability CastThisWay(Ability before, Ability after)
    {
        var place = NodeWalker.Nodes(before).OfType<MayPlayFrom>().FirstOrDefault()?.From;
        if (place is not { Zone: "Graveyard" or "Library" } || before is not (StaticAbility or EffectLine)
            || after is not EffectLine { Effect: Conditional { If: Happened { Span: "ThisWay", Event: PlayerAction { Action: "Cast", What: ObjectSelector } }, Then: { } then, Else: null } })
            return null;
        var cast = new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], With: [new CastFrom(place)]));
        return then switch
        {
            EntersBattlefield { Objects: Reference { Text: "that creature" or "it" }, If: null } enters => new StaticAbility(enters with { Objects = cast }),
            Pump { Objects: Reference { Text: "that creature" or "it" }, Duration: ThisTurn or UntilPhase } pump => new StaticAbility(new EntersBattlefield(cast, With: [pump with { Objects = new Reference(null, "it") }])),
            _ => null,
        };
    }
}
