namespace MTGRulesIR.Lowering;

/// <summary>
/// The thirtieth round: keywords a thing can't have or gain, what can't be enchanted or equipped, damage sent to
/// another recipient, the abilities a rule bars and players who can't activate them, base power and toughness equal to
/// an amount, "loses all other abilities", and a number counted for the next sentence.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundThirty()
    {
        // "Creatures your opponents control lose flying and can't have or gain flying": the second half.
        Rule<G.CantHaveOrGainKeyword>((g, ctx) => new CantHaveKeywords(ctx.Subject, [g.Keyword.ToString()]));
        // "Can't be equipped", "can't be enchanted by other auras".
        Rule<G.CantBeAttachedTo>((g, ctx) =>
            new CantBeAttached(ctx.Subject, ctx.TextOf(g)?.Contains("equipped") == true ? "Equipment" : "Aura", g.OtherAuras));
        // "That damage is dealt to this creature instead": the same damage, to another recipient.
        Rule<G.ThatDamageRedirected>((g, ctx) =>
            new Instead(new DealDamage(new Reference(null, "that source"), [new DamagePortion(new Special("ThatMuch"), LowerAs<Selector>(g.NewRecipient, ctx))])));
        // "… or activate abilities that aren't mana abilities", "abilities of artifacts, creatures, or enchantments".
        Rule<G.BarredAbilities>((g, ctx) => g.Which?.GetResolvedValue() switch
        {
            null => new AbilitiesOf(),
            G.NonManaAbilities nonMana => new AbilitiesOf(NonMana: true, NonLoyalty: nonMana.OrLoyalty),
            // "Of artifacts, creatures, or enchantments": permanents of any of those kinds; "of cards in graveyards": cards there.
            G.AbilitiesOfKinds of => new AbilitiesOf(of.Sources.GetResolvedValue() switch
            {
                ManyOf<G.PluralKind> kinds when kinds.Items.Select(x => Lower(x, ctx) as Term).ToList() is var terms && terms.All(x => x is not null) =>
                    new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: terms)),
                G.CardsInZones cards => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef(cards.Zone.ToString(), new PlayerSelector(PlayerKind.EachPlayer)))),
                _ => LowerAs<Selector>(of.Sources, ctx),
            }),
            _ => Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.BarredAbilities)),
        });
        // "That player can't activate abilities that aren't mana abilities."
        Rule<G.CantActivate>((g, ctx) =>
            new CantPlay(ctx.Subject ?? Actor(ctx), "Activate", null, null, LowerAs<Selector>(g.Abilities, ctx), g.Period is null ? null : DurationOf(Lower(g.Period, ctx))));
        // "Has base power and base toughness each equal to its mana value."
        Rule<G.BaseStatsEqualTo>((g, ctx) => new SetStats(ctx.Subject, "PowerAndToughness", LowerAs<Quantity>(g.Amount, ctx)));
        // "Loses all other abilities" (the ones the same sentence gives are kept: SelfReferenceRepair.SharedSubject puts the loss first).
        Rule<G.LosesOtherCharacteristics>((g, ctx) => g.Kinds.GetResolvedValue() is G.CharacteristicKind.Abilities
            ? new LoseAllAbilities(ctx.Subject)
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.LosesOtherCharacteristics)));
        // "Count the number of permanents you control. Your life total becomes that number."
        Rule<G.CountTheNumber>((g, ctx) => new Tally(LowerAs<Quantity>(g.Number, ctx)));
    }
}
