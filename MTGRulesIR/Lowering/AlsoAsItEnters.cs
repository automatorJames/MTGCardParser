using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A second sentence about how something enters, or about what a static ability gives, which stood alone as an effect with no event to do it.
/// "Enters with a number of stun counters on it equal to three minus X. If X is 2 or less, it enters tapped" (Slumbering Trudge), "each other
/// Vehicle and creature you control enters with an additional +1/+1 counter on it if its mana value is 4 or less. Otherwise, it enters with
/// three" (Thunderous Velocipede), "as this creature enters, you may sacrifice any number of …. If you do, it enters with twice that many +1/+1
/// counters on it" (Devouring Hellion), "equipped creature gets +1/+1. If it's a Warrior, it gets +2/+1 instead" (Relic Axe). And "create a token
/// …. Exile the tokens at the beginning of the next end step" (Living Laser): set up by the ability that makes them.
/// </summary>
public static class AlsoAsItEnters
{
    /// <summary><paramref name="merge"/> is whether abilities may be joined.</summary>
    public static List<Ability> Restore(List<Ability> abilities, bool merge)
    {
        if (!merge)
            return abilities;
        var result = abilities.ToList();
        for (var i = result.Count - 1; i > 0; i--)
        {
            if (result[i] is not EffectLine { Effect: { } said })
                continue;
            switch (result[i - 1], said)
            {
                case (ReplacementAbility { Effect: EntersBattlefield { Objects: Self } }, Conditional { If: { } when, Then: EntersBattlefield { Objects: Self, If: null } enters, Else: null }):
                    result[i] = new ReplacementAbility(enters with { If = when });
                    break;
                case (ReplacementAbility { Effect: EntersBattlefield { Objects: ObjectSelector each, If: { } first } }, Otherwise { Effect: EntersBattlefield { Objects: Reference { Text: "it" }, If: null } others }):
                    result[i] = new ReplacementAbility(others with { Objects = each, If = new Not(first) });
                    break;
                case (ReplacementAbility { Effect: AsEventHappens { When: ObjectEvent { Subject: Self, Events: ["Enters"] }, Effect: Optional { Effect: Sacrifice { Objects: ObjectSelector given } sacrifice } may } entering } as_, Conditional { If: OutcomeCondition { Result: "Did" } did, Then: EntersBattlefield { Objects: Self, States: null, If: null, With: [PutCounters { Objects: null, Counters.Count: Special } counters] }, Else: null }):
                    // (Not itself, which isn't there yet.)
                    result[i - 1] = as_ with { Effect = entering with { Effect = new Sequence([may with { Effect = sacrifice with { Objects = given with { Other = true } } }, new Conditional(did, counters with { Objects = new Self() })]) } };
                    result.RemoveAt(i);
                    break;
                case (StaticAbility { Effect: Pump { Objects: ObjectSelector { Quantifier: Quantifier.Attached, Binding: { } worn } bearer }, While: null } standing,
                    Conditional { If: IsKind { Object: Reference { Binding: { } asked }, Kinds: [var kind], Negated: false }, Then: Instead { Effect: Pump { Objects: Reference { Binding: { } given } } better }, Else: null }) when asked == worn && given == worn:
                    var itself = bearer with { Binding = null };
                    result[i - 1] = standing with { While = new Not(new IsKind(itself, [kind])) };
                    result[i] = new StaticAbility(better with { Objects = itself }, new IsKind(itself, [kind]));
                    break;
                case (TriggeredAbility { Effect: ForEachOf { Effect: CreateTokens } made } trigger, Delayed { When: PhaseEvent, Effect: Exile { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Token" }] } } or Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Token" }] } } } later):
                    result[i - 1] = trigger with { Effect = new Sequence([made, later]) };
                    result.RemoveAt(i);
                    break;
            }
        }
        return result;
    }
}
