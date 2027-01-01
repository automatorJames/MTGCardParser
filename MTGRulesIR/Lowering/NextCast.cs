using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When you next cast an instant or sorcery spell this turn, copy that spell. You may choose new targets for the
/// copy.": a trigger an effect sets up, not an ability the card has. Where the sentence stands alone it lowers as a
/// triggered ability, which an instant or sorcery never has in play and a permanent would have every time; it is made
/// the delayed trigger of the spell, or of the ability the sentence follows ("{T}, exile this artifact: add {U}. When
/// you next cast …"). The choice of new targets is the copy's own, made as it is made.
/// </summary>
public static class NextCast
{
    /// <summary><paramref name="merge"/> is whether abilities may be joined (not where the line's abilities are told apart by place).</summary>
    public static List<Ability> Restore(List<Ability> abilities, bool merge)
    {
        var result = new List<Ability>();
        for (var i = 0; i < abilities.Count; i++)
        {
            // "If you attacked this turn, when you next cast …, copy that spell an additional time. You may choose new targets for
            // the copy" (Howl of the Horde): under a condition, the trigger has its place already, and the choice is its copy's too.
            if (merge && i + 1 < abilities.Count && abilities[i + 1] is SpellAbility { Effect: Optional { Effect: ChangeTargets } }
                && Conditioned(abilities[i]) is { } conditioned)
            {
                result.Add(conditioned);
                i++;
                continue;
            }
            // "• When you cast your next instant or sorcery spell this turn, copy that spell. You may choose new targets for the copy" (Twinferno).
            if (merge && abilities[i] is Mode { Effect: Delayed { When: SpellCastEvent, Effect: CopySpell copied } set } mode
                && i + 1 < abilities.Count && abilities[i + 1] is SpellAbility { Effect: Optional { Effect: ChangeTargets } })
            {
                result.Add(mode with { Effect = set with { Effect = copied with { NewTargets = true } } });
                i++;
                continue;
            }
            if (!merge || abilities[i] is not TriggeredAbility { Trigger: (SpellCastEvent { NextThisTurn: true } or PlayerAction { NextThisTurn: true }) and var when, Effect: var effect, If: null })
            {
                result.Add(abilities[i]);
                continue;
            }
            Effect later = new Delayed(when, effect);
            // "You may choose new targets for the copy" as a sentence of its own after it.
            if (i + 1 < abilities.Count && abilities[i + 1] is SpellAbility { Effect: Optional { Effect: ChangeTargets } retarget })
            {
                later = new Sequence([later, retarget]);
                i++;
            }
            switch (result.LastOrDefault())
            {
                case ActivatedAbility activated:
                    result[^1] = activated with { Effect = Join(activated.Effect, later) };
                    break;
                case TriggeredAbility triggered:
                    result[^1] = triggered with { Effect = Join(triggered.Effect, later) };
                    break;
                // "Exhaust — {3}: put a +1/+1 counter on {this}. When you next cast …".
                case LabeledAbility { Ability: ActivatedAbility activated } labeled:
                    result[^1] = labeled with { Ability = activated with { Effect = Join(activated.Effect, later) } };
                    break;
                case LabeledAbility { Ability: TriggeredAbility triggered } labeled:
                    result[^1] = labeled with { Ability = triggered with { Effect = Join(triggered.Effect, later) } };
                    break;
                // "Grand summon — {t}: add one mana of any color. When you next cast a creature spell this turn, …" (Yuna, Grand Summoner).
                case FlavorAbility { Ability: ActivatedAbility activated } named:
                    result[^1] = named with { Ability = activated with { Effect = Join(activated.Effect, later) } };
                    break;
                case FlavorAbility { Ability: TriggeredAbility triggered } named:
                    result[^1] = named with { Ability = triggered with { Effect = Join(triggered.Effect, later) } };
                    break;
                default:
                    result.Add(new SpellAbility(later));
                    break;
            }
        }
        return result.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, Retargeted)).ToList();
    }

    /// <summary>A spell's conditional "when you next cast …, copy that spell", with new targets for the copy; null for any other ability.</summary>
    static Ability Conditioned(Ability ability) =>
        ability switch
        {
            LabeledAbility { Ability: var inner } labeled when Conditioned(inner) is { } within => labeled with { Ability = within },
            SpellAbility { Effect: Conditional { Then: Delayed { When: SpellCastEvent, Effect: CopySpell { NewTargets: not true } copy } delayed, Else: null } conditional } spell =>
                spell with { Effect = conditional with { Then = delayed with { Effect = copy with { NewTargets = true } } } },
            _ => null,
        };

    static Effect Join(Effect first, Effect then) =>
        new Sequence([.. first is Sequence { Steps: var steps } ? steps : [first], .. then is Sequence { Steps: var more } ? more : [then]]);

    /// <summary>The copy a delayed trigger makes, with the "you may choose new targets for the copy" after it or inside it.</summary>
    static IrNode Retargeted(IrNode node)
    {
        switch (node)
        {
            // Inside the trigger: "copy that spell, and you may choose new targets for the copy".
            case Delayed { When: SpellCastEvent, Effect: Sequence { Steps: [CopySpell copy, Optional { Effect: ChangeTargets }] } } delayed:
                return delayed with { Effect = copy with { NewTargets = true } };
            // After it: the sentence that follows the trigger's.
            case Sequence { Steps: var steps } sequence:
            {
                var kept = new List<Effect>();
                foreach (var step in steps)
                    if (step is Optional { Effect: ChangeTargets } && kept.LastOrDefault() is Delayed { When: SpellCastEvent, Effect: CopySpell made } before)
                        kept[^1] = before with { Effect = made with { NewTargets = true } };
                    else
                        kept.Add(step);
                return kept.Count == steps.Count ? node : kept.Count == 1 ? kept[0] : sequence with { Steps = kept };
            }
            default:
                return node;
        }
    }
}
