using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// The player a word is about, where it had gone to you or to whoever the ability began with.
/// "One or more creatures an opponent controls deal combat damage to you, that opponent gets a poison counter" (Norn's Decree), "the number
/// of tapped creatures that opponent controls" (Mjölnir, Storm Hammer): the opponent. "Target player draws three cards, …, and gets three
/// poison counters" (Caress of Phyrexia): a player has those, never a card. "Each of that player's opponents may draw a card" (Heartwood
/// Storyteller): each one asked draws their own. "Enchanted player mills X cards, where X is the number of cards put into their graveyard"
/// (Fraying Sanity), "Curses attached to them" (Curse of Thirst): the enchanted player's. "That attacking player may tap or untap target
/// permanent of their choice" (Curse of Inertia): the attacker's choice. "Unless defending player sacrifices a creature" (Ogre Marauder): theirs.
/// "Cast this spell only during an opponent's turn. Tap target creature that player controls" (Delirium): the player whose turn it is.
/// So too "whenever you cast your first spell during each opponent's turn, look at the top card of that player's library" (Blightwing Bandit).
/// "You and another target player each draw a card" (Splinter, Aging Champion), "target player …, then … another target player"
/// (Biomantic Mastery): not the same one twice. "Each opponent discards a card, loses 2 life, and exiles the top three cards of their library"
/// (Malboro): each opponent's library.
/// "Whenever a player casts …, each other player draws a card" (Zenith Chronicler): others than who cast it.
/// "An opponent creates two Treasure tokens and they scry 2" (Ingenious Mastery): that opponent.
/// "Its owner draws that many cards and each other player loses that much life" (Oft-Nabbed Goat): others than its owner.
/// "At the beginning of your upkeep, enchanted permanent's controller sacrifices a nonland permanent …, then that player loses 1 life" (Strangling Grasp): who sacrificed.
/// "Its controller exiles cards from the top of their library until they exile a nonland card, then they may cast that card" (Transforming Flourish): that controller.
/// </summary>
public static class ThePlayerMeant
{
    static readonly Regex _another = new(@"\banother target player\b", RegexOptions.IgnoreCase);

    /// <summary>A sentence that begins with "that player" when nobody was named: the line before said whose turn the spell is cast in.</summary>
    static readonly Regex _whoseTurn = new(@"^(?:(?!\b(?:players?|opponents?|controllers?|owners?|you|their)\b)[^.])*\bthat player controls\b", RegexOptions.IgnoreCase);

