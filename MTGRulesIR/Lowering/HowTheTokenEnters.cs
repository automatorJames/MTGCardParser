using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Create a token that's a copy of another target attacking creature. The token enters tapped and attacking" (Thousand-Faced Shadow),
/// "populate. The token enters tapped and attacking" (Ghired, Conclave Exile): of the token that ability makes. Read by itself the second
/// sentence was a rule that stands for as long as the permanent does, and every token made after entered so.
/// </summary>
public static class HowTheTokenEnters
{
    static readonly Term _creature = new("Creature", "CardType");

    public static List<Ability> Restore(List<Ability> abilities, bool merge)
    {
        for (var i = abilities.Count - 1; merge && i > 0; i--)
        {
            if (abilities[i] is not ReplacementAbility { Effect: EntersBattlefield { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter: { Kinds: [{ Value: "Token" }], Qualifiers: null, Controller: null, With: null } }, With: null, If: null, States: [("Tapped" or "TappedAndAttacking") and var state] } }
                || abilities[i - 1] is not (TriggeredAbility or ActivatedAbility or SpellAbility or LoyaltyAbility))
                continue;
            var attacking = state == "TappedAndAttacking";
            var made = (Ability)SelfReferenceRepair.Rewrite(abilities[i - 1], node => node switch
            {
                CreateTokens { Token: TokenCopy copy } create => create with { Token = copy with { Tapped = true, Attacking = attacking } },
                CreateTokens { Token: TokenSpec spec } create => create with { Token = spec with { Tapped = true, Attacking = attacking } },
                // Populating is making a token that's a copy of a creature token you control.
                KeywordAction { Actions: [{ Keyword: "Populate" }], Other: null, Objects: null } =>
                    new CreateTokens(new TokenCopy(new ObjectSelector(Quantifier.Any, new ObjectFilter([_creature], [new Qualifier("Token", Vocabulary: "TokenWord")], new Controlled(new PlayerSelector(PlayerKind.You)))), Tapped: true, Attacking: attacking), new Fixed(1)),
                _ => node,
            });
            if (ReferenceEquals(made, abilities[i - 1]) || made.Equals(abilities[i - 1]))
                continue;
            abilities = abilities.ToList();
            abilities[i - 1] = made;
            abilities.RemoveAt(i);
        }
        return abilities;
    }
}
