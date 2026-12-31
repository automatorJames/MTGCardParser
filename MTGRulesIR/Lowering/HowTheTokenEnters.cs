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
        // "• Release Juno — Return target historic permanent card from your graveyard to the battlefield. It enters with two additional +1/+1
        // counters on it if it's a creature" (What Must Be Done): of the card that mode returns, and in that mode.
        for (var i = abilities.Count - 1; merge && i > 0; i--)
            if (abilities[i] is ReplacementAbility { Effect: EntersBattlefield { Objects: Reference { Binding: null, Text: "it" }, With: not null, If: IsKind { Object: Reference { Binding: null } } kind } enters }
                && abilities[i - 1] is Mode { Effect: ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Target } target, To.Zone: "Battlefield" } back } mode)
            {
                var it = new Reference(target.Binding ?? "#1", "it");
                abilities = abilities.ToList();
                abilities[i - 1] = mode with { Effect = new Sequence([back with { Objects = target with { Binding = it.Binding } }, new Conditional(kind with { Object = it }, enters with { Objects = it, If = null })]) };
                abilities.RemoveAt(i);
            }
        // "Create three 1/1 … tokens. If this spell's sneak cost was paid, they enter tapped and attacking" (The Last Ronin's Technique): the
        // tokens as they're made, one way or the other.
        for (var i = abilities.Count - 1; merge && i > 0; i--)
            if (abilities[i] is SpellAbility { Effect: Conditional { If: WasCastWith paid, Else: null, Then: EntersBattlefield { Objects: Reference { Binding: null, Text: "they" or "it" }, With: null, If: null, States: [("Tapped" or "TappedAndAttacking") and var how] } } }
                && abilities[i - 1] is SpellAbility { Effect: CreateTokens { Token: TokenSpec plain } making } spell)
            {
                abilities = abilities.ToList();
                abilities[i - 1] = spell with { Effect = new Conditional(paid, making with { Token = plain with { Tapped = true, Attacking = how == "TappedAndAttacking" } }, making) };
                abilities.RemoveAt(i);
            }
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
