using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>What can't happen to permanents and what players can't do, tokens said to be of a color or of what was chosen, and cards nobody chooses.</summary>
public sealed partial class Lowerer
{
    static readonly string[] _allColors = ["White", "Blue", "Black", "Red", "Green"];

    void RegisterProhibitions()
    {
        Rule<G.EachToldApart>((g, ctx) => LowerAs<Selector>(g.Who, ctx) is ObjectSelector players ? players with { Quantifier = Quantifier.Each } : Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.EachToldApart)));
        Rule<G.EveryonesZone>((zone, _) => new ZoneRef(zone.ToString()));
        Rule<G.ChosenAmount>((_, _) => new Special("ChosenNumber"));

        // "Target creature card and all other cards with the same name as that card from your graveyard".
        Rule<G.TargetCardAndNamesakes>((g, ctx) =>
        {
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers, zone: g.Zone) with { Kinds = [Kind("card")] };
            return new Union([
                new ObjectSelector(Quantifier.Target, filter, Binding: "namesake"),
                new ObjectSelector(Quantifier.All, filter with { Qualifiers = null, With = [new SharesCharacteristic("Name", new Reference("namesake", "that card"))] }, Other: true),
            ], Connective.And);
        });

        Rule<G.CantHappenTo>((g, ctx) =>
        {
            var subject = ctx.Subject ?? new Self();
            return g.What switch
            {
                G.CantHappen.Transform => new CantTransform(subject),
                G.CantHappen.PhaseIn => new CantPhase(subject, "In"),
                _ => (IrNode)new CantBeTurnedFaceUp(subject),
            };
        });

        Rule<G.CantBecomeUntapped>((g, ctx) =>
        {
            var held = new DoesntUntap(ctx.Subject ?? new Self(), new PhaseRef("UntapStep", Whose: new PlayerSelector(PlayerKind.ControllerOf, new Reference(null, "its"))));
            return g.Duration is null ? held
                // "For as long as you control this creature": as "doesn't untap during its controller's untap step for as long as …" is said.
                : DurationOf(Lower(g.Duration, ctx)) is While { Condition: { } condition } ? held with { If = condition }
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CantBecomeUntapped));
        });

        // "Each opponent who cast a spell this turn can't attack with creatures": theirs can't attack.
        Rule<G.CantAttackWithCreatures>((g, ctx) =>
            new CombatRestriction(new ObjectSelector(Quantifier.All, new ObjectFilter([Kind(G.CardType.Creature)], Controller: new Controlled(ctx.Subject ?? Actor(ctx)))), ["Attack"]));

        Rule<G.EachPlayerOtherThan>((g, ctx) =>
            new ObjectSelector(Quantifier.Each, new ObjectFilter([Kind("player")], With: [new Related(Relation.OtherThan, LowerAs<Selector>(g.Excluded, ctx))])));

        Rule<G.CardAtRandom>((g, ctx) =>
        {
            var filter = new ObjectFilter([Kind("card")], [new Qualifier("AtRandom", Vocabulary: "Manner")]);
            return new ObjectSelector(Quantifier.Count, g.Place.GetResolvedValue() switch
            {
                G.InPlayersZone zone => filter with { Zone = ZoneOf(zone.Zone, ctx) },
                G.ExiledWithSource exiled => filter with { With = [new Related(Relation.ExiledWith, LowerAs<Selector>(exiled.Source, ctx))], Zone = new ZoneRef("Exile") },
                _ => filter,
            }, Count: new Fixed(1));
        });

        // "Copy the next instant or sorcery spell you cast this turn when you cast it": as it's cast, that spell is copied.
        Rule<G.CopyNextSpell>((g, ctx) =>
        {
            if (LowerAs<Selector>(g.Spell, ctx) is not ObjectSelector { Filter: { } filter })
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CopyNextSpell));
            var with = filter.With?.Where(x => x is not CastBy).ToList();
            return new Delayed(
                new SpellCastEvent(new PlayerSelector(PlayerKind.You), new ObjectSelector(Quantifier.Any, filter with { With = with is { Count: > 0 } ? with : null }), NextThisTurn: true),
                new CopySpell(new Reference(null, "that spell")));
        });
    }
}