    static readonly Regex _opponentAndThey = new(@"\ban opponent [^.]* and they (?:scry|surveil)\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var opponentAndThey = _opponentAndThey.IsMatch(text);
        var defending = text.Contains("unless defending player ", StringComparison.OrdinalIgnoreCase);
        abilities = abilities.Select(ability =>
        {
            var enchanted = Enchanted(ability);
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                PutCounters { Objects: Reference { Binding: null, Text: "that opponent" } } put => put with { Objects = new PlayerSelector(PlayerKind.EachOpponent) },
                CountOf { Of: ObjectSelector { Filter: { Controller: { Player: Reference { Binding: null, Text: "that opponent" } } whose } filter } counted } count =>
                    count with { Of = counted with { Filter = filter with { Controller = whose with { Player = new PlayerSelector(PlayerKind.EachOpponent) } } } },
                Optional { Chooser: PlayerSelector { Kind: PlayerKind.EachOpponent, Of: not null } each, Effect: Draw { Player: PlayerSelector drawn } draw } may when drawn == each =>
                    may with { Effect = draw with { Player = new PlayerSelector(PlayerKind.ThatPlayer) } },
                LetVariable { Effect: Mill { Player: PlayerSelector { Kind: PlayerKind.EnchantedPlayer } milled }, Definition: { } count } let =>
                    let with { Definition = (Quantity)SelfReferenceRepair.Rewrite(count, x => x is ActedOn { By: PlayerSelector { Kind: PlayerKind.ThatPlayer } } acted ? acted with { By = milled } : x) },
                Related { Relation: Relation.AttachedTo, To: Reference { Text: "them" } } attached when enchanted is not null => attached with { To = enchanted },
                PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.AttackingPlayer } attacker, Effect: { } done } does =>
                    does with { Effect = (Effect)SelfReferenceRepair.Rewrite(done, x => x is ChosenBy { Player: PlayerSelector { Kind: PlayerKind.ThatPlayer } } ? new ChosenBy(attacker) : x) },
                UnlessPaid { Payment: { Player: null, Cost: ActionCost { Action: Sacrifice { Player: PlayerSelector { Kind: PlayerKind.You } } given } cost } payment } unless when defending =>
                    unless with { Payment = payment with { Cost = cost with { Action = given with { Player = new PlayerSelector(PlayerKind.DefendingPlayer) } } } },
                Sequence { Steps: [Sacrifice { Player: PlayerSelector { Kind: PlayerKind.ControllerOf } whose } given, LoseLife { Player: Reference { Binding: null, Text: "that player" } } lose] } =>
                    new PlayerDoes(whose, new Sequence([given with { Player = new PlayerSelector(PlayerKind.ThatPlayer) }, lose with { Player = new PlayerSelector(PlayerKind.ThatPlayer) }])),
                Sequence { Steps: [.., CreateTokens { Player: PlayerSelector { Kind: PlayerKind.AnyOpponent } theirs }, KeywordAction { Objects: null } action] steps } sequence when opponentAndThey =>
                    sequence with { Steps = [.. steps.Take(steps.Count - 1), new PlayerDoes(theirs, action)] },
                Sequence { Steps: [Draw { Player: PlayerSelector { Kind: PlayerKind.OwnerOf } owner } drawn, LoseLife { Player: PlayerSelector { Kind: PlayerKind.EachOtherPlayer, Of: null } } others] } sequence =>
                    sequence with { Steps = [drawn, others with { Player = new PlayerSelector(PlayerKind.EachOpponent, owner) }] },
                Sequence { Steps: { } steps } sequence when Poisoned(steps) is { } mended => sequence with { Steps = mended },
                Sequence { Steps: [RevealUntil { Player: PlayerSelector { Kind: PlayerKind.ControllerOf } whose }, Optional { Chooser: Reference { Binding: null, Text: "they" }, Effect: PlayCard { Player: Reference { Binding: null, Text: "they" } } play } may, ..] steps } sequence =>
                    sequence with { Steps = [steps[0], may with { Chooser = whose, Effect = play with { Player = whose } }, .. steps.Skip(2)] },
                Sequence { Steps: { } steps } sequence when OfEachLibrary(steps) is { } mended => sequence with { Steps = mended },
                _ => node,
            });
        }).ToList();
        if (abilities.Count > 0 && abilities.All(x => x is SpellAbility) && _whoseTurn.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability,
                node => node is Reference { Binding: null, Text: "that player" or "the player" } ? new PlayerSelector(PlayerKind.ActivePlayer) : node)).ToList();
        abilities = TheyMayPlay(abilities.Select(InTheirTurn).Select(ThanTheCaster).ToList());
        return _another.IsMatch(text) ? abilities.Select(TheOther).ToList() : abilities;
    }

    /// <summary>"Whenever a player casts their first multicolored spell each turn, each other player draws a card" (Zenith Chronicler): than the one who cast it.</summary>
    static Ability ThanTheCaster(Ability ability) =>
        ability is TriggeredAbility { Trigger: SpellCastEvent { Caster: PlayerSelector { Kind: PlayerKind.AnyPlayer } }, Effect: { } done } trigger
            ? trigger with { Effect = (Effect)SelfReferenceRepair.Rewrite(done, node => node is PlayerSelector { Kind: PlayerKind.EachOtherPlayer, Of: null } ? new PlayerSelector(PlayerKind.EachOpponent, new PlayerSelector(PlayerKind.ControllerOf, new Reference(null, "ThatSpell"))) : node) }
            : ability;

    /// <summary>A mode's "target player exiles the top card of their library. Until that player's next end step, they may play that card" (Casey &amp; Raph, Hotheads): who exiled it.</summary>
    static List<Ability> TheyMayPlay(List<Ability> abilities) =>
        abilities is [Mode { Effect: PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } they, Effect: Exile exile } does } mode,
            EffectLine { Effect: Lasting { Effect: Optional { Effect: PlayCard { Player: Reference { Binding: null, Text: "they" } } play, Chooser: Reference { Binding: null, Text: "they" } } may } lasting }]
            ? [mode with { Effect = does with { Effect = new Sequence([exile, lasting with { Effect = may with { Effect = play with { Player = new PlayerSelector(PlayerKind.ThatPlayer) }, Chooser = new PlayerSelector(PlayerKind.ThatPlayer) } }]) } }]
            : abilities;

    static Ability InTheirTurn(Ability ability) =>
        ability is TriggeredAbility { Trigger: SpellCastEvent { Spell: ObjectSelector { Filter.Qualifiers: { } said } }, Effect: { } effect } trigger
            && said.Any(x => x is { Vocabulary: "SpellCountPeriod", Quality: "EachOpponentsTurn" })
            ? trigger with { Effect = (Effect)SelfReferenceRepair.Rewrite(effect, node => node is PlayerSelector { Kind: PlayerKind.ThatPlayer } ? new PlayerSelector(PlayerKind.ActivePlayer) : node) }
            : ability;

    static PlayerSelector Enchanted(Ability ability) =>
        (ability as TriggeredAbility)?.Trigger is PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.EnchantedPlayer } whose } ? whose with { Binding = null } : null;

    static List<Effect> OfEachLibrary(IReadOnlyList<Effect> steps)
    {
        List<Effect> mended = null;
        for (var i = 1; i < steps.Count; i++)
            if (steps[i] is Exile { Objects: ObjectSelector { Filter: { Zone: { Zone: "Library", Owner: PlayerSelector { Kind: PlayerKind.ThatPlayer } } library } filter } top } exile
                && steps[i - 1] is LoseLife { Player: PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.EachPlayer } each })
                (mended ??= [.. steps])[i] = exile with { Objects = top with { Filter = filter with { Zone = library with { Owner = each } } } };
        return mended;
    }

    static List<Effect> Poisoned(IReadOnlyList<Effect> steps)
    {
        List<Effect> mended = null;
        for (var i = 1; i < steps.Count; i++)
            if (steps[i] is PutCounters { Objects: Self, Counters.Kind: "poison" or "rad" or "experience" } put && Whose((mended ?? steps)[i - 1]) is { } player)
                (mended ??= [.. steps])[i] = put with { Objects = player };
        return mended;
    }

    static Selector Whose(Effect step) => (step switch { Draw x => x.Player, LoseLife x => x.Player, Discard x => x.Player, Mill x => x.Player, _ => null }) switch
    {
        PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: { } bound } => new Reference(bound, "that player"),
        PlayerSelector { Kind: PlayerKind.You } => null,
        { } player => player,
        _ => null,
    };

    /// <summary>The second "target player": an opponent beside you, and beside another target whoever that one is not.</summary>
    static Ability TheOther(Ability ability)
    {
        var targets = NodeWalker.Nodes(ability).OfType<PlayerSelector>().Where(x => x is { Kind: PlayerKind.TargetPlayer, Binding: not null }).Select(x => x.Binding).Distinct().ToList();
        return targets switch
        {
            [_, var second] => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is PlayerSelector { Kind: PlayerKind.TargetPlayer, Binding: { } bound } && bound == second
                ? new PlayerSelector(PlayerKind.EachOpponent, new Reference(targets[0], "that player")) : node),
            [_] => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Union { Members: [PlayerSelector { Kind: PlayerKind.You } you, PlayerSelector { Kind: PlayerKind.TargetPlayer } other] } both
                ? both with { Members = [you, other with { Kind = PlayerKind.TargetOpponent }] } : node),
            _ => ability,
        };
    }
}
