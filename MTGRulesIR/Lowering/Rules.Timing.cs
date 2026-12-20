namespace MTGRulesIR.Lowering;

/// <summary>
/// Lowering for timing and one-shot trigger sentences: "during any turn you attacked with …", and the like.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterTiming()
    {
        // "During any turn you attacked with this creature, you may play that card": the play lasts while the card stays exiled,
        // and holds only in a turn you attacked with it (Happened, judged as the permission is used).
        Rule<G.DuringAnyTurnYouAttackedWith>((g, ctx) =>
        {
            var attacked = new Happened(new PlayerAction(new PlayerSelector(PlayerKind.You), nameof(G.PastPlayerAction.AttackedWith), LowerAs<Selector>(g.What, ctx)), nameof(G.TurnSpan.ThisTurn));
            var exiled = new While(new Did(new Remains(new ObjectSelector(Quantifier.Those, new ObjectFilter()), "Exiled")));
            return WithSubject(ctx, g.Subject, () => LowerAs<Effect>(g.Predicate, ctx) switch
            {
                Optional { Effect: PlayCard play } may when play.Duration is null && play.If is null => may with { Effect = play with { Duration = exiled, If = attacked } },
                PlayCard play when play.Duration is null && play.If is null => play with { Duration = exiled, If = attacked },
                _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.DuringAnyTurnYouAttackedWith)),
            });
        });
        // "When you spend this mana to cast a dragon creature spell, you gain 2 life": a trigger the mana carries (Game.RidersOnCasting).
        // ("… this turn" adds nothing: the mana is gone by the end of the step.)
        Rule<G.ManaSpentTrigger>((g, ctx) => new ManaSpentRider(LowerAs<Selector>(g.Spell, ctx), LowerAs<Effect>(g.Effect, ctx), Trigger: true));
        // "Put two +1/+1 counters and a flying counter on target attacking creature": both on the one permanent, the second
        // placement naming the first's target rather than targeting again.
        Rule<G.PlaceTwoKindsOfCounters>((g, ctx) =>
        {
            if (g.Action != G.CounterAction.Put || Lower(g.First, ctx) is not CounterSpec first || Lower(g.Second, ctx) is not CounterSpec second)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PlaceTwoKindsOfCounters));
            var objects = LowerAs<Selector>(g.Place.Permanent, ctx);
            var again = objects is ObjectSelector { Quantifier: Quantifier.Target, Binding: { } binding } ? new Reference(binding, ctx.TextOf(g.Place.Permanent)) : objects;
            return new Sequence([new PutCounters(objects, first), new PutCounters(again, second)]);
        });
        // "Create a 1/1 white human soldier creature token and a food token", "… a clue token, a food token, and a treasure token":
        // each made in turn, by the clause's subject where it's another player ("enchanted opponent creates …").
        Rule<G.CreateSeveralTokens>((g, ctx) =>
        {
            if (g.Tokens.Conjunction == Glyphotype.Conjunction.Or)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CreateSeveralTokens));
            var creator = ctx.Subject is PlayerSelector { Kind: PlayerKind.You } ? null : ctx.Subject is PlayerSelector or Reference ? ctx.Subject : null;
            List<Effect> steps = [];
            foreach (var item in g.Tokens.Items)
            {
                var token = Lower(item, ctx);
                steps.Add(new CreateTokens(TokenOf(token, ctx, item), token is TokenSpecWithCount counted ? counted.Count : null, Player: creator));
            }
            return new Sequence(steps);
        });
        // "If you put a counter on a creature this turn": by you (the counters' placer); "if a counter was put on {this} this turn": by anyone.
        Rule<G.CounterPutThisTurn>((g, ctx) =>
        {
            var who = LowerAs<Selector>(g.Who, ctx);
            if (g.Placer == G.CounterPutBy.YouPut)
                return who is ObjectSelector onto
                    ? new Happened(new EffectEvent(new PutCounters(onto, new CounterSpec(null, null))), g.Turn.ToString())
                    : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.CounterPutThisTurn));
            return new Happened(new ObjectEvent(who, [nameof(ObjectEventKind.CountersPut)]), g.Turn.ToString());
        });
        // "If no creatures died this turn", "if no permanents left the battlefield this turn" (anyone's): the event not having happened.
        Rule<G.NothingHappenedThisTurn>((g, ctx) => new Not(new Happened(g.Event switch
        {
            G.NegatedTurnEvent.NoCreaturesDied => new NamedEvent(nameof(G.TurnEvent.CreatureDied)),
            G.NegatedTurnEvent.NoCreaturesAttacked => new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")])), ["Attacked"]),
            _ => new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Permanent", "CardType")])), ["LeftTheBattlefield"]),
        }, g.Turn.ToString())));
    }
}
