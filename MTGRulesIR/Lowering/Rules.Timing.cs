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
        // "If no creatures died this turn", "if no permanents left the battlefield this turn" (anyone's): the event not having happened.
        Rule<G.NothingHappenedThisTurn>((g, ctx) => new Not(new Happened(g.Event switch
        {
            G.NegatedTurnEvent.NoCreaturesDied => new NamedEvent(nameof(G.TurnEvent.CreatureDied)),
            _ => new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Permanent", "CardType")])), ["LeftTheBattlefield"]),
        }, g.Turn.ToString())));
    }
}
