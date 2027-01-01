namespace MTGEngine.Core;

/// <summary>A modal effect: "choose one —" and its bullet modes, which the lowering gives as a ChooseModes effect followed by Mode abilities on the next lines.</summary>
/// <param name="Unchosen">"Choose one that hasn't been chosen —": "NeverChosen", or "NotChosenThisTurn" where only this turn's choices are spent.</param>
/// <param name="Chooser">"An opponent chooses one —": who chooses, where it isn't the controller.</param>
/// <param name="DifferentPlayers">"Each mode must target a different player."</param>
/// <param name="Texts">Each mode's printed text, where every one is known: what a player choosing a mode is shown.</param>
public sealed record ModalEffect(string Count, ImmutableList<Mode> Modes, Condition InsteadIf = null, string InsteadCount = null, string Unchosen = null, ImmutableList<string> Texts = null, Selector Chooser = null, bool Repeatable = false, bool DifferentPlayers = false) : Effect;

public static class Modal
{
    /// <summary>The printed line each bullet came from (CardDefinition.From notes it as the card's lines are read).</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mode, string> LineText = new();

    /// <summary>The modes' printed texts, "• " and all, as a player choosing is shown them; null unless every mode's is known.</summary>
    static ImmutableList<string> TextsOf(List<Mode> modes)
    {
        var texts = new List<string>();
        foreach (var mode in modes)
        {
            if (!LineText.TryGetValue(mode, out var text) || string.IsNullOrWhiteSpace(text))
                return null;
            text = text.TrimStart('•', '+', ' ');
            texts.Add(text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : text);
        }
        return texts.ToImmutableList();
    }

