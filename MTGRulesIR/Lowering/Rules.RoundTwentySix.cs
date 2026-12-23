namespace MTGRulesIR.Lowering;

/// <summary>
/// The twenty-sixth round: whether a permanent escaped, a player losing their unspent mana, a number another spell
/// has, the thing an event was about, a copy that keeps the copier's name, and a hand-wide discard and redraw.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundTwentySix()
    {
        // "Sacrifice it unless it escaped": whether this permanent was cast for its escape cost.
        Rule<G.CastWithEscape>((g, ctx) => new WasCastWith(new Self(), "Escaped"));
        // "That player loses all unspent mana", "each player loses all unspent mana".
        Rule<G.LosesUnspentMana>((g, ctx) => new LoseUnspentMana(Actor(ctx)));
        // "All permanents with that spell's mana value": the number the spell the trigger is about has.
        Rule<G.WithObjectsCharacteristic>((g, ctx) =>
            new CharacteristicBound([g.Characteristic.ToString()], new CharacteristicOf(new Reference(null, "that spell"), g.Characteristic.ToString()), Comparison.Equal));
        // "The power of the creature that died" is the creature the trigger is about; "the card you exiled" is what
        // the step before acted on.
        Rule<G.ObjectNamedByEvent>((g, ctx) =>
            g.Event == G.ObjectEventClause.Died
                ? new Reference(null, "that creature")
                : new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("any")])));
        // "Except his name is {this}": the copy keeps the name of what became it; "and it's legendary in addition to
        // its other types" is a change beside it.
        Rule<G.CopyRenamed>((g, ctx) =>
            g.OtherChange is null ? new KeepsName()
            : g.OtherChange.Kind is { Legendary: true, Stats: null, Subtypes: null, Types: null }
                ? Seq(new KeepsName(), new BecomesAspect(new Reference(null, "it"), [new Term("Legendary", nameof(G.Supertype))], InAddition: true))
                : g.OtherChange.Kind.Additional is not G.CopyTypeAddition.CreatureTypes ? Seq(new KeepsName(), Described(g.OtherChange.Kind, ctx))
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CopyRenamed)));
        // "Any player may activate this ability but only as a sorcery."
        Rule<G.EndbringersRevelRule>((g, ctx) => new ActivationLimits([new Timing(nameof(TimingKind.AnyPlayer)), new Timing(nameof(TimingKind.SorcerySpeed))]));
        // "(Your devotion to a color is …)": reminder text, a rule the engine has.
        Rule<G.DevotionDefinition>((g, ctx) => null);
        // "You get an emblem with '…' and '…'": an emblem for each ability.
        Rule<G.GetEmblemWithTwoAbilities>((g, ctx) =>
            Seq(new CreateEmblem(ctx.Subject ?? Actor(ctx), AsAbility(Lower(g.First, ctx), ctx, g.First)),
                new CreateEmblem(ctx.Subject ?? Actor(ctx), AsAbility(Lower(g.Second, ctx), ctx, g.Second))));
        // "Destroy up to three target creatures and/or other planeswalkers."
        Rule<G.SorinLordOfInnistradEffect>((g, ctx) =>
            new Destroy(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [Kind(G.CardType.Creature), Kind(G.CardType.Planeswalker)]), new Fixed(3), UpTo: true, Other: true, Binding: ctx.Bind(g))));
        // "Each player discards their hand, then draws cards equal to the greatest number of cards a player discarded this way."
        Rule<G.WhisperingMadnessRule>((g, ctx) =>
            Seq(new Discard(new PlayerSelector(PlayerKind.EachPlayer), new Special("All")),
                new Draw(new PlayerSelector(PlayerKind.EachPlayer), new Special("MostByAPlayer"))));
    }
}
