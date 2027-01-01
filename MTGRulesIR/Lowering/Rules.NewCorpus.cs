using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Grammar added for the cards new to the corpus (2026-12-19) that needed lowering rules of its own.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterNewCorpus()
    {
        // "For each opponent dealt damage": in a duel there is exactly one when the trigger fires,
        // even if multiple members of the group dealt damage together.
        Rule<G.OpponentsDealtDamage>((g, ctx) =>
        {
            var you = new PlayerSelector(PlayerKind.You);
            var dealers = new ObjectSelector(Quantifier.Any,
                new ObjectFilter(Kinds: [Kind(g.Kind)], Controller: new Controlled(you)), new Special("OneOrMore"));
            var trigger = new ObjectEvent(dealers, [g.Combat ? "DealsCombatDamageToAnOpponent" : "DealsDamageToAnOpponent"]);
            Effect benefit = g.Benefit switch
            {
                G.DamageBenefit.Treasure => new CreateTokens(new TokenSpec(Predefined: "Treasure"), new Fixed(1)),
                G.DamageBenefit.ExileTop => new Exile(TopOfLibrary(new Fixed(1), new PlayerSelector(PlayerKind.ThatPlayer))),
                G.DamageBenefit.Draw => new Optional(new Draw(you, new Fixed(1)), you),
                _ => throw new ArgumentOutOfRangeException()
            };
            return new TriggeredAbility(trigger, benefit);
        });
        // "Creatures with no abilities": neither abilities nor keywords (Filters, AbilityPresence).
        Rule<G.WithNoAbilities>((g, ctx) => Q("NoAbilities", "AbilityPresence", negated: g.No != true));
        // "The "legend rule" doesn't apply to tokens you control": those permanents are exempt (Game.LegendRule).
        Rule<G.LegendRuleExemption>((g, ctx) => new StaticAbility(new LegendRuleOff(Group(g.Permanents, Quantifier.All, ctx))));
        // "Only if you've been attacked this step" (the Portal fogs): two-player, so an opponent controls a creature attacking you
        // (and not a planeswalker of yours).
        Rule<G.BeenAttacked>((g, ctx) =>
            new Controls(new PlayerSelector(PlayerKind.AnyOpponent), new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], With: [new InCombatWith(new PlayerSelector(PlayerKind.You), nameof(CombatRelation.Attacking))]))));
        // "Enters with a number of +1/+1 counters on it equal to the amount of mana spent to cast it": counters it enters with, counted after.
        Rule<G.EntersWithNumberOfCounters>((g, ctx) =>
            new PutCounters(null, new CounterSpec(PatternOf(g.Kind), LowerAs<Quantity>(g.Amount, ctx), g.Additional)));
        // "Each opponent faces a villainous choice — that player sacrifices a creature, or you create a Dalek": the clause's
        // subject picks one (ChoiceOf's Chooser); each option has its own subject, or none (the controller's).
        Rule<G.FacesVillainousChoice>((g, ctx) =>
        {
            // ("Target creature's owner shuffles it into their library, then faces a villainous choice": with no subject of its
            // own, the player the sentence was about.)
            var chooser = ctx.Subject ?? new Reference(null, "that player");
            Effect Option(G.Subject subject, object predicate)
            {
                var previous = ctx.Subject;
                ctx.Subject = subject is null ? null : LowerAs<Selector>(subject, ctx);
                try
                {
                    return LowerAs<Effect>(predicate, ctx);
                }
                finally
                {
                    ctx.Subject = previous;
                }
            }
            return new ChoiceOf([Option(g.FirstSubject, g.First), Option(g.SecondSubject, g.Second)], Chooser: chooser);
        });
        // "Defending player has a rad counter", "you have three or more experience counters": a player's counters of a kind
        // ("a" is one or more; the engine's HasCountersCondition reads a player's counters by kind).
        Rule<G.PlayerHasCounters>((g, ctx) =>
            new HasCountersCondition(
                g.Player.GetResolvedValue() is G.WhichPlayer which ? Player(which) : LowerAs<Selector>(g.Player, ctx),
                new CounterSpec(PatternOf(g.Kind), g.Count.GetResolvedValue() is G.AtLeastCount atLeast
                    ? new Bound(QuantityOf(atLeast.Count), Comparison.GreaterOrEqual)
                    : QuantityOf((G.Quantity)g.Count.GetResolvedValue()))));
        // "Target player loses all rad counters".
        Rule<G.LosesAllCountersOfKind>((g, ctx) => new RemoveCounters(ctx.Subject ?? Actor(ctx), new CounterSpec(PatternOf(g.Kind), new Special("All"))));
        // Walker tokens' reminder text: the token is spelled out where it's created (see PredefinedTokens).
        Rule<G.WalkerReminder>((g, ctx) => null);
        // "Unless you have two or more opponents" (the Battlebond lands): never, two-player, but counted rather than assumed.
        Rule<G.MultipleOpponents>((g, ctx) => new CompareCount(new CountOf(new PlayerSelector(PlayerKind.EachOpponent)), Comparison.GreaterOrEqual, new Fixed(2)));
        // "Once during each of your turns, you may cast a creature spell from your graveyard": a standing permission during your
        // turns and its once-each-turn limit, the limit read by the engine from the ability after the permission.
        Rule<G.OncePerTurnCast>((g, ctx) =>
        {
            var you = new PlayerSelector(PlayerKind.You);
            ZoneRef from = g.Spell.From?.GetResolvedValue() switch
            {
                G.CastFrom.Graveyard => new ZoneRef(nameof(Zone.Graveyard), you),
                G.CastFrom.Hand => new ZoneRef(nameof(Zone.Hand), you),
                G.CastFrom.Exile => new ZoneRef(nameof(Zone.Exile)),
                _ => null,
            };
            // "You may cast a spell from your hand by paying life equal to its mana value rather than paying its mana cost": another cost for
            // what can be cast anyway.
            if (g.Using?.GetResolvedValue() is G.ByPayingOther { Payment: G.InsteadOfMana.LifeEqualToManaValue } && g.Spell.From?.GetResolvedValue() is null or G.CastFrom.Hand
                && Lower(g.Spell, ctx) is ObjectSelector { Filter: var any })
            {
                var kinds = any.Qualifiers?.Where(x => x.Vocabulary != nameof(G.CastFrom)).ToList();
                var cast = new CastBy(you, "Cast", From: g.Spell.From is null ? null : nameof(Zone.Hand));
                return new AbilityGroup([
                    new AlternativeCost(new PayLife(new CharacteristicOf(new Self(), "ManaValue")), "Mana",
                        Spells: new ObjectSelector(Quantifier.All, any with { Qualifiers = kinds is { Count: > 0 } ? kinds : null, With = [.. any.With ?? [], cast, new CastDuring(new PhaseRef("Turn", Whose: you))] })),
                    new ActivationLimits([new Timing(nameof(TimingKind.OnceEachTurn))], ForCasting: true),
                ]);
            }
            if (from is null || Lower(g.Spell, ctx) is not ObjectSelector { Filter: var filter } spell)
                return Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.OncePerTurnCast));
            // Where it's cast from is the permission's zone, not a quality of the spell.
            var qualifiers = filter.Qualifiers?.Where(x => x.Vocabulary != nameof(G.CastFrom)).ToList();
            var what = spell with { Quantifier = Quantifier.Any, Count = null, UpTo = false, Filter = filter with { Qualifiers = qualifiers is { Count: > 0 } ? qualifiers : null } };
            var cost = g.Using?.GetResolvedValue() switch
            {
                G.ByPayingInstead or G.ByPayingOther => LowerAs<Cost>(g.Using, ctx),
                G.AdditionalCastPayment additional => LowerAs<Cost>(additional.Payment, ctx),
                _ => null,
            };
            return new AbilityGroup([
                new StaticAbility(new MayPlayFrom(you, [new Playable(nameof(G.PlayVerb.Cast), what)], from, g.Free == true, cost, new DuringPhase(new PhaseRef("Turn", Whose: you)))),
                new ActivationLimits([new Timing(nameof(TimingKind.OnceEachTurn))], ForCasting: true),
            ]);
        });
        // The Ring: "if you chose a creature other than {this} as your ring-bearer" (so it isn't the Ring-bearer), "if you don't control a
        // ring-bearer", "as long as {this} is your ring-bearer", "whenever you choose a creature as your ring-bearer".
        Rule<G.ChoseOtherRingBearer>((g, ctx) => new ObjectIs(new Self(), [RingBearer], Negated: true));
        Rule<G.IsYourRingBearer>((g, ctx) => new ObjectIs(new Self(), [RingBearer]));
        Rule<G.ControlRingBearer>((g, ctx) => new Controls(new PlayerSelector(PlayerKind.You),
            new ObjectSelector(Quantifier.Any, new ObjectFilter(Qualifiers: [new Qualifier(RingBearer.Value, Vocabulary: RingBearer.Vocabulary)])), Negated: g.Dont == true));
        Rule<G.ChooseRingBearer>((g, ctx) => new NamedEvent(nameof(EventKind.RingBearerChosen)));
        // The monarch: "if you're the monarch", "if an opponent is the monarch", "if there is no monarch" (Quantities reads who has it).
        Rule<G.IsTheMonarch>((g, ctx) => g.Who switch
        {
            G.MonarchHolder.NotYou => new Not(Monarch(PlayerKind.You)),
            G.MonarchHolder.AnOpponent => Monarch(PlayerKind.AnyOpponent),
            G.MonarchHolder.DefendingPlayer => Monarch(PlayerKind.DefendingPlayer),
            G.MonarchHolder.ThatPlayer => Monarch(PlayerKind.ThatPlayer),
            G.MonarchHolder.NoOne => new Not(Monarch(PlayerKind.AnyPlayer)),
            _ => Monarch(PlayerKind.You),
        });
        // The initiative: "if you have the initiative", "if you or a player you're attacking has the initiative" (Quantities
        // reads who has it).
        Rule<G.HasTheInitiative>((g, ctx) => g.Who switch
        {
            G.InitiativeHolder.NotYou => new Not(Initiative(PlayerKind.You)),
            G.InitiativeHolder.AnOpponent => Initiative(PlayerKind.AnyOpponent),
            G.InitiativeHolder.DefendingPlayer => Initiative(PlayerKind.DefendingPlayer),
            G.InitiativeHolder.YouOrDefendingPlayer => new Or([Initiative(PlayerKind.You), Initiative(PlayerKind.DefendingPlayer)]),
            G.InitiativeHolder.NoOne => new Not(Initiative(PlayerKind.AnyPlayer)),
            _ => Initiative(PlayerKind.You),
        });
        // Voting: "starting with you, each player votes for death or torture" (Vote), "if death gets more votes" (VoteWon), "for
        // each time vote" (VoteCount). An option is named by its own words.
        Rule<G.PlayersVote>((g, ctx) =>
            Regex.Match(ctx.TextOf(g) ?? "", @"votes for (.+?) or (.+?)(?:, then those votes are revealed)?$") is { Success: true } options
                ? new Vote([options.Groups[1].Value.Trim(), options.Groups[2].Value.Trim()], Secret: g.Secretly == true)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PlayersVote)));
        Rule<G.StartingWithYou>((g, ctx) => LowerAs<Effect>(g.Vote, ctx));
        Rule<G.EachPlayerPaysAnyMana>((g, ctx) => new EachPlayerPaysAnyMana());
        // "This creature can't attack a player it has already attacked this turn" (Combat.AttackForbidden reads the turn's attacks).
        Rule<G.CantAttackSamePlayer>((g, ctx) => new StaticAbility(new CombatRestriction(new Self(), ["Attack"], Recipient: "APlayerItAttackedThisTurn")));
        Rule<G.EachPlayerVotes>((g, ctx) => LowerAs<Effect>(g.Vote, ctx));
        // "…, then those votes are revealed": a secret vote's votes are known once cast; nothing more happens.
        Rule<G.VotesAreRevealed>((g, ctx) => new Sequence([]));
        // "Where x is a number from 0 to 5 chosen at random".
        Rule<G.RandomNumberRange>((g, ctx) => new RandomNumber(QuantityOf(g.Min), QuantityOf(g.Max)));
        // "Each player votes for a nonland permanent you don't control", and "exile each permanent with the most votes or tied
        // for most votes".
        Rule<G.PlayersVoteForObject>((g, ctx) => new Vote([], Secret: g.Secretly == true, Candidates: LowerAs<Selector>(g.Candidate, ctx)));
        Rule<G.MostVotedEffect>((g, ctx) => g.Verb switch
        {
            G.MostVotedVerb.Destroy => new Destroy(new MostVoted()),
            G.MostVotedVerb.Return when g.ToHand == true => new ChangeZone(new MostVoted(), new ZoneRef("Hand", new PlayerSelector(PlayerKind.You))),
            G.MostVotedVerb.Return => null,
            _ => new Exile(new MostVoted()),
        });
        Rule<G.AdditionalVote>((g, ctx) => new StaticAbility(new AdditionalVote()));
        Rule<G.AdditionalVoteReminder>((g, ctx) => null);
        Rule<G.VoteOutcome>((g, ctx) => new VoteWon(Regex.Replace(ctx.TextOf(g) ?? "", @" gets more votes.*$", "").Trim(), g.OrTied == true));
        Rule<G.VotesFor>((g, ctx) => new VoteCount(Regex.Replace(ctx.TextOf(g) ?? "", @" votes?$", "").Trim()));
        // "Target opponent becomes the monarch": the keyword action, done by that player.
        Rule<G.BecomesTheMonarch>((g, ctx) => new KeywordAction([new KeywordInstance("BecomeTheMonarch")], Objects: ctx.Subject ?? Actor(ctx)));
        // "If you have a full party": four creatures in the party (Quantities counts it, up to one each of cleric, rogue, warrior, wizard).
        Rule<G.HasFullParty>((g, ctx) =>
        {
            var party = new CompareCount(new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], With: [new Related(Relation.InPartyOf, Player(g.Player))]))),
                Comparison.GreaterOrEqual, new Fixed(4));
            return g.Dont == true ? new Not(party) : party;
        });
        // "Whenever an opponent draws a card except the first one they draw in each of their draw steps" after "when this creature enters and".
        Rule<G.DrawTriggerEvent>((g, ctx) =>
        {
            var player = Lower(g.Player, ctx) as Selector ?? new PlayerSelector(PlayerKind.AnyPlayer);
            return new EffectEvent(new Draw(player, new Fixed(1), ExceptFirstDraw: g.ExceptFirst is null ? null : true));
        });
        // "As {this} enters, choose two abilities from among first strike, vigilance, and lifelink": distinct keyword options recorded on the permanent.
        Rule<G.ChooseAbilities>((g, ctx) =>
        {
            List<IrNode> other = [];
            var keywords = KeywordsOf(g.Abilities, ctx, other);
            if (other.Count > 0 || keywords.Count == 0 || QuantityOf(g.Count) is not Fixed { Value: > 0 and var count })
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ChooseAbilities));
            return new ChooseOption(Actor(ctx), keywords.Select(k => new Term(k.Keyword, "Option")).ToList(), count == 1 ? null : count);
        });
        // "Humans you control have each of the chosen abilities": the keyword abilities recorded on the source.
        Rule<G.ChosenAbility>((g, ctx) => new KeywordInstance("ChosenKeyword"));
    }

    /// <summary>The Ring-bearer, as a permanent's designation (the engine reads it from the player's Ring).</summary>
    static readonly Term RingBearer = new("RingBearer", "PermanentDesignation");

    static Condition Monarch(PlayerKind who) => new HasDesignation(new PlayerSelector(who), "Monarch");

    static Condition Initiative(PlayerKind who) => new HasDesignation(new PlayerSelector(who), "Initiative");
}
