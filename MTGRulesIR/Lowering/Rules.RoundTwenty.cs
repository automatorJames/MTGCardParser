namespace MTGRulesIR.Lowering;

/// <summary>
/// The twentieth round: more glyphs the grammar matches that had no rule: what was put into a zone this turn, what a
/// creature devoured, sharing a name or mana value with a card, being attached, ties for the greatest or least, damage
/// a player was dealt this turn, the times an ability was activated, and a life total exchanged with a creature's stat.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwenty()
    {
        // "If a creature card was put into your graveyard from anywhere this turn", "if a permanent was put into your
        // hand from the battlefield this turn": the zone it was put into is the subject's.
        Rule<G.ObjectPutIntoZoneThisTurn>((g, ctx) =>
        {
            var zone = g.Zone.GetResolvedValue() switch
            {
                G.PlayersZone players => ZoneOf(players, ctx),
                G.NonBattlefieldZone named => new ZoneRef(named.ToString()),
                _ => null,
            };
            if (zone is null || g.Turn != G.TurnSpan.ThisTurn || g.Origin is G.ArrivalOrigin.FromLibrary or G.ArrivalOrigin.FromElsewhere || LowerAs<Selector>(g.Object, ctx) is not ObjectSelector moved)
                return Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.ObjectPutIntoZoneThisTurn));
            var arrival = g.Origin == G.ArrivalOrigin.FromBattlefield ? nameof(ObjectEventKind.PutIntoZoneFromTheBattlefield) : nameof(ObjectEventKind.PutIntoZone);
            return new Happened(new ObjectEvent(moved with { Filter = (moved.Filter ?? new ObjectFilter()) with { Zone = zone } }, [arrival]), "ThisTurn");
        });
        // "For each creature it devoured".
        Rule<G.PermanentsDevoured>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: Lower(g.Kind, ctx) is Term kind ? [kind] : null, With: [new Related(Relation.DevouredBy, new Self())])));
        // "If it has the same mana value as the revealed card", "if it has the same name as a permanent".
        Rule<G.SharesCharacteristicWith>((g, ctx) =>
            new IsKind(LowerAs<Selector>(g.Subject, ctx), [Kind("card"), Kind("spell"), Kind("permanent")],
                Qualified: new ObjectFilter(With: [new SharesCharacteristic(g.Characteristic.ToString(), LowerAs<Selector>(g.Other, ctx), Negated: g.Negated)])));
        // "As long as {this} is attached to a creature", "if that equipment was attached to a creature".
        Rule<G.PermanentIsAttached>((g, ctx) => new Did(new Remains(LowerAs<Selector>(g.Attachment, ctx), ctx.TextOf(g)?.Contains(" was attached ") == true ? "WasAttached" : "Attached")));
        // "If two or more creatures are tied for least power": what the choice after it is made among.
        Rule<G.TiedForExtreme>((g, ctx) => new TiedForExtreme(g.Extreme.ToString(), g.Characteristic?.ToString()));
        // "This spell can't be countered and the damage can't be prevented", "instead it deals 10 damage to that
        // permanent or player and the damage can't be prevented": the damage is said to be unpreventable before it's dealt.
        Rule<G.AndDamageCantBePrevented>((g, ctx) =>
        {
            if (Lower(g.Rule, ctx) is not DamageCantBePrevented rule)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.AndDamageCantBePrevented));
            return Lower(g.Effect, ctx) switch
            {
                Instead instead => new Instead(Seq(rule, instead.Effect)),
                Effect effect => Seq(rule, effect),
                _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.AndDamageCantBePrevented)),
            };
        });
        // "If an opponent was dealt 7 or more damage this turn", "if a player was dealt 6 or more combat damage this turn".
        Rule<G.PlayerDealtDamageAmount>((g, ctx) =>
        {
            var player = g.Player.GetResolvedValue() is G.WhichPlayer which ? Player(which) : LowerAs<Selector>(g.Player, ctx);
            return player is null || g.Turn != G.TurnSpan.ThisTurn
                ? Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.PlayerDealtDamageAmount))
                : new Happened(new PlayerAction(player, g.Combat == true ? "WasDealtCombatDamageAmount" : "WasDealtDamageAmount", Count: new Bound(QuantityOf(g.Amount.Count), Comparison.GreaterOrEqual)), "ThisTurn");
        });
        // "If this ability has been activated four or more times this turn".
        Rule<G.AbilityActivatedTimes>((g, ctx) => new CompareCount(new Special("TimesActivatedThisTurn"), Comparison.GreaterOrEqual, QuantityOf(g.Count.Count)));
        // "Exchange target opponent's life total with this creature's toughness".
        Rule<G.ExchangeLifeTotalWithStat>((g, ctx) =>
            LowerAs<Selector>(g.Player, ctx) is { } player && Lower(g.Stat, ctx) is CharacteristicOf stat
                ? new ExchangeLifeWithStat(player, stat)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ExchangeLifeTotalWithStat)));
    }
}