    /// <summary>The abilities with each ChooseModes effect replaced by a <see cref="ModalEffect"/> holding the Mode abilities that follow it.</summary>
    public static IEnumerable<Ability> Rewrite(IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var ability = UnderItsCondition(list[i]);
            if (i + 1 < list.Count && list[i + 1] is Mode)
                ability = ModesLast(ability);
            // Spree: "+ {1} — …" modes, one or more chosen, each adding its cost. Tiered: "• fira — {2} — …", one chosen, adding its cost.
            if (ability is KeywordLine spree && spree.Keywords.Select(k => CardDefinition.Normalize(k.Keyword)).FirstOrDefault(k => k is "Spree" or "Tiered") is { } costed)
            {
                yield return ability;
                var bullets = new List<Mode>();
                var next = i + 1;
                while (next < list.Count && list[next] is Mode bullet)
                {
                    bullets.Add(bullet);
                    next++;
                }
                if (bullets.Count > 0)
                {
                    var bulletTexts = TextsOf(bullets);
                    yield return new SpellAbility(new ModalEffect(costed == "Tiered" ? "One" : "OneOrMore", WithDistinctBindings(bullets), Texts: bulletTexts));
                    i = next - 1;
                }
                continue;
            }
            if (ChooseModesOf(ability) is not { } choose)
            {
                if (ability is not Mode)
                    yield return ability;
                continue;
            }

            var modes = new List<Mode>();
            var j = i + 1;
            // "{G}: Choose one. Activate only once each turn.": the line's limits come between the ability and its modes; they stay
            // right after the ability (ActivateAbility indexes count them).
            ActivationLimits limits = null;
            if (j < list.Count && list[j] is ActivationLimits between && j + 1 < list.Count && list[j + 1] is Mode)
            {
                limits = between;
                j++;
            }
            // "Choose one. If this spell was cast using teamwork, choose both instead.": the other count, under its condition.
            // ("Choose one at random. If you discarded a card this turn, you choose one instead", in the one ability: Typhoid Mary, Fractured.)
            (Condition If, string Count)? instead = EffectOf(ability) is Sequence { Steps: [.., ChooseModes, Conditional { If: var within, Then: Instead { Effect: ChooseModes chosenOtherwise }, Else: null }] }
                ? (within, chosenOtherwise.Count) : null;
            if (j < list.Count && list[j] is SpellAbility { Effect: Conditional { If: var when, Then: Instead { Effect: ChooseModes other }, Else: null } })
            {
                instead = (when, other.Count);
                j++;
            }
            // "If an opponent has eight or more cards in their graveyard, you may choose both instead": one or both.
            else if (j < list.Count && list[j] is SpellAbility { Effect: Conditional { If: var mayWhen, Then: Optional { Effect: Instead { Effect: ChooseModes { Count: "Both" } } }, Else: null } })
            {
                instead = (mayWhen, "OneOrMore");
                j++;
            }
            while (j < list.Count && list[j] is Mode mode)
            {
                modes.Add(mode);
                j++;
            }
            i = j - 1;

            if (modes.Count == 0)
            {
                yield return ability;
                if (limits is not null)
                    yield return limits;
                continue;
            }

            // "An opponent chooses one — … you destroy up to two target creatures that player controls": "that player" is the
            // opponent choosing (in a two-player game, the opponent).
            if (choose.Chooser is PlayerSelector { Kind: PlayerKind.AnyOpponent })
                for (var m = 0; m < modes.Count; m++)
                {
                    var before = modes[m];
                    modes[m] = (Mode)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(before, node => node is Reference { Binding: null, Text: "that player" or "that player's" or "they" or "their" }
                        ? new PlayerSelector(PlayerKind.EachOpponent) : node);
                    if (!ReferenceEquals(before, modes[m]) && LineText.TryGetValue(before, out var said))
                        LineText.AddOrUpdate(modes[m], said);
                }
            var texts = TextsOf(modes);
            var modal = new ModalEffect(choose.Count, WithDistinctBindings(modes, choose.DifferentPlayers == true), instead?.If, instead?.Count, choose.Unchosen, texts, choose.Chooser, choose.Repeatable == true, choose.DifferentPlayers == true);
            yield return WithEffect(ability, modal);
            if (limits is not null)
                yield return limits;
        }
    }

    /// <summary>
    /// Each bullet numbers its targets from #1 on its own line; modes chosen together must not share names, since a selector
    /// bound to a name another one has is that same target again (TargetSlots.Of). The second mode on are renamed "#m2.1", ….
    /// </summary>
    static ImmutableList<Mode> WithDistinctBindings(List<Mode> modes, bool differentPlayers = false)
    {
        for (var m = differentPlayers ? 0 : 1; m < modes.Count; m++)
        {
            // (Modes that must each target a different player are known by it as their targets are chosen.)
            var prefix = $"#m{(differentPlayers ? DifferentPlayersMark : "")}{m + 1}.";
            var unnamed = 0;
            modes[m] = (Mode)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(modes[m], node => node switch
            {
                // (An unnamed target is named too, so the mode it belongs to is known as targets are chosen.)
                ObjectSelector { Quantifier: Quantifier.Target, Binding: null } unbound => unbound with { Binding = $"{prefix}t{++unnamed}" },
                ObjectSelector { Binding: { } bound } selector => selector with { Binding = prefix + bound },
                PlayerSelector { Binding: { } bound } selector => selector with { Binding = prefix + bound },
                PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: null } player when differentPlayers => player with { Binding = $"{prefix}t{++unnamed}" },
                Reference { Binding: { } bound } reference => reference with { Binding = prefix + bound },
                _ => node,
            });
        }
        return modes.ToImmutableList();
    }

    /// <summary>
    /// A mode chosen once more ("you may choose the same mode more than once"): the same effect as nodes of its own, its
    /// bindings renamed and its unnamed targets named, so that each time it's chosen it has targets of its own.
    /// </summary>
    public static Mode Again(Mode mode, int time, int modeNumber = 1)
    {
        // "You may choose the same mode more than once": each occurrence is its own #m group for ChooseTargetsFor.
        var prefix = $"#m{modeNumber}again{time}.";
        var unnamed = 0;
        return (Mode)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(mode, node => node switch
        {
            ObjectSelector { Binding: { } bound } selector => selector with { Binding = prefix + bound },
            ObjectSelector { Quantifier: Quantifier.Target, Binding: null } selector => selector with { Binding = $"{prefix}t{++unnamed}" },
            PlayerSelector { Binding: { } bound } selector => selector with { Binding = prefix + bound },
            PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } player => player with { Binding = $"{prefix}t{++unnamed}" },
            Reference { Binding: { } bound } reference => reference with { Binding = prefix + bound },
            _ => node,
        });
    }

    /// <summary>
    /// "Whenever a player casts a spell, if it isn't that player's turn, choose one —" (Vision, Synthezoid Avenger): the condition is
    /// the trigger's own, and the choice all it does. Left around the choice, it hid the modes, and the trigger did nothing.
    /// </summary>
    static Ability UnderItsCondition(Ability ability) =>
        ability is TriggeredAbility { Effect: Conditional { If: { } when, Then: ChooseModes choose, Else: null } } trigger ? trigger with { Effect = choose, If = trigger.If ?? when } : ability;

    /// <summary>
    /// "Whenever you scry, choose one and Glorfindel gets +1/+1 until end of turn": the modes, which are chosen as it goes on the stack, are
    /// done after what else the sentence says. Before it they weren't seen, and none was ever chosen.
    /// </summary>
    static Ability ModesLast(Ability ability) =>
        EffectOf(ability) is Sequence { Steps: [ChooseModes choose, Pump also] } ? WithEffect(ability, new Sequence([also, choose])) : ability;

    public const string DifferentPlayersMark = "apart";

    static ChooseModes ChooseModesOf(Ability ability) =>
        EffectOf(ability) switch
        {
            ChooseModes choose => choose,
            LetVariable { Effect: ChooseModes choose } => choose,
            Sequence { Steps: [.., ChooseModes choose] } => choose,
            Sequence { Steps: [.., ChooseModes choose, Conditional { Then: Instead { Effect: ChooseModes }, Else: null }] } => choose,
            // "When you pay this cost one or more times, choose up to that many —" (Tranquil Frillback): a reflexive trigger's modes.
            Sequence { Steps: [.., WhenDone { Effect: ChooseModes choose }] } => choose,
            _ => null,
        };

    static Effect EffectOf(Ability ability) =>
        ability switch
        {
            SpellAbility spell => spell.Effect,
            EffectLine line => line.Effect,
            TriggeredAbility trigger => trigger.Effect,
            ActivatedAbility activated => activated.Effect,
            LoyaltyAbility loyalty => loyalty.Effect,
            StaticAbility statics => statics.Effect,
            // "I, II — Choose one —" (Life of Toshiro Umezawa): a chapter's modes are the bullets after it.
            ChapterAbility chapter => chapter.Effect,
            _ => null,
        };

    static Ability WithEffect(Ability ability, Effect modal)
    {
        Effect Replace(Effect effect) =>
            effect is Sequence { Steps: [.., ChooseModes] } sequence ? new Sequence([.. sequence.Steps.Take(sequence.Steps.Count - 1), modal])
            : effect is Sequence { Steps: [.., ChooseModes, Conditional { Then: Instead { Effect: ChooseModes }, Else: null }] } either ? either.Steps.Count == 2 ? modal : new Sequence([.. either.Steps.Take(either.Steps.Count - 2), modal])
            : effect is Sequence { Steps: [.., WhenDone { Effect: ChooseModes } done] } reflexive ? new Sequence([.. reflexive.Steps.Take(reflexive.Steps.Count - 1), done with { Effect = modal }])
            : effect is LetVariable { Effect: ChooseModes } let ? let with { Effect = modal }
            : modal;

        return ability switch
        {
            SpellAbility spell => spell with { Effect = Replace(spell.Effect) },
            EffectLine line => new SpellAbility(Replace(line.Effect)),
            TriggeredAbility trigger => trigger with { Effect = Replace(trigger.Effect) },
            ActivatedAbility activated => activated with { Effect = Replace(activated.Effect) },
            LoyaltyAbility loyalty => loyalty with { Effect = Replace(loyalty.Effect) },
            StaticAbility statics => statics with { Effect = Replace(statics.Effect) },
            ChapterAbility chapter => chapter with { Effect = Replace(chapter.Effect) },
            _ => ability,
        };
    }
}
