using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 144: cards with an ability no other card has, much of it with "if", "x" and "for each".</summary>
public sealed class Parcel144Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public Func<GameState, Decision, DecisionResponse> Says;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (Says?.Invoke(state, decision) is { } said) return said;
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))], game.State.Monarch));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>"2-1": the cards this player has drawn and discarded so far.</summary>
    static string Flow(Game game, PlayerId? of = null)
    {
        var who = of ?? P0;
        return $"{game.Log.OfType<Drew>().Count(x => x.Player == who && x.Card is not null)}-{game.Log.OfType<Discarded>().Count(x => x.Player == who)}";
    }

    /// <summary>Does this in a main phase of the other player's turn, and goes on in your next.</summary>
    static void Theirs(Game game, Action does)
    {
        Turn(game, P1);
        does();
        Turn(game, P0);
    }

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    /// <summary>The next turn, with the day or night that the last one's spells make of it.</summary>
    static void Dawn(Game game, PlayerId player)
    {
        var spells = game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer);
        Turn(game, player);
        typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);
        Settle(game);
    }

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>Taps or uses it for mana with an empty pool: the symbols it made.</summary>
    static string Makes(Game game, ObjectId source)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == source || x is ActivateAbility use && use.Source == source), P0);
        game.TapsForManaByHand = [];
        var pool = game.P0().Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    /// <summary>The next roll of a die with so many sides shows this number.</summary>
    static void Roll(Game game, int number, int sides)
    {
        while (game.Rng.Copy().Next(1, sides + 1) != number) game.Rng.Next(1, sides + 1);
    }

    /// <summary>A step of combat in which the two players would declare different blocks.</summary>
    static void Blocking(Game game, (ObjectId, ObjectId)[] mine, (ObjectId, ObjectId)[] theirs)
    {
        (Of(game, P0).Rest.Blocking, Of(game, P1).Rest.Blocking) = (mine, theirs);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareBlockers]);
        Settle(game);
    }

    /// <summary>The library is these cards alone.</summary>
    static ObjectId[] Only(Game game, string cards, PlayerId? of = null)
    {
        game.Emit(new LibraryShuffled(of ?? P0, []));
        return Deck(game, cards, of);
    }

    static string Attacking(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order());

    static ObjectId Id(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    static ObjectId Walker(Game game, string name, int loyalty, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Counters(game, id, "loyalty")));
        Settle(game);
        return id;
    }

    /// <summary>These attack this planeswalker.</summary>
    static void Assail(Game game, ObjectId walker, params ObjectId[] attackers)
    {
        var player = Whose(game, attackers[0]);
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        foreach (var attacker in attackers) game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(walker))));
        Settle(game);
    }

    /// <summary>Activates an ability with this mana, and does no more.</summary>
    static void Act(Game game, ObjectId source, string mana, string text = "", PlayerId? by = null, bool settle = true)
    {
        Pool(game, mana, by);
        game.Take(Abilities(game, source, by).First(a => a.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        if (settle) Settle(game);
    }

    [Theory]
    [InlineData(20, true, "Hand")]
    [InlineData(19, true, "Graveyard")]
    [InlineData(20, false, "Graveyard")]
    public void Critical_Hit_returns_as_you_roll_a_natural_20(int roll, bool mine, string zone)
    {
        var game = Start();
        var (bear, roller) = (Mine(game), Put(game, "Arcane Investigator", mine ? P0 : P1));
        Say(game, "target", "Mine");
        var it = Play(game, "Critical Hit", "{1}{R}");
        Assert.Equal((true, Zone.Graveyard), (Has(game, bear, "DoubleStrike"), In(game, it)));
        Roll(game, roll, 20);
        Pay(game, roller, "{5}{U}", by: mine ? P0 : P1);
        Assert.Equal(zone, Zones(game, it));
        Turn(game, P1);
        Assert.False(Has(game, bear, "DoubleStrike"));
    }

    [Theory]
    [InlineData("Foe", "Battlefield,Hand")]
    [InlineData("Aethersnipe", "Hand,Battlefield")]
    public void Aethersnipe_returns_a_nonland_permanent_even_itself(string aim, string zones)
    {
        var game = Start(new Do(aim));
        var foe = Foe(game);
        Stone(game);
        Put(game, "Forest", P1);
        var it = Play(game, "Aethersnipe", "{5}{U}");
        Assert.Equal((zones, "Aethersnipe,Foe,Stone"), (Zones(game, it, foe), Offer(game)));
    }

    [Fact]
    public void Aethersnipe_evoked_returns_a_permanent_and_is_sacrificed()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Way(game, "Aethersnipe", "{1}{U}{U}", "with evoke");
        Assert.Equal("Graveyard,Hand", Zones(game, it, foe));
    }

    [Theory]
    [InlineData("A", "Hand,Graveyard,Graveyard,Graveyard")]
    [InlineData("B", "Graveyard,Hand,Graveyard,Graveyard")]
    public void Desecrator_Hag_returns_the_creature_card_of_greatest_power_or_one_of_those(string pick, string zones)
    {
        var game = Start(new Do(pick));
        ObjectId[] dead = [Grave(game, Body("A", 5, 1)), Grave(game, Body("B", 5, 5)), Grave(game, Body("C", 4, 9)), Grave(game, Body("D", 9, 9), P1)];
        Play(game, "Desecrator Hag", "{2}{B}{G}");
        Assert.Equal((zones, "A,B"), (Zones(game, dead), Offer(game)));
    }

    [Fact]
    public void Desecrator_Hag_counts_the_power_of_a_card_that_says_what_it_is()
    {
        var game = Start();
        ObjectId[] dead = [Grave(game, Body("A", 3, 3)), Grave(game, "Lord of Extinction"), Grave(game, Trick()), Grave(game, Trick())];
        As(game, "Desecrator Hag", "{2}{G}{G}");
        Assert.Equal("Graveyard,Hand,Graveyard,Graveyard", Zones(game, dead));
    }

    [Fact]
    public void Jackdaw_Savior_returns_a_cheaper_creature_card_as_a_flier_of_yours_dies()
    {
        var game = Start();
        var (one, two, three, rune) = (Grave(game, Body("One", cost: "{1}")), Grave(game, Body("Two", cost: "{2}")), Grave(game, Body("Three", cost: "{3}")), Grave(game, Trick()));
        var it = Play(game, "Jackdaw Savior", "{2}{W}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, Mine(game, cost: "{4}"));
        Dies(game, Foe(game, cost: "{4}", keywords: "Flying"));
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, one, two, three, rune));
        Dies(game, Mine(game, cost: "{2}", name: "Kite", keywords: "Flying"));
        Assert.Equal("Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, one, two, three, rune));
        Say(game, "target", "Two");
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard", "Kite,Two"), (Zones(game, one, two, three, rune), Offer(game)));
    }

    [Fact]
    public void Jackdaw_Savior_dying_with_a_cheaper_flier_returns_it_and_the_flier_something_cheaper_yet()
    {
        var game = Start(new Do("Kite|One"));
        var one = Grave(game, Body("One", cost: "{1}"));
        var kite = Mine(game, name: "Kite", cost: "{2}", keywords: "Flying");
        var it = Put(game, "Jackdaw Savior");
        Cast(game, "Wrath of God");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, kite, one, it));
    }

    [Fact]
    public void Scrap_Trawler_returns_a_cheaper_artifact_card_for_each_artifact_lost()
    {
        var game = Start(new Do("Two|One"));
        ObjectId Bit(string name, string cost) => Grave(game, Thing(name, cost, "Artifact"));
        var (one, two, three, ox) = (Bit("One", "{1}"), Bit("Two", "{2}"), Bit("Three", "{3}"), Grave(game, Body("Ox", cost: "{1}")));
        var it = Play(game, "Scrap Trawler", "{3}");
        Dies(game, Stone(game, P1));
        Dies(game, Mine(game));
        Assert.Equal("", HandOf(game));
        Dies(game, Stone(game));
        Assert.Equal(("One", "Graveyard"), (HandOf(game), Zones(game, two)));
        Dies(game, it);
        Assert.Equal(("One,Two", "Graveyard,Graveyard"), (HandOf(game), Zones(game, three, ox)));
        Assert.Equal("Stone,Two", Offer(game));
    }

    [Fact]
    public void Scrap_Trawler_sees_what_goes_with_it_and_no_artifact_exiled_or_discarded()
    {
        var game = Start(new Do("Two|One"));
        var (one, two) = (Grave(game, Thing("One", "{1}", "Artifact")), Grave(game, Thing("Two", "{2}", "Artifact")));
        Put(game, "Scrap Trawler");
        game.MoveToZone(Stone(game), Zone.Exile);
        game.MoveToZone(Held(game, Thing("Late", "{9}", "Artifact")), Zone.Graveyard);
        Settle(game);
        Assert.Equal("", HandOf(game));
        Stone(game);
        Cast(game, "Shatterstorm");
        Assert.Equal("Hand,Hand", Zones(game, one, two));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Storrev_Devkarin_Lich_returns_a_card_that_did_not_die_this_combat(bool walker)
    {
        var game = Start(new Do("Fallen|Ox"));
        var (ox, jace, rune) = (Grave(game, Body("Ox")), Grave(game, "Jace Beleren"), Grave(game, Trick()));
        var fallen = Mine(game, name: "Fallen");
        var aim = walker ? Walker(game, "Jace Beleren", 9, P1) : default;
        var it = Play(game, "Storrev, Devkarin Lich", "{1}{B}{B}{G}");
        Assert.True(Has(game, it, "Trample"));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        if (walker) Assail(game, aim, it); else Attack(game, it);
        Dies(game, fallen);
        Clash(game);
        Assert.Equal(("Graveyard,Hand,Graveyard,Graveyard", "Jace Beleren,Ox"), (Zones(game, fallen, ox, jace, rune), Offer(game)));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal(Zone.Hand, In(game, fallen));
    }

    [Theory]
    [InlineData("Rune", "Graveyard,Hand,Graveyard,Graveyard")]
    [InlineData("Ox", "Graveyard,Graveyard,Hand,Graveyard")]
    public void Vampire_Charmseeker_returns_a_card_from_any_graveyard_to_its_owners_hand(string pick, string zones)
    {
        var game = Start(new Do(pick));
        ObjectId[] dead = [Grave(game, Trick()), Grave(game, Trick(name: "Rune", type: "Instant"), P1), Grave(game, Body("Ox")), Grave(game, Thing("Stone", "{2}", "Artifact"))];
        var it = Play(game, "Vampire Charmseeker", "{6}{U}{B}");
        Assert.Equal((zones, "Ox,Rune,Trick", true), (Zones(game, dead), Offer(game), Has(game, it, "Flying")));
        if (pick == "Rune") Assert.Equal("Rune", HandOf(game, P1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ferocity_of_the_Hunt_brings_the_dead_creature_back_tapped_to_its_owner(bool stolen)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        if (stolen) game.Emit(new ControlChanged(foe, P0));
        Turn(game, P1);
        var it = As(game, "Ferocity of the Hunt", "{1}{G}");
        Assert.Equal(("3/2", true, foe), (PT(game, foe), Has(game, foe, "Deathtouch"), game.State.Object(it).AttachedTo));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, P1, true, "2/2", Zone.Graveyard), (In(game, foe), Whose(game, foe), Tapped(game, foe), PT(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData("first strike", "FirstStrike", "Mine")]
    [InlineData("lifelink", "Lifelink", "Mine")]
    [InlineData("lifelink", "Lifelink", "")]
    public void Ballroom_Brawlers_and_a_partner_gain_the_same_ability(string says, string keyword, string partner)
    {
        var game = Start(new Do(says: says));
        Say(game, "target", partner);
        var (mine, _) = (Mine(game), Foe(game));
        var it = Play(game, "Ballroom Brawlers", "{3}{W}{W}");
        Declare(game, it);
        Assert.Equal((keyword, partner == "" ? "" : keyword, "Mine"), (All(game, it, "FirstStrike", "Lifelink"), All(game, mine, "FirstStrike", "Lifelink"), Offer(game, "target")));
        Turn(game, P1);
        Assert.Equal(("", ""), (Kw(game, it), Kw(game, mine)));
    }

    [Fact]
    public void Matterbending_Mage_bounces_another_creature_and_slips_by_after_a_spell_with_x()
    {
        var game = Start(new Do("Foe"));
        var (foe, wall) = (Foe(game), Foe(game, name: "Wall"));
        var it = Play(game, "Matterbending Mage", "{2}{U}");
        Assert.Equal(("Hand", "Foe,Wall"), (Zones(game, foe), Offer(game)));
        string Blocked()
        {
            Assert.Equal("Matterbending Mage", Declare(game, it));
            var blocks = Blocks(game, (wall, it));
            game.Emit(new CombatEnded());
            return blocks;
        }
        Spell(game, "{3}");
        Say(game, "target", "P1");
        As(game, Trick("{X}{R}", "Instant"), "{2}{R}", by: P1);
        Assert.Equal("Wall", Blocked());
        Turn(game, P0, Step.Untap, Step.Main1);
        Cast(game, "Blaze");
        Assert.Equal("", Blocked());
        Turn(game, P0, Step.Untap);
        Assert.Equal("Wall", Blocked());
    }

    [Theory]
    [InlineData("{6}", "Battlefield")]
    [InlineData("{7}", "Graveyard")]
    public void Vulpine_Harvester_returns_an_artifact_no_dearer_than_the_power_of_the_attacking_Phyrexians(string cost, string zone)
    {
        var game = Start();
        var (rat, home, bear) = (Mine(game, 3, 3, "Rat", "Phyrexian Rat"), Mine(game, 5, 5, "Home", "Phyrexian"), Mine(game, 4, 4));
        var (stone, ox) = (Grave(game, Thing("Stone", cost, "Artifact")), Grave(game, Body("Ox")));
        var it = Play(game, "Vulpine Harvester", "{3}{W}");
        Declare(game, bear);
        Assert.Equal(Zone.Graveyard, In(game, stone));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Declare(game, it, rat, bear);
        Assert.Equal((zone, "Graveyard"), (Zones(game, stone), Zones(game, ox)));
        Assert.False(Tapped(game, home));
    }

    [Fact]
    public void Aggression_destroys_a_creature_that_did_not_attack_in_its_controllers_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Foe(game, type: "Wall", name: "Wall");
        Play(game, "Aggression", "{2}{R}");
        Assert.Equal(("FirstStrike,Trample", "Foe"), (All(game, foe, "FirstStrike", "Trample"), Offer(game)));
        Begin(game, Step.End);
        Turn(game, P1);
        Fight(game, [foe]);
        Begin(game, Step.End, P1);
        Turn(game, P0, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Insubordination_hurts_the_controller_of_a_creature_that_did_not_attack()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Insubordination", "{B}{B}");
        Begin(game, Step.End);
        Turn(game, P1);
        Fight(game, [foe]);
        Begin(game, Step.End, P1);
        Assert.Equal("18:20", Lives(game));
        Turn(game, P1, Step.End);
        Assert.Equal(("18:18", Zone.Battlefield), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData(0, 0, 1, 20)]
    [InlineData(1, 0, 1, 19)]
    [InlineData(0, 1, 2, 20)]
    [InlineData(1, -1, 0, 19)]
    public void Mindstorm_Crown_looks_at_the_hand_you_began_the_turn_with(int hand, int since, int after, int life)
    {
        var game = Start();
        Play(game, "Mindstorm Crown", "{3}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        for (var i = 0; i < hand; i++) Junk(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Before(game, () =>
        {
            if (since > 0) game.Draw(P0, since);
            if (since < 0) game.MoveToZone(game.State.Player(P0).Hand[0], Zone.Graveyard);
        });
        Assert.Equal((after, life, 20), (Hand(game), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Shadow Ox Ox Ox", true, "Battlefield")]
    [InlineData("Shadow Ox Ox Ox", false, "Graveyard")]
    [InlineData("Shadow Ox Trick Ox", true, "Graveyard")]
    [InlineData("Ox Shadow Ox Ox", true, "Graveyard")]
    [InlineData("Shadow Ox Trick Ox Ox", true, "Battlefield")]
    public void Nether_Shadow_rises_from_under_three_creature_cards(string grave, bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        ObjectId it = default;
        foreach (var x in grave.Split(' ')) _ = x switch { "Shadow" => it = Grave(game, "Nether Shadow"), "Ox" => Grave(game, Body("Ox")), _ => Grave(game, Trick()) };
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(zone, Zones(game, it));
    }

    [Fact]
    public void Nether_Shadow_is_cast_and_attacks_at_once()
    {
        var game = Start();
        var it = As(game, "Nether Shadow", "{B}{B}");
        Assert.Equal(("1/1", "Nether Shadow"), (PT(game, it), Declare(game, it)));
    }

    [Fact]
    public void Ob_Nixilis_Captive_Kingpin_profits_by_each_loss_of_exactly_1_life()
    {
        var game = Start();
        var it = Play(game, "Ob Nixilis, Captive Kingpin", "{2}{B}{R}");
        Assert.Equal("Flying,Trample", All(game, it, "Flying", "Trample"));
        var (ox, late) = (Deck(game, "Ox:0 Late:0") is [var a, var b] ? (a, b) : default);
        game.ChangeLife(P0, -1, "test");
        game.ChangeLife(P1, -2, "test");
        game.ChangeLife(P1, 1, "test");
        Settle(game);
        Assert.Equal((0, Zone.Library), (Counters(game, it), In(game, ox)));
        Turn(game, P1);
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        Assert.Equal((1, "Exile,Library"), (Counters(game, it), Zones(game, ox, late)));
        Begin(game, Step.End, P1);
        Turn(game, P0);
        Assert.True(CanCast(game, ox));
        Begin(game, Step.End);
        Turn(game, P0);
        Assert.False(CanCast(game, ox));
    }

    [Fact]
    public void Ob_Nixilis_Captive_Kingpin_adds_up_the_damage_of_one_combat()
    {
        var game = Start();
        var it = Put(game, "Ob Nixilis, Captive Kingpin");
        var (one, two) = (Mine(game, 1, 1, "One"), Mine(game, 1, 1, "Two"));
        Fight(game, [one, two]);
        Assert.Equal((18, 0), (Life(game, P1), Counters(game, it)));
        Turn(game, P0, Step.Untap);
        Fight(game, [one]);
        Assert.Equal((17, 1), (Life(game, P1), Counters(game, it)));
    }

    [Theory]
    [InlineData("{W}{U}", 2)]
    [InlineData("{W}{R}", 1)]
    [InlineData("{U}", 1)]
    [InlineData("{R}", 0)]
    [InlineData("{2}", 0)]
    public void Tablet_of_the_Guilds_gains_life_for_each_chosen_color(string cost, int life)
    {
        var game = Start();
        var left = new Queue<string>(["White", "Blue"]);
        Of(game).Says = (_, asked) => asked is ChooseOne one && one.Options.Any(x => x.Contains("Blue", StringComparison.OrdinalIgnoreCase)) ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(left.Peek(), StringComparison.OrdinalIgnoreCase)) is var at && left.Dequeue() is not null ? at : 0) : null;
        Play(game, "Tablet of the Guilds", "{2}");
        Assert.Empty(left);
        Spell(game, cost, by: P1);
        Assert.Equal("20:20", Lives(game));
        Spell(game, cost);
        Assert.Equal($"{20 + life}:20", Lives(game));
    }

    [Fact]
    public void Tokka_and_Rahzar_hurt_whoever_spends_less_mana_than_the_spells_mana_value()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        Foe(game, 9, 9);
        Mine(game, 9, 9);
        var it = Play(game, "Tokka & Rahzar, Terrible Twos", "{B}{R}");
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Menace")));
        Spell(game, "{1}{R}", by: P1);
        As(game, Trick("{0}", "Instant"), "", by: P1);
        Assert.Equal("20:20", Lives(game));
        As(game, "Gut Shot", "", by: P1);
        Assert.Equal("20:15", Lives(game));
        As(game, "Gut Shot", "");
        Assert.Equal("15:15", Lives(game));
        As(game, Trick("{X}{R}", "Instant"), "{2}{R}", by: P1);
        Assert.Equal("15:15", Lives(game));
    }

    [Fact]
    public void Tokka_and_Rahzar_cannot_be_countered()
    {
        var game = Start();
        var it = As(game, "Tokka & Rahzar, Terrible Twos", "{B}{B}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(1, true, "5/4")]
    [InlineData(1, false, "3/3")]
    [InlineData(2, true, "3/3")]
    public void Creepy_Puppeteer_makes_its_only_companion_a_4_3(int others, bool yes, string size)
    {
        var game = Start(new Do(yes: yes));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Creepy Puppeteer", "{3}{R}");
        Assert.True(Has(game, it, "Haste"));
        Declare(game, others == 1 ? [it, mine] : [it, mine, other]);
        Assert.Equal((size, "2/2"), (PT(game, mine), PT(game, other)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, mine));
    }

    [Theory]
    [InlineData("Mine Mine", 1)]
    [InlineData("Mine Stone", 0)]
    [InlineData("Mine token", 0)]
    [InlineData("Forest Forest", 0)]
    [InlineData("Mine theirs", 0)]
    public void Chrome_Replicator_brings_a_construct_if_two_of_your_permanents_share_a_name(string board, int made)
    {
        var game = Start();
        foreach (var x in board.Split(' ')) _ = x switch { "Mine" => Mine(game), "Stone" => Stone(game), "token" => Token(game, name: "Mine"), "theirs" => Foe(game, name: "Mine"), _ => Put(game, x) };
        Tire(game, [.. game.State.Battlefield.Where(x => x.Card.Name == "Forest").Select(x => x.Id)]);
        Play(game, "Chrome Replicator", "{5}");
        var tokens = Tokens(game).Where(x => x.Card.Name != "Mine").Select(x => Looks(game, x.Id)).ToList();
        Assert.Equal(made == 1 ? ["4/4 Colorless Artifact Creature Construct"] : [], tokens);
    }

    [Fact]
    public void Dawn_Evangel_returns_a_cheap_creature_card_as_a_creature_with_your_aura_dies()
    {
        var game = Start(new Do("Two"));
        var (two, three) = (Grave(game, Body("Two", cost: "{2}")), Grave(game, Body("Three", cost: "{3}")));
        Play(game, "Dawn Evangel", "{2}{W}");
        Dies(game, Mine(game, name: "Bare", cost: "{9}"));
        var theirs = Mine(game, name: "Theirs", cost: "{9}");
        Wear(game, "Pacifism", theirs, P1);
        Dies(game, theirs);
        Assert.Equal("", HandOf(game));
        var foe = Foe(game);
        Wear(game, "Pacifism", foe);
        Dies(game, foe);
        Assert.Equal(("Hand", "Graveyard", "Two"), (Zones(game, two), Zones(game, three), Offer(game)));
        var mine = Mine(game);
        Wear(game, "Holy Strength", mine);
        Dies(game, mine);
        Assert.Equal(Zone.Hand, In(game, mine));
    }

    [Fact]
    public void Infectious_Rage_leaps_at_random_to_a_creature_it_can_enchant()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        var it = Play(game, "Infectious Rage", "{1}{R}");
        Assert.Equal("5/2", PT(game, foe));
        var knight = Put(game, "Paladin en-Vec", P1);
        Mine(game, 4, 4, "One", keywords: "Shroud");
        Foe(game, 4, 4, "Two");
        Foe(game, 4, 4, "Three");
        var hosts = new HashSet<string>();
        Dies(game, foe);
        for (var i = 0; i < 12; i++)
        {
            Assert.Equal(Zone.Battlefield, In(game, it));
            var host = game.State.Object(it).AttachedTo.Value;
            Assert.Equal("6/3", PT(game, host));
            hosts.Add(game.State.Object(host).Card.Name);
            Dies(game, host);
            game.MoveToZone(host, Zone.Battlefield);
        }
        Assert.Equal(("One,Three,Two", 1, Zone.Battlefield), (string.Join(",", hosts.Order()), Of(game).Asked.OfType<ChooseTargets>().Count(), In(game, knight)));
    }

    [Fact]
    public void Infectious_Rage_stays_in_the_graveyard_with_no_creature_left()
    {
        var game = Start();
        var foe = Foe(game, 3, 1);
        var it = Play(game, "Infectious Rage", "{1}{R}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, foe, it));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Locked_in_the_Cemetery_taps_the_creature_with_five_cards_in_your_graveyard(int cards, bool tapped)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        for (var i = 0; i < cards; i++) Grave(game, Trick());
        for (var i = 0; i < 6; i++) Grave(game, Trick(), P1);
        Play(game, "Locked in the Cemetery", "{1}{U}");
        Assert.Equal(tapped, Tapped(game, foe));
        Tire(game, foe, other);
        Turn(game, P1, Step.Untap);
        Assert.Equal("TU", Turned(game, foe, other));
    }

    [Fact]
    public void Ghirapur_Orrery_gives_each_player_another_land_and_three_cards_for_an_empty_hand()
    {
        var game = Start();
        Play(game, "Ghirapur Orrery", "{4}");
        foreach (var who in new[] { P0, P1 })
        {
            Turn(game, who);
            for (var i = 0; i < 2; i++)
            {
                var land = Held(game, "Forest", who);
                game.Emit(new PriorityGiven(who));
                game.Take(game.LegalActions(who).OfType<PlayLand>().First(x => x.Card == land), who);
            }
            Assert.False(CanCast(game, Held(game, "Forest", who), who));
        }
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        foreach (var who in new[] { P1, P0 })
        {
            game.MoveToZone(game.State.Player(who).Hand[0], Zone.Graveyard);
            Turn(game, who, Step.Upkeep);
            Assert.Equal(3, Hand(game, who));
        }
        Assert.Equal(3, Hand(game, P1));
    }

    [Fact]
    public void Ghirapur_Orrery_draws_nothing_if_a_card_has_come_to_hand_meanwhile()
    {
        var game = Start();
        Put(game, "Ghirapur Orrery");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Before(game, () => Junk(game));
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(0, "Mine", 1)]
    [InlineData(0, "Foe", 1)]
    [InlineData(1, "Mine", 0)]
    public void Lord_Jyscal_Guado_investigates_in_each_turn_you_put_a_counter_on_a_creature(int by, string aim, int clues)
    {
        var game = Start(new Do(aim), new Do(aim));
        var (_, _) = (Mine(game), Foe(game));
        var it = Play(game, "Lord Jyscal Guado", "{1}{W}");
        Assert.True(Has(game, it, "Flying"));
        Begin(game, Step.End);
        Assert.Equal(0, On(game, "Clue"));
        Turn(game, P1);
        Cast(game, "Battlegrowth", new PlayerId(by));
        Begin(game, Step.End, P1);
        Assert.Equal((clues, 0), (On(game, "Clue"), On(game, "Clue", P1)));
        if (clues > 0) Pay(game, Id(game, "Clue"), "{2}", "draw");
        Turn(game, P0, Step.End);
        Assert.Equal((0, clues), (On(game, "Clue"), Hand(game)));
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(1, 2, 3)]
    [InlineData(0, 1, 0)]
    public void Voldaren_Ambusher_shoots_for_each_vampire_if_an_opponent_bled(int lost, int vampires, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        for (var i = 0; i < vampires; i++) Mine(game, type: "Vampire");
        Foe(game, name: "Count", type: "Vampire");
        Walker(game, "Jace Beleren", 5, P1);
        game.ChangeLife(P1, -lost, "test");
        game.ChangeLife(P1, lost, "test");
        game.ChangeLife(P0, -1, "test");
        Play(game, "Voldaren Ambusher", "{2}{R}");
        Assert.Equal(damage, Damage(game, foe));
        Assert.Equal(lost == 0 ? null : string.Join(",", Enumerable.Repeat("Mine", vampires).Concat(["Count", "Foe", "Jace Beleren", "Voldaren Ambusher"]).Order()), Offer(game));
    }

    [Theory]
    [InlineData(2, 0, "pay life", "18", 1, 1)]
    [InlineData(-1, 0, "sacrifice", "20", 0, 1)]
    [InlineData(-1, 1, "discard", "20", 1, 0)]
    [InlineData(0, 0, "", "20", 1, 1)]
    public void Starseer_Mentor_has_the_opponent_pay_if_your_life_changed(int change, int back, string choice, string life, int stones, int cards)
    {
        var game = Start();
        Stone(game, P1);
        Put(game, "Plains", P1);
        Junk(game, P1);
        var it = Play(game, "Starseer Mentor", "{3}{W}{B}");
        Assert.Equal("Flying,Vigilance", All(game, it, "Flying", "Vigilance"));
        if (change != 0) Gain(game, change);
        if (back != 0) Gain(game, back);
        Gain(game, 1, P1);
        Of(game, P1).Says = (_, asked) => asked switch
        {
            YesNo => new DecisionResponse(Yes: choice != "pay life"),
            ChooseOne one => DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(choice, StringComparison.OrdinalIgnoreCase)))),
            _ => null,
        };
        Begin(game, Step.End);
        Assert.Equal((int.Parse(life) + (choice == "pay life" ? 0 : 1), stones, cards), (Life(game, P1), On(game, "Stone", P1), Hand(game, P1)));
        Assert.Equal(1, On(game, "Plains", P1));
    }

    [Fact]
    public void Momentum_Rumbler_gets_a_first_strike_counter_and_then_strikes_twice()
    {
        var game = Start();
        var it = Play(game, "Momentum Rumbler", "{3}{R}");
        Declare(game, it);
        Assert.Equal((1, true, false), (Counters(game, it, "first strike"), Has(game, it, "FirstStrike"), Has(game, it, "DoubleStrike")));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal((1, true, 14), (Counters(game, it, "first strike"), Has(game, it, "DoubleStrike"), Life(game, P1)));
        Turn(game, P1);
        Assert.False(Has(game, it, "DoubleStrike"));
    }

    [Theory]
    [InlineData("{R}{W}", "Black Blue Green")]
    [InlineData("{2}", "Black Blue Green Red White")]
    public void Opal_Titan_wakes_to_an_opponents_creature_spell_and_shuns_its_colors(string cost, string aims)
    {
        var game = Start();
        var it = Play(game, "Opal Titan", "{2}{W}{W}");
        As(game, Body("Ox"), "{1}{G}");
        Spell(game, "{1}{G}", by: P1);
        Assert.Equal("White Enchantment", Looks(game, it));
        Turn(game, P1);
        var ox = As(game, Body("Ox", cost: cost), cost, by: P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, "4/4 White Creature Giant"), (In(game, ox), Looks(game, it)));
        Settle(game);
        foreach (var x in new[] { "One", "Two" }) Mine(game, 9, 9, x);
        Say(game, "", "One|Two", P1);
        string Aimed(string color, string spell)
        {
            Cast(game, spell, P1);
            return Offer(game, "", P1).Contains("Opal Titan") ? color : "";
        }
        Assert.Equal(aims, string.Join(" ", new[] { Aimed("Black", "Disfigure"), Aimed("Blue", "Unsummon"), Aimed("Green", "Giant Growth"), Aimed("Red", "Shock"), Aimed("White", "Swords to Plowshares") }.Where(x => x != "")));
    }

    [Theory]
    [InlineData("{1}{G}", "Snow-Covered Forest,Snow-Covered Forest", 1)]
    [InlineData("{1}{G}", "Forest,Snow-Covered Forest", 1)]
    [InlineData("{1}{G}", "Forest,Forest", 0)]
    [InlineData("{1}{R}", "Mountain,Snow-Covered Forest", 0)]
    [InlineData("{2}", "Snow-Covered Forest,Snow-Covered Forest", 0)]
    [InlineData("{R}{G}", "Mountain,Snow-Covered Forest", 1)]
    public void Boreal_Outrider_strengthens_a_creature_cast_with_snow_mana_of_its_color(string cost, string lands, int counters)
    {
        var game = Start();
        var it = Play(game, "Boreal Outrider", "{2}{G}");
        foreach (var land in lands.Split(',')) Put(game, land);
        var ox = As(game, Body("Ox", cost: cost), "");
        Assert.Equal((counters, 0, 2), (Counters(game, ox), Counters(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Keldon_Twilight_takes_a_creature_held_all_turn_from_a_player_in_whose_turn_none_attacked()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Keldon Twilight", "{1}{B}{R}");
        Turn(game, P1);
        var late = Foe(game, name: "Late");
        Begin(game, Step.End, P1);
        Assert.Equal("Battlefield,Graveyard,Battlefield", Zones(game, mine, foe, late));
        Turn(game, P1);
        Fight(game, [late]);
        Begin(game, Step.End, P1);
        Turn(game, P0);
        Dies(game, Mine(game, name: "Brief"));
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Battlefield", Zones(game, mine, late));
        Turn(game, P0);
        var new1 = Mine(game, name: "New");
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, new1));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("mine", 0)]
    [InlineData("grave", 0)]
    [InlineData("token", 0)]
    [InlineData("theirs", 1)]
    [InlineData("land", 1)]
    public void Guardian_Project_draws_for_a_creature_of_a_new_name(string given, int cards)
    {
        var game = Start();
        if (given == "mine") Mine(game, name: "Ox");
        if (given == "grave") Grave(game, Body("Ox"));
        if (given == "land") Grave(game, Thing("Ox", "", "Land"));
        if (given == "theirs") { Foe(game, name: "Ox"); Grave(game, Body("Ox"), P1); }
        Play(game, "Guardian Project", "{3}{G}");
        Come(game, Body("Theirs"), P1);
        Assert.Equal(0, Hand(game));
        Come(game, Body("Ox") with { IsToken = given == "token" });
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Guardian_Project_looks_again_as_it_resolves()
    {
        var game = Start();
        Put(game, "Guardian Project");
        Settle(game);
        var ox = Mine(game, name: "Ox");
        Before(game, () => game.MoveToZone(ox, Zone.Graveyard));
        Assert.Equal(0, Hand(game));
    }

    [Fact]
    public void Opal_Acrolith_wakes_to_each_creature_spell_and_sleeps_again()
    {
        var game = Start();
        var it = Play(game, "Opal Acrolith", "{2}{W}");
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("White Enchantment", Looks(game, it));
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P1);
            As(game, Body("Ox"), "{1}{G}", by: P1);
            Assert.Equal("2/4 White Creature Soldier", Looks(game, it));
            Turn(game, P0);
            Assert.Equal("2/4 White Creature Soldier", Looks(game, it));
            Pay(game, it, "", "enchantment");
            Assert.Equal(("White Enchantment", false), (Looks(game, it), Now(game, it).IsCreature));
        }
    }

    [Theory]
    [InlineData("", true, "20:20")]
    [InlineData("counter", true, "17:17")]
    [InlineData("counter", false, "20:20")]
    [InlineData("Holy Strength", true, "17:17")]
    [InlineData("their Holy Strength", true, "20:20")]
    [InlineData("Bonesplitter", true, "16:16")]
    public void Ian_the_Reckless_burns_you_and_a_target_if_it_is_modified(string with, bool yes, string lives)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Ian the Reckless", "{1}{R}");
        if (with == "counter") Count(game, it, "+1/+1", 1);
        else if (with != "") Wear(game, with.Replace("their ", ""), it, with.StartsWith("their") ? P1 : P0);
        Declare(game, it);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Breathless_Knight_grows_as_it_or_another_of_your_creatures_comes_from_the_graveyard()
    {
        var game = Start();
        var it = Play(game, "Breathless Knight", "{1}{W}{B}");
        Assert.Equal((0, "Flying,Lifelink"), (Counters(game, it), All(game, it, "Flying", "Lifelink")));
        Come(game, Body("Zombie", type: "Zombie"));
        game.MoveToZone(Grave(game, Body("Theirs"), P1), Zone.Battlefield, P1);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        game.MoveToZone(Grave(game, Body("Mine")), Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        As(game, Grave(game, "Gravecrawler"), "{B}");
        Assert.Equal(2, Counters(game, it));
        Dies(game, it);
        game.MoveToZone(it, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Lifeline_returns_the_dead_at_the_next_end_step_while_another_creature_lives()
    {
        var game = Start();
        Play(game, "Lifeline", "{5}");
        var (mine, foe, gone) = (Mine(game), Foe(game), Mine(game, name: "Gone"));
        game.Emit(new ControlChanged(foe, P0));
        Foe(game, name: "Last");
        foreach (var x in new[] { mine, foe, gone }) Dies(game, x);
        game.MoveToZone(gone, Zone.Exile);
        Assert.Equal("Graveyard,Graveyard,Exile", Zones(game, mine, foe, gone));
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield,Exile", P1), (Zones(game, mine, foe, gone), Whose(game, foe)));
    }

    [Fact]
    public void Lifeline_returns_none_of_those_that_die_together_or_alone()
    {
        var game = Start();
        Put(game, "Lifeline");
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Wrath of God");
        var late = Mine(game, name: "Late");
        Dies(game, late);
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, mine, foe, late));
    }

    [Fact]
    public void The_Sibsig_Ceremony_makes_a_zombie_druid_of_every_creature_you_cast()
    {
        var game = Start();
        Play(game, "The Sibsig Ceremony", "{B}{B}{B}");
        Assert.False(Castable(game, Held(game, Body("Ox", cost: "{3}{G}")), "{1}"));
        var put = Come(game, Body("Put"));
        var ox = As(game, Body("Ox", cost: "{3}{G}"), "{1}{G}");
        Assert.Equal(("Graveyard,Battlefield", "2/2 Black Creature Druid Zombie"), (Zones(game, ox, put), Made(game)));
        var rock = As(game, Body("Rock", cost: "{G}", keywords: "Indestructible"), "{G}");
        Assert.Equal((Zone.Battlefield, 2), (In(game, rock), Tokens(game).Count));
        Turn(game, P1);
        var theirs = As(game, Body("Theirs"), "{1}{G}", by: P1);
        Assert.Equal((Zone.Battlefield, 2, 0), (In(game, theirs), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Mirror_of_Life_Trapping_holds_the_last_creature_cast()
    {
        var game = Start();
        Play(game, "Mirror of Life Trapping", "{4}");
        var put = Come(game, Body("Put"));
        var ox = As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("Battlefield,Exile", Zones(game, put, ox));
        Turn(game, P1);
        var theirs = As(game, Body("Theirs"), "{1}{G}", by: P1);
        Assert.Equal(("Battlefield,Exile", P0), (Zones(game, ox, theirs), Whose(game, ox)));
        Turn(game, P0);
        var last = As(game, Body("Last"), "{1}{G}");
        Assert.Equal(("Battlefield,Battlefield,Exile", P1), (Zones(game, ox, theirs, last), Whose(game, theirs)));
    }

    [Theory]
    [InlineData("{2}{G}", "Graveyard,Graveyard")]
    [InlineData("{2}{G}{1}{G}", "Hand,Graveyard")]
    public void Murasa_Sproutling_kicked_returns_a_card_with_kicker(string mana, string zones)
    {
        var game = Start();
        var (titan, chalice, ox) = (Grave(game, "Kavu Titan"), Grave(game, "Kavu Titan", P1), Grave(game, Body("Ox")));
        var it = As(game, "Murasa Sproutling", mana);
        Assert.Equal((zones, "3/3", Zone.Graveyard), (Zones(game, titan, ox), PT(game, it), In(game, chalice)));
    }

    [Theory]
    [InlineData("{2}{G}", "Serra Angel", "")]
    [InlineData("{2}{G}{3}{U}", "Serra Angel", "4/4 White Creature Angel")]
    [InlineData("{2}{G}{3}{U}", "Elvish Hydromancer", "3/2 Green Creature Elf Wizard")]
    public void Elvish_Hydromancer_kicked_copies_a_creature_of_yours(string mana, string aim, string made)
    {
        var game = Start(new Do(aim));
        Put(game, "Serra Angel");
        Foe(game);
        var it = As(game, "Elvish Hydromancer", mana);
        Assert.Equal((made, "3/2"), (Made(game), PT(game, it)));
        if (made != "") Assert.Equal("Elvish Hydromancer,Serra Angel", Offer(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Doomsday_Excruciator_cast_leaves_each_player_six_cards(bool cast)
    {
        var game = Start();
        var mine = Deck(game, "A:1 B:1");
        foreach (var x in game.State.Player(P0).Library.Skip(8).ToList()) game.MoveToZone(x, Zone.Graveyard);
        foreach (var x in game.State.Player(P1).Library.Skip(4).ToList()) game.MoveToZone(x, Zone.Graveyard);
        var it = cast ? Play(game, "Doomsday Excruciator", "{B}{B}{B}{B}{B}{B}") : Enter(game, "Doomsday Excruciator");
        Assert.Equal((cast ? "A,B" : "", "", cast ? 6 : 8, 4, true), (ExileOf(game), ExileOf(game, P1), Library(game), Library(game, P1), Has(game, it, "Flying")));

        if (cast) Assert.Equal((true, false, false), (game.State.Object(mine[0]).FaceDown, game.State.Object(mine[0]).IsKnownTo(P0), game.State.Object(mine[1]).IsKnownTo(P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(cast ? "Forest" : "A", HandOf(game));
    }

    [Fact]
    public void Thousand_Year_Storm_copies_each_spell_for_those_before_it()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Spell(game, "{1}", by: P1);
        Play(game, "Thousand-Year Storm", "{4}{U}{R}");
        As(game, Body("Ox"), "{1}{G}");
        Cast(game, "Lightning Bolt");
        Assert.Equal("20:17", Lives(game));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal("17:17", Lives(game));
        Cast(game, "Shock");
        Assert.Equal("17:13", Lives(game));
        var (foe, second) = (Foe(game, 3, 3, "Foe"), Foe(game, 3, 3, "Second"));
        var aims = new Queue<string>(["P1", "Foe", "Second"]);
        Of(game).Says = (state, asked) => asked is ChooseTargets { Candidates.Count: > 1 } ask && aims.TryDequeue(out var aim) ? DecisionResponse.Of(ask.Candidates.Where(x => Name(state, x) == aim)) : null;
        Cast(game, "Lightning Bolt");
        Assert.Equal(("17:10", "Graveyard,Graveyard"), (Lives(game), Zones(game, foe, second)));
        Turn(game, P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal("17:7", Lives(game));
    }

    [Fact]
    public void Don_and_Raph_make_the_next_noncreature_spell_cheaper_for_each_artifact()
    {
        var game = Start();
        foreach (var x in new[] { "A", "B" }) Stone(game, name: x);
        Stone(game, P1);
        var it = As(game, "Don & Raph, Hard Science", "{1}{U}{R}");
        Assert.Equal(("2/4", true), (PT(game, it), Has(game, it, "Menace")));
        game.Emit(new SummoningSicknessCleared(P0));
        var (big, next, ox) = (Held(game, Trick("{4}{R}", "Instant")), Held(game, Trick("{2}", "Instant")), Held(game, Body("Ox", cost: "{3}")));
        Assert.False(For(game, big, "{2}{R}"));
        Fight(game, [it]);
        Go(game, Step.Main2);
        Assert.False(For(game, ox, "{2}"));
        As(game, ox, "{3}");
        Assert.False(For(game, big, "{1}{R}"));
        As(game, big, "{2}{R}");
        Assert.False(For(game, next, "{1}"));
        Turn(game, P0);
        Assert.False(For(game, next, "{1}"));
    }

    [Fact]
    public void Mahadi_Emporium_Master_pays_for_every_creature_that_died_this_turn()
    {
        var game = Start();
        Play(game, "Mahadi, Emporium Master", "{1}{B}{R}");
        Dies(game, Foe(game));
        Turn(game, P1);
        foreach (var x in new[] { Mine(game), Foe(game) }) Dies(game, x);
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        foreach (var x in new[] { Mine(game), Foe(game), Token(game) }) Dies(game, x);
        Dies(game, Stone(game));
        Begin(game, Step.End);
        Assert.Equal((3, 0), (On(game, "Treasure"), On(game, "Treasure", P1)));
        Assert.True(Offered(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("{2}{G}{G}", 0)]
    [InlineData("{2}{G}{G}{G}", 1)]
    [InlineData("{2}{G}{G}{G}{G}{G}", 3)]
    public void Wolfbriar_Elemental_brings_a_wolf_for_each_kick(string mana, int wolves)
    {
        var game = Start();
        var it = As(game, "Wolfbriar Elemental", mana);
        Assert.Equal(("4/4", string.Join(", ", Enumerable.Repeat("2/2 Green Creature Wolf", wolves))), (PT(game, it), Made(game)));
    }

    [Fact]
    public void The_Notary_Hobbits_come_in_threes_and_tap_for_each_halfling()
    {
        var game = Start();
        Mine(game, type: "Halfling");
        Foe(game, type: "Halfling");
        var it = Play(game, "The Notary Hobbits", "{3}{G}{G}");
        Assert.Equal((2, 3), (Tokens(game).Count, On(game, "The Notary Hobbits")));
        Assert.Contains("Legendary", Now(game, it).Supertypes);
        Assert.All(Tokens(game), x => Assert.DoesNotContain("Legendary", Now(game, x.Id).Supertypes));
        Assert.Equal(("CCCC", "CCCC"), (Makes(game, it), Makes(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Eldrazi_Repurposer_spawns_as_it_is_cast_and_as_it_dies()
    {
        var game = Start();
        var it = As(game, "Eldrazi Repurposer", "{2}{G}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, "0/1 Colorless Creature Eldrazi Spawn"), (In(game, it), Made(game)));
        Settle(game);
        Assert.Equal(("3/3 Colorless Creature Drone Eldrazi", 1), (Looks(game, it), Tokens(game).Count));
        Dies(game, it);
        Assert.Equal(2, Tokens(game).Count);
        Assert.Equal("C", Makes(game, Tokens(game)[0].Id));
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Soaring_Lightbringer_gives_wings_to_enchantment_creatures_and_brings_a_glimmer_to_the_attack()
    {
        var game = Start();
        var (glim, bear, theirs) = (Put(game, Body("Glim") with { Types = ["Enchantment", "Creature"] }, P0), Mine(game), Put(game, Body("Theirs") with { Types = ["Enchantment", "Creature"] }, P1));
        var jace = Walker(game, "Jace Beleren", 9, P1);
        var it = Play(game, "Soaring Lightbringer", "{4}{W}");
        Assert.Equal((true, true, false, false), (Has(game, it, "Flying"), Has(game, glim, "Flying"), Has(game, bear, "Flying"), Has(game, theirs, "Flying")));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assail(game, jace, bear);
        Assert.Empty(Tokens(game));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Declare(game, bear, glim);
        var made = Assert.Single(Tokens(game));
        Assert.Equal(("1/1 White Creature Enchantment Glimmer", true, true, true), (Looks(game, made.Id), made.Tapped, made.Attacking, Has(game, made.Id, "Flying")));
        Blocks(game);
        Strike(game);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Pia_Nalaar_Consul_of_Revival_makes_a_hasty_thopter_for_each_card_played_from_exile()
    {
        var game = Start();
        var deck = Deck(game, "Forest Rune:1:Sorcery Ox:1");
        Play(game, "Pia Nalaar, Consul of Revival", "{R}{W}");
        PlayLand(game, "Forest");
        Spell(game, "{1}");
        Cast(game, "Act on Impulse");
        Assert.Equal(("Exile,Exile,Exile", 0), (Zones(game, deck), Tokens(game).Count));
        game.Emit(new TurnBegan(game.State.Turn, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        As(game, deck[1], "{1}");
        Assert.Equal("1/1 Colorless Artifact Creature Thopter", Made(game));
        Assert.Equal("Flying,Haste", All(game, Tokens(game)[0].Id, "Flying", "Haste"));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == deck[0]), P0);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Blessed_Defiance_leaves_a_spirit_if_the_creature_dies_this_turn(bool later, int spirits)
    {
        var game = Start();
        var (mine, _, other) = (Mine(game), Foe(game), Mine(game, name: "Other"));
        Say(game, "target", "Mine");
        Play(game, "Blessed Defiance", "{W}");
        Assert.Equal(("4/2", true, "Mine,Other"), (PT(game, mine), Has(game, mine, "Lifelink"), Offer(game)));
        Dies(game, other);
        if (later) Turn(game, P1);
        Dies(game, mine);
        Assert.Equal(spirits == 1 ? "1/1 White Creature Spirit" : "", Made(game));
        if (spirits == 1) Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void Spiteful_Banditry_burns_each_creature_and_pays_once_a_turn_for_the_dead_of_the_opponent()
    {
        var game = Start();
        var (mine, foe, big) = (Mine(game), Foe(game), Foe(game, 3, 3, "Big"));
        Foe(game, name: "Second");
        Dies(game, Foe(game, name: "Before"));
        var it = Held(game, "Spiteful Banditry");
        As(game, it, "{2}{R}{R}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", 2, 1), (Zones(game, mine, foe, big), Damage(game, big), On(game, "Treasure")));
        Dies(game, big);
        Assert.Equal(1, On(game, "Treasure"));
        Turn(game, P1);
        Dies(game, Mine(game));
        Assert.Equal(1, On(game, "Treasure"));
        Dies(game, Foe(game));
        Assert.Equal(2, On(game, "Treasure"));
    }

    [Fact]
    public void Verdant_Kraken_grows_a_tentacle_in_each_upkeep()
    {
        var game = Start();
        Play(game, "Verdant Kraken", "{4}{G}{G}{G}");
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        var (old, late) = (Tokens(game)[0].Id, Tokens(game)[1].Id);
        Assert.Equal("3/3 Green Creature Land Forest Tentacle", Looks(game, old));
        Assert.Equal(("G", ""), (TapsFor(game, old), TapsFor(game, late)));
    }

    [Fact]
    public void The_Lost_and_the_Damned_spawn_for_lands_and_spells_from_elsewhere_than_the_hand()
    {
        var game = Start();
        var deck = Deck(game, "Forest Rune:1:Sorcery Ox:1");
        Play(game, "The Lost and the Damned", "{1}{U}{R}");
        PlayLand(game, "Forest");
        Spell(game, "{1}");
        Cast(game, "Act on Impulse");
        Assert.Empty(Tokens(game));
        game.MoveToZone(deck[0], Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal("3/3 Red Creature Spawn", Made(game));
        As(game, deck[1], "{1}");
        Assert.Equal(2, Tokens(game).Count);
        game.MoveToZone(Grave(game, "Forest", P1), Zone.Battlefield, P1);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
        As(game, Grave(game, "Think Twice"), "{2}{U}");
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Tok", 0)]
    [InlineData("Skull Skaab", 1)]
    public void Skull_Skaab_raises_a_zombie_as_a_nontoken_creature_is_exploited(string food, int zombies)
    {
        var game = Start(new Do(food));
        Mine(game);
        Token(game);
        Play(game, "Skull Skaab", "{U}{B}");
        Assert.Equal((0, zombies), (On(game, food), Tokens(game).Count(x => x.Card.Name != "Tok")));
        if (zombies > 0) Assert.Equal("2/2 Black Creature Zombie", Looks(game, Tokens(game).Single(x => x.Card.Name != "Tok").Id));
    }

    [Fact]
    public void Skull_Skaab_counts_what_another_creature_of_yours_exploits()
    {
        var game = Start(new Do("Mine"), new Do("Theirs"));
        Mine(game);
        Foe(game, name: "Theirs");
        Say(game, "exploit", "no");
        Enter(game, "Skull Skaab");
        Assert.Equal(1, On(game, "Mine"));
        Of(game).Picks.Clear();
        Enter(game, "Gurmag Drowner", P1);
        Assert.Equal((0, 0), (On(game, "Theirs", P1), Tokens(game).Count));
        Enter(game, "Gurmag Drowner");
        Assert.Equal((0, 1), (On(game, "Mine"), Tokens(game).Count));
    }

    [Fact]
    public void Herald_of_Anafenza_outlasts_with_a_warrior_beside_it()
    {
        var game = Start();
        var it = Play(game, "Herald of Anafenza", "{W}");
        OnlyAsASorcery(game, it, "{2}{W}", "outlast");
        Pay(game, it, "{2}{W}{T}", "outlast", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("1/1 White Creature Warrior", 0), (Made(game), Counters(game, it)));
        Settle(game);
        Assert.Equal(("2/3", 1), (PT(game, it), Tokens(game).Count));
    }

    [Fact]
    public void The_Council_of_Four_draws_and_knights_with_each_players_second_card_and_spell()
    {
        var game = Start();
        Play(game, "The Council of Four", "{3}{W}{U}");
        Turn(game, P0);
        Draws(game, 1);
        Draws(game, 2, P1);
        Assert.Equal(1, Hand(game));
        Draws(game, 1);
        Assert.Equal(3, Hand(game));
        Turn(game, P1);
        Draws(game, 3, P1);
        Assert.Equal((4, 5), (Hand(game), Hand(game, P1)));
        foreach (var who in new[] { P0, P0, P1 }) Spell(game, "{1}", by: who);
        Assert.Empty(Tokens(game));
        Spell(game, "{1}", by: P1);
        Assert.Equal(("2/2 White Creature Knight", 0), (Made(game), Tokens(game, P1).Count));
        Spell(game, "{1}", by: P1);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Valiant_Rescuer_calls_a_soldier_for_the_first_card_you_cycle_each_turn()
    {
        var game = Start();
        var self = Held(game, "Valiant Rescuer");
        Pay(game, self, "{2}", "cycling");
        Assert.Equal(("Graveyard", 1, 0), (Zones(game, self), Hand(game), Tokens(game).Count));
        Turn(game, P0);
        Play(game, "Valiant Rescuer", "{1}{W}");
        Pay(game, Held(game, "Tranquil Thicket", P1), "{G}", "cycling", P1);
        Assert.Empty(Tokens(game));
        for (var i = 0; i < 2; i++) Pay(game, Held(game, "Tranquil Thicket"), "{G}", "cycling");
        Assert.Equal("1/1 White Creature Human Soldier", Made(game));
        Turn(game, P1);
        Pay(game, Held(game, "Tranquil Thicket"), "{G}", "cycling");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{2}{G}", 1)]
    [InlineData("{6}{G}", 3)]
    public void Hydra_Broodmaster_becomes_monstrous_with_as_many_hydras(string mana, int x)
    {
        var game = Start();
        var it = Play(game, "Hydra Broodmaster", "{4}{G}{G}");
        Pool(game, mana);
        game.Take(Abilities(game, it).First(a => a.Text.Contains("monstrosity", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(($"{7 + x}/{7 + x}", string.Join(", ", Enumerable.Repeat($"{x}/{x} Green Creature Hydra", x))), (PT(game, it), Made(game)));
        Use(game, it, "monstrosity");
        Assert.Equal(($"{7 + x}/{7 + x}", x), (PT(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Blazing_Effigy_adds_what_another_Blazing_Effigy_dealt_it()
    {
        var game = Start(new Do("Blazing Effigy|Foe"));
        var foe = Foe(game, 9, 9);
        var it = Play(game, "Blazing Effigy", "{1}{R}");
        Hit(game, foe, it, 2);
        Dies(game, it);
        Assert.Equal(3, Damage(game, foe));
        var (one, two, three) = (Put(game, "Blazing Effigy"), Put(game, "Blazing Effigy"), Put(game, "Blazing Effigy"));
        Dies(game, one);
        Assert.Equal(("Graveyard,Graveyard,Graveyard", "3,3,6,9"), (Zones(game, one, two, three), string.Join(",", game.Log.OfType<DamageDealt>().Where(x => x.Source != foe).Select(x => x.Amount))));
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData("{4}{R}", 20)]
    [InlineData("{4}", 18)]
    public void Rage_Extractor_deals_a_phyrexian_spells_mana_value(string mana, int life)
    {
        var game = Start(new Do("P1"));
        As(game, "Rage Extractor", mana);
        Assert.Equal($"{life}:20", Lives(game));
        Spell(game, "{2}{R}");
        Assert.Equal(20, Life(game, P1));
        Say(game, "target", "Foe");
        var foe = Foe(game, 9, 9);
        As(game, "Dismember", "{1}{B}{B}");
        Assert.Equal((3, "4/4", life), (Damage(game, foe), PT(game, foe), Life(game)));
        Say(game, "target", "P0", P1);
        As(game, "Gut Shot", "", by: P1);
        Assert.Equal(3, Damage(game, foe));
    }

    [Fact]
    public void The_Lord_of_Pain_hurts_the_other_player_for_each_first_spell()
    {
        var game = Start();
        var it = Play(game, "The Lord of Pain", "{3}{B}{R}");
        Assert.True(Has(game, it, "Menace"));
        Gain(game, 3, P1);
        Gain(game, 3);
        Assert.Equal("23:20", Lives(game));
        Spell(game, "{4}");
        Assert.Equal("23:20", Lives(game));
        Spell(game, "{4}", by: P1);
        Assert.Equal("19:20", Lives(game));
        Turn(game, P1);
        Spell(game, "{3}");
        Assert.Equal("19:17", Lives(game));
        Spell(game, "{3}");
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Sunspine_Lynx_burns_for_nonbasic_lands_and_nothing_is_gained_or_prevented()
    {
        var game = Start();
        foreach (var land in new[] { "Tundra", "Mutavault", "Forest" }) Tire(game, Put(game, land));
        foreach (var land in new[] { "Tundra", "Plains", "Snow-Covered Plains" }) Put(game, land, P1);
        Play(game, "Sunspine Lynx", "{2}{R}{R}");
        Assert.Equal("18:19", Lives(game));
        Gain(game, 4);
        Gain(game, 4, P1);
        Cast(game, "Fog");
        Fight(game, [Mine(game)]);
        Assert.Equal("18:17", Lives(game));
    }

    [Fact]
    public void Emberwilde_Captain_punishes_an_attack_on_the_monarch_by_the_attackers_hand()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Junk(game, P1);
        var (one, two) = (Foe(game, 1, 1, "One"), Foe(game, 1, 1, "Two"));
        var jace = Walker(game, "Jace Beleren", 9);
        Play(game, "Emberwilde Captain", "{3}{R}");
        Assert.Equal(P0, game.State.Monarch);
        Turn(game, P1);
        game.Emit(new StepBegan(Step.BeginCombat, P1));
        Assail(game, jace, one);
        Assert.Equal("20:20", Lives(game));
        game.Emit(new CombatEnded());
        Turn(game, P1, Step.Untap);
        Fight(game, [one, two]);
        Assert.Equal(("18:17", P1), (Lives(game), game.State.Monarch));
        Turn(game, P1, Step.Untap);
        Fight(game, [one, two]);
        Assert.Equal("16:17", Lives(game));
    }

    [Fact]
    public void Firesong_and_Sunspeaker_gain_by_red_spells_and_strike_by_white_ones()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Foe(game);
        Walker(game, "Jace Beleren", 9, P1);
        Play(game, "Firesong and Sunspeaker", "{4}{R}{W}");
        Cast(game, "Shock");
        Assert.Equal("22:18", Lives(game));
        Gain(game, 1);
        Assert.Equal("23:18", Lives(game));
        Cast(game, "Renewed Faith");
        Assert.Equal("29:15", Lives(game));
        Assert.Equal("Firesong and Sunspeaker,Foe,P0,P1", Offer(game));
        Cast(game, "Lightning Helix");
        Assert.Equal("35:6", Lives(game));
        Cast(game, "Renewed Faith", P1);
        Assert.Equal("35:12", Lives(game));
        Cast(game, "Healing Salve", P1);
        Assert.Equal("38:9", Lives(game));
    }

    [Fact]
    public void Haunting_Wind_bites_the_controller_of_an_artifact_used_or_tapped()
    {
        var game = Start(new Do("Stone"));
        Play(game, "Haunting Wind", "{3}{B}");
        var (stone, ring, spell, bear) = (Stone(game, P1), Put(game, "Sol Ring"), Put(game, "Aether Spellbomb", P1), Mine(game));
        Tire(game, bear);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        Tire(game, stone);
        Settle(game);
        Assert.Equal("20:19", Lives(game));
        Makes(game, ring);
        Settle(game);
        Assert.Equal("19:19", Lives(game));
        Pay(game, spell, "{1}", "draw", P1);
        Assert.Equal("19:18", Lives(game));
        var mind = Put(game, "Mind Stone", P1);
        Act(game, mind, "{1}", "draw", P1);
        Assert.Equal("19:17", Lives(game));
        Pay(game, Put(game, "Shivan Dragon"), "{R}");
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Fastbond_lets_you_play_land_after_land_for_a_life_each_after_the_first()
    {
        var game = Start();
        Play(game, "Fastbond", "{G}");
        foreach (var life in new[] { 20, 19, 18, 17 })
        {
            PlayLand(game, "Forest");
            Assert.Equal(life, Life(game));
        }
        game.MoveToZone(Held(game, "Forest"), Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(17, Life(game));
        Turn(game, P1);
        Assert.False(CanCast(game, Held(game, "Forest")));
        var land = Held(game, "Forest", P1);
        Assert.True(CanCast(game, land, P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == land), P1);
        Settle(game);
        Assert.False(CanCast(game, Held(game, "Forest", P1), P1));
    }

    [Fact]
    public void Harsh_Mentor_punishes_abilities_of_an_opponents_artifacts_creatures_and_lands()
    {
        var game = Start();
        Play(game, "Harsh Mentor", "{1}{R}");
        string After(string card, string mana, string text, PlayerId who)
        {
            Act(game, Put(game, card, who), mana, text, who);
            return Lives(game);
        }
        Assert.Equal("20:20", After("Aether Spellbomb", "{1}", "draw", P0));
        Assert.Equal("20:18", After("Aether Spellbomb", "{1}", "draw", P1));
        Assert.Equal("20:16", After("Shivan Dragon", "{R}", "", P1));
        Assert.Equal("20:14", After("Mutavault", "{1}", "becomes", P1));
        Assert.Equal("20:14", After("Font of Fertility", "{1}{G}", "", P1));
        Act(game, Held(game, "Tranquil Thicket", P1), "{G}", "cycling", P1);
        TapsFor(game, Put(game, "Sol Ring", P1));
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Sentinel_Tower_shoots_harder_with_each_instant_or_sorcery_cast_in_your_turn()
    {
        var game = Start(new Do("P1"));
        Play(game, "Sentinel Tower", "{4}");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}");
        Assert.Equal(20, Life(game, P1));
        Turn(game, P0);
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(19, Life(game, P1));
        As(game, Body("Ox"), "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal(17, Life(game, P1));
        Spell(game, "{1}");
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Foe", 0, 17)]
    [InlineData("Lightning Bolt", "Mine", 0, 17)]
    [InlineData("Lightning Bolt", "P1", 0, 17)]
    [InlineData("Lightning Bolt", "Foe", 1, 20)]
    [InlineData("Searing Blaze", "P1|Foe", 0, 19)]
    [InlineData("Pyroclasm", "", 0, 20)]
    [InlineData("Electrolyze", "Foe|Mine", 0, 20)]
    public void Imodane_the_Pyrohammer_passes_on_the_damage_of_a_spell_with_a_single_creature_for_target(string spell, string aims, int by, int life)
    {
        var game = Start(new Do(aims), new Do(aims));
        var (_, _) = (Foe(game, 2, 2), Mine(game, 2, 2));
        var it = Play(game, "Imodane, the Pyrohammer", "{2}{R}{R}");
        Cast(game, spell, new PlayerId(by));
        Assert.Equal(($"20:{life}", "4/4"), (Lives(game), PT(game, it)));
    }

    [Fact]
    public void All_Will_Be_One_deals_as_much_damage_as_you_put_counters()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game, 2, 20);
        Mine(game);
        Walker(game, "Jace Beleren", 5);
        Walker(game, "Jace Beleren", 5, P1);
        var elf = Put(game, "Glistener Elf");
        Play(game, "All Will Be One", "{3}{R}{R}");
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(0, Damage(game, foe));
        Cast(game, "Battlegrowth");
        Assert.Equal((1, "Foe,Jace Beleren,P1"), (Damage(game, foe), Offers(game)[^1]));
        As(game, "Kavu Titan", "{1}{G}{2}{G}");
        Assert.Equal(4, Damage(game, foe));
        Count(game, elf, "+1/+1", 1);
        var before = Damage(game, foe);
        Fight(game, [elf]);
        Assert.Equal((before + 2, 2), (Damage(game, foe), game.State.Player(P1).Poison));
    }

    [Fact]
    public void Flamehold_Grappler_copies_the_next_spell_even_a_creature()
    {
        var game = Start(new Do("P1"));
        var it = As(game, "Flamehold Grappler", "{U}{R}{W}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "FirstStrike")));
        Cast(game, "Shock", P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(14, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
        Turn(game, P0);
        Enter(game, "Flamehold Grappler");
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal((2, 1), (On(game, "Ox"), Tokens(game).Count));
        Enter(game, "Flamehold Grappler");
        Turn(game, P0);
        As(game, Body("Cow"), "{1}{G}");
        Assert.Equal(1, On(game, "Cow"));
    }

    [Theory]
    [InlineData(true, 18, 0)]
    [InlineData(false, 16, 2)]
    public void Glass_Asp_poisons_until_the_next_draw_step_unless_two_mana_is_paid(bool pays, int life, int left)
    {
        var game = Start();
        for (var i = 0; i < 2; i++) Put(game, "Plains", P1);
        var it = Play(game, "Glass Asp", "{1}{G}{G}");
        Fight(game, [it]);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P0, Step.Upkeep, Step.Draw, Step.Main1, Step.End);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(18, Life(game, P1));
        // (A special action before that step, whenever they have priority: nothing is asked as it comes.)
        game.Emit(new PriorityGiven(P1));
        var offers = game.LegalActions(P1).OfType<PayBeforehand>().ToList();
        if (pays) game.Take(Assert.Single(offers), P1);
        Go(game, Step.Draw);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Assert.Equal(left, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && !x.Tapped));
        Turn(game, P1, Step.Upkeep, Step.Draw);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Mine", "Graveyard,Battlefield,Battlefield")]
    [InlineData("", "Battlefield,Battlefield,Battlefield")]
    [InlineData("Loathsome Curator", "Graveyard,Battlefield,Battlefield")]
    public void Loathsome_Curator_destroys_a_cheap_creature_when_it_exploits(string food, string zones)
    {
        var game = Start(new Do("Three", no: food == "" ? "exploit" : null));
        if (food != "") Say(game, "exploit", food);
        var (three, four, _, angel) = (Foe(game, name: "Three", cost: "{3}"), Foe(game, name: "Four", cost: "{4}"), Mine(game), Mine(game, name: "Angel"));
        var it = Play(game, "Loathsome Curator", "{4}{B}");
        Assert.Equal((zones, food == "" ? null : "Three"), (Zones(game, three, four, angel), Offers(game).LastOrDefault(x => x.Contains("Three"))));
        if (food == "") Assert.Equal(("5/4", true), (PT(game, it), Has(game, it, "Menace")));
        else Assert.Equal(0, On(game, food));
    }

    [Fact]
    public void Culling_Scales_destroys_one_of_the_cheapest_permanents()
    {
        var game = Start(new Do("Foe"));
        var (two, foe, one) = (Mine(game), Foe(game), Foe(game, name: "One", cost: "{1}"));
        Tire(game, Put(game, "Forest"));
        var it = Play(game, "Culling Scales", "{3}");
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", "One"), (Zones(game, one, foe), Offer(game) ?? "One"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Graveyard", "Foe,Mine"), (Zones(game, foe), Offer(game)));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Before(game, () => Stone(game, name: "Penny").ToString());
        Assert.Equal(Zone.Graveyard, In(game, two));
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Name == "Penny").ToList()) Dies(game, x.Id);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Culling_Scales_spares_what_is_no_longer_the_cheapest()
    {
        var game = Start();
        var two = Mine(game);
        Put(game, "Culling Scales");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Before(game, () => Foe(game, name: "One", cost: "{1}"));
        Assert.Equal(Zone.Battlefield, In(game, two));
    }

    [Fact]
    public void Witchbane_Orb_breaks_the_curses_on_you_and_shields_you()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var (one, two, theirs) = (Put(game, "Curse of Thirst", P1, Zone.Hand), Put(game, "Curse of Exhaustion", P1, Zone.Hand), Put(game, "Curse of Thirst", P0, Zone.Hand));
        Turn(game, P1);
        As(game, one, "{4}{B}", by: P1);
        As(game, two, "{2}{W}{W}", by: P1);
        Turn(game, P0);
        As(game, theirs, "{4}{B}");
        Turn(game, P0);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, one, two, theirs));
        Play(game, "Witchbane Orb", "{4}");
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, one, two, theirs));
        Foe(game);
        Turn(game, P1);
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal((20, "Foe,P1"), (Life(game), Offer(game, "", P1)));
        Say(game, "", "P0");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData(3, 2, "Battlefield,Graveyard")]
    [InlineData(2, 3, "Graveyard,Battlefield")]
    [InlineData(2, 2, "Battlefield,Battlefield")]
    public void No_Quarter_destroys_the_weaker_of_a_block(int attacks, int blocks, string zones)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, attacks, 9), Foe(game, blocks, 9));
        Play(game, "No Quarter", "{3}{R}");
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Assert.Equal(zones, Zones(game, mine, foe));
    }

    [Fact]
    public void Captains_Hook_destroys_what_it_comes_off()
    {
        var game = Start(new Do("One"));
        var (one, two) = (Mine(game, name: "One"), Mine(game, name: "Two"));
        var it = Play(game, "Captain's Hook", "{3}");
        Pay(game, it, "{1}", "equip");
        Assert.Equal(("4/2 Green Creature Bear Pirate", true), (Looks(game, one), Has(game, one, "Menace")));
        Say(game, "", "Two");
        Pay(game, it, "{1}", "equip");
        Assert.Equal(("Graveyard,Battlefield", "4/2"), (Zones(game, one, two), PT(game, two)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, two));
    }

    [Fact]
    public void Well_of_Ideas_draws_two_and_deepens_every_draw_step()
    {
        var game = Start();
        Play(game, "Well of Ideas", "{5}{U}");
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P1, Step.Draw);
        Assert.Equal((2, 2), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal((5, 2), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(2, 1, 3)]
    [InlineData(1, 4, 4)]
    [InlineData(0, 0, 1)]
    public void Prophet_of_the_Scarab_draws_for_zombies_living_or_dead(int living, int dead, int cards)
    {
        var game = Start();
        for (var i = 0; i < living; i++) Mine(game, type: "Zombie");
        for (var i = 0; i < dead; i++) Grave(game, Body("Dead", type: "Zombie"));
        for (var i = 0; i < 6; i++) { Foe(game, type: "Zombie"); Grave(game, Body("Ox")); Grave(game, Body("Dead", type: "Zombie"), P1); }
        var it = Play(game, "Prophet of the Scarab", "{4}{U}");
        Assert.Equal((cards, true), (Hand(game), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("P1", "P0", 2, 0)]
    [InlineData("P1", "", 0, 0)]
    [InlineData("P0", "P1", 0, 2)]
    public void Curse_of_Surveillance_has_others_draw_for_each_curse(string cursed, string aims, int mine, int theirs)
    {
        var game = Start(new Do(cursed));
        var thirst = Put(game, "Curse of Exhaustion", P0, Zone.Hand);
        As(game, thirst, "{2}{W}{W}");
        Turn(game, P0);
        Play(game, "Curse of Surveillance", "{4}{U}");
        Say(game, "target", aims);
        var (whose, other) = cursed == "P0" ? (P0, P1) : (P1, P0);
        Turn(game, other, Step.Upkeep);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Turn(game, whose, Step.Upkeep);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
        Assert.Equal(aims == "" ? "P0" : aims, Offer(game, "target"));
    }

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(1, 0, 2)]
    [InlineData(-1, 0, 0)]
    public void Archivist_of_Gondor_gives_the_monarch_another_card(int monarch, int mine, int theirs)
    {
        var game = Start();
        Play(game, "Archivist of Gondor", "{2}{U}");
        if (monarch >= 0) game.Emit(new BecameMonarch(new PlayerId(monarch)));
        Turn(game, P0, Step.End);
        Turn(game, P1, Step.End);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Artifact", 2)]
    [InlineData("Saga", 2)]
    [InlineData("Legendary", 2)]
    [InlineData("Enchantment", 0)]
    public void Curators_Ward_draws_two_as_a_historic_permanent_leaves(string kind, int cards)
    {
        var game = Start(new Do("Host"), new Do("Host"));
        var host = Put(game, kind switch
        {
            "Legendary" => Legend("Host", "{1}"),
            "Saga" => Thing("Host", "{1}", "Enchantment") with { Subtypes = ["Saga"] },
            _ => Thing("Host", "{1}", kind),
        }, P1);
        if (kind == "Saga") game.Emit(new CountersChanged(host, "lore", 0));
        var it = Play(game, "Curator's Ward", "{2}{U}");
        Assert.Equal((true, host), (Has(game, host, "Hexproof"), game.State.Object(it).AttachedTo));
        game.MoveToZone(host, Zone.Hand);
        Settle(game);
        Assert.Equal((cards, 1, Zone.Graveyard), (Hand(game), Hand(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Gandalf, Friend of the Shire", 0)]
    public void Gandalf_Friend_of_the_Shire_draws_as_another_bears_the_ring(string bearer, int cards)
    {
        var game = Start(new Do(bearer, no: "pay 2 life"));
        Mine(game);
        var rite = Held(game, Trick("{1}"));
        Turn(game, P1);
        Assert.False(For(game, rite, "{1}"));
        As(game, "Gandalf, Friend of the Shire", "{3}{U}");
        Assert.True(For(game, rite, "{1}"));
        Assert.False(For(game, Held(game, Body("Ox")), "{1}{G}"));
        game.MoveToZone(rite, Zone.Exile);
        foreach (var x in game.State.Player(P0).Hand) game.MoveToZone(x, Zone.Exile);
        Put(game, "Call of the Ring");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((cards, 1, bearer), (Hand(game), game.P0().RingTempted, Name(game.State, TargetRef.Of(game.P0().RingBearer.Value))));
    }

    [Fact]
    public void Kutzil_Malamet_Exemplar_draws_once_for_all_who_hit_with_more_than_their_base_power()
    {
        var game = Start();
        var (one, two, plain) = (Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Plain"));
        Play(game, "Kutzil, Malamet Exemplar", "{1}{G}{W}");
        var spell = Held(game, Trick("{1}", "Instant"), P1);
        Assert.False(For(game, spell, "{1}", by: P1));
        Fight(game, [one, two, plain]);
        Assert.Equal((0, 14), (Hand(game), Life(game, P1)));
        foreach (var x in new[] { one, two }) Count(game, x, "+1/+1", 1);
        Turn(game, P0, Step.Untap);
        Fight(game, [one, two, plain]);
        Assert.Equal((1, 6), (Hand(game), Life(game, P1)));
        var foe = Foe(game, 1, 9);
        Turn(game, P0, Step.Untap);
        Fight(game, [one], (foe, one));
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Assert.True(For(game, spell, "{1}", by: P1));
    }

    [Fact]
    public void Kutzil_Malamet_Exemplar_takes_a_base_power_as_another_effect_sets_it()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 1, 1);
        Put(game, "Kutzil, Malamet Exemplar");
        Cast(game, "Diminish");
        Count(game, mine, "+1/+1", 1);
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal("2/2", PT(game, mine));
        Fight(game, [mine]);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Rangers_Refueler_draws_as_an_exhaust_ability_is_used_once()
    {
        var game = Start();
        var crew = Mine(game);
        var it = Play(game, "Rangers' Refueler", "{1}{U}");
        Pay(game, it, "", "crew");
        Assert.Equal((true, true, 0), (Now(game, it).IsCreature, Tapped(game, crew), Hand(game)));
        Turn(game, P0, Step.Untap);
        Assert.False(Now(game, it).IsCreature);
        Pay(game, it, "{4}", "this vehicle becomes");
        Assert.Equal((1, "4/4 Blue Artifact Creature Vehicle"), (Hand(game), Looks(game, it)));
        Assert.False(Offered(game, it, "{4}", "this vehicle becomes"));
        Turn(game, P0);
        Assert.Equal(("4/4", false), (PT(game, it), Offered(game, it, "{4}", "this vehicle becomes")));
    }

    [Fact]
    public void Rielle_the_Everwise_redraws_the_first_discard_of_each_turn()
    {
        var game = Start();
        var it = Play(game, "Rielle, the Everwise", "{1}{U}{R}");
        Assert.Equal("0/3", PT(game, it));
        Grave(game, Body("Ox"));
        Grave(game, Trick());
        Grave(game, Trick(type: "Instant"));
        Assert.Equal("2/3", PT(game, it));
        for (var i = 0; i < 3; i++) Junk(game);
        Mana(game, 9);
        Cast(game, "Cathartic Reunion");
        Assert.Equal(("5-2", "5/3"), (Flow(game), PT(game, it)));
        Cast(game, "Faithless Looting");
        Assert.Equal("7-4", Flow(game));
        Turn(game, P1);
        Cast(game, "Mind Rot", P1);
        Assert.Equal("9-6", Flow(game));
        Assert.Equal("0-0", Flow(game, P1));
    }

    [Fact]
    public void Exchange_of_Words_trades_the_text_of_two_creatures_while_it_stays()
    {
        var game = Start(new Do("Serra Angel|Prodigal Sorcerer"));
        var (angel, pinger) = (Put(game, "Serra Angel", P1), Put(game, "Prodigal Sorcerer"));
        var it = Play(game, "Exchange of Words", "{1}{U}{U}");
        Assert.Equal(("4/4 White Creature Angel", "1/1 Blue Creature Human Sorcerer Wizard"), (Looks(game, angel), Looks(game, pinger)));
        Assert.Equal(("", "Flying,Vigilance", false, true), (Kw(game, angel), Kw(game, pinger), Offered(game, pinger), Offered(game, angel, by: P1)));
        Dies(game, angel);
        Assert.Equal("Flying,Vigilance", Kw(game, pinger));
        Dies(game, it);
        Assert.Equal(("", true), (Kw(game, pinger), Offered(game, pinger)));
    }

    [Fact]
    public void Exchange_of_Words_gone_before_it_resolves_trades_nothing()
    {
        var game = Start(new Do("Serra Angel|Prodigal Sorcerer"));
        var (angel, pinger) = (Put(game, "Serra Angel", P1), Put(game, "Prodigal Sorcerer"));
        var it = Put(game, "Exchange of Words");
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal(("Flying,Vigilance", ""), (Kw(game, angel), Kw(game, pinger)));
    }

    [Fact]
    public void Pick_Up_the_Pace_exiles_a_card_for_each_newcomer_that_attacks_and_lends_them_on_turns_you_attacked()
    {
        var game = Start();
        var deck = Deck(game, "Ox:1 Cow:1 Yak:1");
        var old = Mine(game, name: "Old");
        Play(game, "Pick Up the Pace", "{1}{R}");
        Turn(game, P0);
        var haste = As(game, Body("Quick", cost: "{1}", keywords: "Haste"), "{1}");
        Fight(game, [haste, old]);
        Go(game, Step.Main2);
        Assert.Equal(("Exile,Library,Library", true), (Zones(game, deck), For(game, deck[0], "{1}")));
        Turn(game, P0, Step.Untap);
        Assert.False(For(game, deck[0], "{1}"));
        Fight(game, [old]);
        Go(game, Step.Main2);
        Assert.Equal(("Exile,Library,Library", true), (Zones(game, deck), For(game, deck[0], "{1}")));
        As(game, deck[0], "{1}");
        Assert.Equal(Zone.Battlefield, In(game, deck[0]));
    }

    [Fact]
    public void Pit_of_Offerings_eats_three_cards_and_makes_their_colors()
    {
        var game = Start(new Do("Red|Gold|Gray"));
        ObjectId[] dead = [Grave(game, Body("Red", cost: "{R}")), Grave(game, Body("Gold", cost: "{W}{U}"), P1), Grave(game, Thing("Gray", "{2}", "Artifact")), Grave(game, Body("Green", cost: "{G}"), P1)];
        var it = PlayLand(game, "Pit of Offerings");
        Assert.Equal(("Exile,Exile,Exile,Graveyard", true), (Zones(game, dead), Tapped(game, it)));
        Assert.Equal("CRUW", TapsFor(game, it));
        foreach (var x in dead.Where(x => In(game, x) == Zone.Graveyard)) game.MoveToZone(x, Zone.Library);
        var other = Enter(game, "Pit of Offerings");
        Assert.Equal("C", TapsFor(game, other));
    }


    [Fact]
    public void Oblivion_Ring_holds_a_permanent_while_it_stays()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        Tire(game, Put(game, "Forest"));
        var it = Play(game, "Oblivion Ring", "{2}{W}");
        Assert.Equal(Zone.Exile, In(game, foe));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
        var next = Put(game, "Oblivion Ring");
        Before(game, () =>
        {
            Assert.Single(game.State.Stack);
            game.MoveToZone(next, Zone.Graveyard);
            game.CheckStateAndTriggers();
        });
        Assert.Equal((Zone.Exile, 0), (In(game, foe), Offer(game) is { } all && all.Contains("Forest") ? 1 : 0));
    }

    [Theory]
    [InlineData("{B}{B}", true, 0, Zone.Battlefield)]
    [InlineData("{B}{B}", false, 2, Zone.Graveyard)]
    [InlineData("{B}", true, 1, Zone.Graveyard)]
    public void Pit_Spawn_wants_its_upkeep(string mana, bool pays, int left, Zone zone)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Pit Spawn", "{4}{B}{B}{B}");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((zone, left), (In(game, it), game.P0().Pool.Total));
    }

    [Fact]
    public void Pit_Spawn_exiles_what_it_hurts_before_that_strikes_back()
    {
        var game = Start();
        var (foe, other) = (Foe(game, 9, 9), Foe(game, 1, 9, "Other"));
        var it = Play(game, "Pit Spawn", "{4}{B}{B}{B}");
        Assert.True(Has(game, it, "FirstStrike"));
        Plays(game, P1, [foe], (it, foe));
        Assert.Equal(("Exile,Battlefield", 20), (Zones(game, foe, it), Life(game)));
        Hit(game, it, other, 1);
        Assert.Equal(Zone.Exile, In(game, other));
    }

    [Fact]
    public void Sovereign_Okinec_Ahau_makes_gains_of_power_lasting()
    {
        var game = Start(new Do("Two"), new Do("Sovereign Okinec Ahau"));
        var (one, two, plain, foe) = (Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, 1, 1, "Plain"), Foe(game));
        foreach (var x in new[] { one, foe }) Count(game, x, "+1/+1", 2);
        var it = Play(game, "Sovereign Okinec Ahau", "{2}{G}{W}");
        Cast(game, "Giant Growth");
        Cast(game, "Holy Strength");
        Declare(game, it);
        Assert.Equal("4,4,0,0,2", Counted(game, "+1/+1", one, two, plain, it, foe));
        Turn(game, P1);
        Assert.Equal(("6/6", "7/8", "3/4"), (PT(game, one), PT(game, two), PT(game, it)));
        Pool(game, "");
        As(game, "Unsummon", "{U}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        As(game, Held(game, "Unsummon", P1), "{U}{2}", by: P1, settle: false, left: 2);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Sages_Reverie_counts_your_auras_on_creatures()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, 9, 9));
        Wear(game, "Pacifism", foe);
        Wear(game, "Pacifism", mine, P1);
        var land = Put(game, "Forest");
        Wear(game, "Wild Growth", land);
        Tire(game, land);
        Put(game, "Glorious Anthem", P1);
        Play(game, "Sage's Reverie", "{3}{W}");
        Assert.Equal((2, "4/4"), (Hand(game), PT(game, mine)));
        Wear(game, "Pacifism", foe);
        Assert.Equal((2, "5/5"), (Hand(game), PT(game, mine)));
    }

    [Fact]
    public void Lydari_Druid_remakes_every_land_at_random()
    {
        var game = Start();
        foreach (var x in new[] { P0, P1 }) for (var i = 0; i < 15; i++) Put(game, i % 2 == 0 ? "Mutavault" : "Tundra", x);
        Tire(game, [.. game.State.Battlefield.Select(x => x.Id)]);
        var it = Play(game, "Lydari Druid", "{2}{G}");
        Dies(game, it);
        Turn(game, P1);
        var lands = game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).ToList();
        var types = lands.Select(x => string.Join(" ", Now(game, x.Id).Subtypes)).ToList();
        Assert.Equal((30, "Forest,Island,Mountain,Plains,Swamp"), (types.Count, string.Join(",", types.Distinct().Order())));
        foreach (var x in lands.Where(x => x.Controller == P0))
            Assert.Equal(string.Join(" ", Now(game, x.Id).Subtypes) switch { "Forest" => "G", "Island" => "U", "Mountain" => "R", "Plains" => "W", _ => "B" }, TapsFor(game, x.Id));
        Assert.Empty(Abilities(game, lands[0].Id));
        Assert.Equal("", Offer(game) ?? "");
    }

    [Theory]
    [InlineData("Foe", 4, 0)]
    [InlineData("", 0, 0)]
    public void Hapatra_the_Desert_Fang_withers_a_creature_by_the_dearest_card_in_your_graveyard(string aim, int counters, int mine)
    {
        var game = Start(new Do(aim, few: true));
        Say(game, "target", aim);
        var (foe, other, ally) = (Foe(game, 9, 9), Foe(game, 9, 9, "Other"), Mine(game));
        foreach (var cost in new[] { "{1}", "{3}{G}", "{2}" }) Grave(game, Trick(cost));
        Grave(game, Trick("{9}"), P1);
        Play(game, "Hapatra, the Desert Fang", "{2}{B}{B}{G}");
        Assert.Equal(($"{counters},0,{mine}", "Foe,Other"), (Counted(game, "-1/-1", foe, other, ally), Offer(game)));
    }

    [Theory]
    [InlineData("One|Two", 2)]
    [InlineData("One", 1)]
    [InlineData("none", 0)]
    public void Skullmulcher_grows_and_draws_for_what_it_devours(string food, int count)
    {
        var game = Start();
        Say(game, "devour", food);
        Say(game, "sacrifice", food);
        foreach (var x in new[] { "One", "Two", "Three" }) Mine(game, name: x);
        Foe(game);
        var it = Play(game, "Skullmulcher", "{4}{G}");
        Assert.Equal(($"{3 + count}/{3 + count}", count, 4 - count), (PT(game, it), Hand(game), game.State.Battlefield.Count(x => x.Controller == P0)));
    }

    [Fact]
    public void Oath_of_Lim_Dul_takes_a_permanent_or_a_card_for_each_life()
    {
        var game = Start(new Do("Stone|Forest"));
        var it = Play(game, "Oath of Lim-Dûl", "{3}{B}");
        foreach (var x in new[] { "A", "B", "C" }) Stone(game, name: x);
        Junk(game);
        game.ChangeLife(P1, -3, "test");
        Settle(game);
        Assert.Equal(("A,B,C,Oath of Lim-Dûl", 1), (Board(game), Hand(game)));
        game.ChangeLife(P0, -3, "test");
        Settle(game);
        Assert.Equal((2, 0, Zone.Battlefield), (game.State.Battlefield.Count(x => x.Controller == P0), Hand(game), In(game, it)));
        Hit(game, Foe(game), P0, 2);
        Assert.Equal("Oath of Lim-Dûl", Board(game));
        Pay(game, it, "{B}{B}", "draw");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Oath_of_Lim_Dul_lets_you_keep_your_cards()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Oath of Lim-Dûl");
        foreach (var x in new[] { "A", "B", "C" }) Stone(game, name: x);
        foreach (var x in new[] { "D", "E" }) Junk(game, name: x);
        game.ChangeLife(P0, -2, "test");
        Settle(game);
        Assert.Equal((2, 2), (game.State.Battlefield.Count(x => x.Controller == P0), Hand(game)));
    }

    [Fact]
    public void Ikra_Shidiqi_the_Usurper_gains_by_the_toughness_of_each_creature_that_hits()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 1, 4), Foe(game, 1, 9));
        var it = Play(game, "Ikra Shidiqi, the Usurper", "{3}{B}{G}");
        Assert.True(Has(game, it, "Menace"));
        Fight(game, [it, mine]);
        Assert.Equal("31:16", Lives(game));
        Hit(game, mine, P1, 1, false);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal("30:15", Lives(game));
    }

    [Fact]
    public void Grim_Feast_feeds_on_the_creatures_in_the_opponents_graveyard()
    {
        var game = Start();
        Play(game, "Grim Feast", "{1}{B}{G}");
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("19:20", Lives(game));
        var (foe, mine, stolen) = (Foe(game, 2, 5), Mine(game, 2, 7), Foe(game, 2, 3));
        Count(game, foe, "+1/+1", 1);
        game.Emit(new ControlChanged(stolen, P0));
        game.Emit(new ControlChanged(mine, P1));
        Dies(game, mine);
        Assert.Equal(19, Life(game));
        Dies(game, foe);
        Assert.Equal(25, Life(game));
        Dies(game, stolen);
        Assert.Equal(28, Life(game));
    }

    [Theory]
    [InlineData("counters", "4/4", "")]
    [InlineData("token", "2/2", "2/2 White Creature Spirit")]
    public void Anafenza_Unyielding_Lineage_endures_as_another_nontoken_creature_dies(string says, string size, string made)
    {
        var game = Start();
        Of(game).Says = (_, asked) => asked switch
        {
            ChooseOne one => DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(says, StringComparison.OrdinalIgnoreCase)))),
            YesNo => new DecisionResponse(Yes: says == "counters"),
            _ => null,
        };
        Turn(game, P1);
        var it = As(game, "Anafenza, Unyielding Lineage", "{2}{W}");
        Assert.True(Has(game, it, "FirstStrike"));
        foreach (var x in new[] { Token(game), Foe(game) }) Dies(game, x);
        Assert.Equal(("2/2", ""), (PT(game, it), Made(game)));
        Dies(game, Mine(game));
        Assert.Equal((size, made), (PT(game, it), Made(game)));
    }

    [Fact]
    public void Halfdane_wears_the_size_of_another_creature_until_the_end_of_the_next_upkeep()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 6);
        var it = Play(game, "Halfdane", "{1}{W}{U}{B}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("5/6", "Foe"), (PT(game, it), Offer(game)?? "Foe"));
        Count(game, it, "+1/+1", 1);
        Count(game, foe, "+1/+1", 3);
        Dies(game, foe);
        Turn(game, P1);
        Assert.Equal("6/7", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("6/7", PT(game, it));
        Go(game, Step.Draw);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(7, 17)]
    [InlineData(4, 20)]
    [InlineData(2, 20)]
    public void Black_Vise_squeezes_a_hand_of_more_than_four(int cards, int life)
    {
        var game = Start();
        for (var i = 0; i < 7; i++) Junk(game);
        for (var i = 0; i < cards; i++) Junk(game, P1);
        Play(game, "Black Vise", "{1}");
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal($"20:{life}", Lives(game));
    }

    [Theory]
    [InlineData(5, 2, "20:17")]
    [InlineData(2, 5, "20:20")]
    public void Bulwark_deals_the_difference_of_the_hands(int mine, int theirs, string lives)
    {
        var game = Start();
        Play(game, "Bulwark", "{3}{R}{R}");
        for (var i = 0; i < mine; i++) Junk(game);
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("{W}{U}{B}", 17)]
    [InlineData("{1}{R}{R}", 19)]
    [InlineData("{3}", 20)]
    public void Crystal_Inhuman_Princess_deals_damage_for_each_color_of_a_noncreature_spell(string cost, int life)
    {
        var game = Start();
        var it = Play(game, "Crystal, Inhuman Princess", "{1}{R}{G}");
        As(game, Body("Ox", cost: "{R}{G}"), "{R}{G}");
        Spell(game, "{R}{G}", by: P1);
        Assert.Equal("20:20", Lives(game));
        Spell(game, cost);
        Assert.Equal(($"20:{life}", true, "GRUW"), (Lives(game), Has(game, it, "Flying"), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("{2}{R}", "{3}", true, Zone.Battlefield, 0)]
    [InlineData("{2}{R}", "{2}", true, Zone.Graveyard, 2)]
    [InlineData("{2}{R}", "{3}", false, Zone.Graveyard, 3)]
    public void Soul_Tithe_taxes_a_permanent_by_its_mana_value(string cost, string mana, bool pays, Zone zone, int left)
    {
        var game = Start(new Do("Foe"), new Do(yes: pays));
        var foe = Foe(game, cost: cost);
        Put(game, "Plains", P1);
        Tire(game, Id(game, "Plains"));
        Play(game, "Soul Tithe", "{1}{W}");
        Assert.Equal("Foe", Offer(game) ?? "Foe");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1);
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((zone, left), (In(game, foe), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData("{1}{W}", "", "Graveyard")]
    [InlineData("{1}{W}", "{2}", "Battlefield")]
    [InlineData("{1}{W}", "{1}", "Graveyard")]
    [InlineData("{G}{W}", "", "Battlefield")]
    [InlineData("{2}", "", "Graveyard")]
    public void Invoke_Prejudice_taxes_creature_spells_that_share_no_color_with_your_creatures(string cost, string left, string zone)
    {
        var game = Start();
        Mine(game);
        Foe(game, cost: "{W}");
        Play(game, "Invoke Prejudice", "{U}{U}{U}{U}");
        Turn(game, P1);
        Spell(game, "{1}{W}", by: P1);
        var ox = As(game, Body("Ox", cost: cost), cost, by: P1, settle: false);
        Pool(game, left, P1);
        Settle(game);
        Assert.Equal((zone, 1), (Zones(game, ox), GraveOf(game, P1).Split(',').Count(x => x == "Trick")));
        Assert.Equal(zone == "Graveyard", game.Log.OfType<Countered>().Any());
    }

    [Fact]
    public void Maelstrom_Muse_cheapens_the_next_instant_or_sorcery_by_its_power()
    {
        var game = Start();
        var it = As(game, "Maelstrom Muse", "{1}{U}{U}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Count(game, it, "+1/+1", 1);
        var (big, next, ox) = (Held(game, Trick("{5}{R}", "Instant")), Held(game, Trick("{2}", "Instant")), Held(game, Body("Ox", cost: "{3}") with { Keywords = ["Flash"] }));
        Declare(game, it);
        Count(game, it, "+1/+1", 5);
        Assert.False(For(game, ox, "{2}"));
        Assert.False(For(game, big, "{1}{R}"));
        As(game, big, "{2}{R}");
        Assert.False(For(game, next, "{1}"));
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    [InlineData(5, 3)]
    public void Quarry_Colossus_buries_a_creature_under_as_many_cards_as_you_have_plains(int plains, int place)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        Only(game, "A:1 B:1 C:1", P1);
        for (var i = 0; i < plains; i++) Tire(game, Put(game, "Plains"));
        Put(game, "Plains", P1);
        Play(game, "Quarry Colossus", "{5}{W}{W}");
        Assert.Equal(place, game.State.Player(P1).Library.IndexOf(foe));
    }

    [Fact]
    public void Scourge_of_Valkas_breathes_with_every_dragon_that_enters()
    {
        var game = Start(new Do("P1"));
        Foe(game, type: "Dragon");
        var it = Play(game, "Scourge of Valkas", "{2}{R}{R}{R}");
        Assert.Equal(("20:19", true), (Lives(game), Has(game, it, "Flying")));
        Come(game, Body("Ox"));
        Come(game, Body("Theirs", type: "Dragon"), P1);
        Assert.Equal("20:19", Lives(game));
        var wyrm = Come(game, Body("Wyrm", type: "Dragon", keywords: "Lifelink"));
        Assert.Equal("22:17", Lives(game));
        Assert.Equal(wyrm, game.Log.OfType<DamageDealt>().Last().Source);
        Pay(game, it, "{R}", "+1/+0");
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Gempalm_Incinerator_cycled_burns_a_creature_for_each_goblin(bool yes, int damage)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, 2, 9);
        for (var i = 0; i < 2; i++) Mine(game, type: "Goblin");
        Foe(game, name: "Gob", type: "Goblin");
        var it = Held(game, "Gempalm Incinerator");
        Pay(game, it, "{1}{R}", "cycling");
        Assert.Equal((damage, 1, Zone.Graveyard), (Damage(game, foe), Hand(game), In(game, it)));
        Assert.Equal("2/1", PT(game, Play(game, "Gempalm Incinerator", "{2}{R}")));
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData(2, 1, 6)]
    [InlineData(0, 0, 0)]
    public void Fraying_Sanity_doubles_what_fell_into_the_graveyard_this_turn(int milled, int dead, int total)
    {
        var game = Start(new Do("P1"));
        Grave(game, Trick(), P1);
        Turn(game, P0);
        foreach (var x in game.State.Player(P1).Library.Take(milled).ToList()) game.MoveToZone(x, Zone.Graveyard);
        for (var i = 0; i < dead; i++) Dies(game, Foe(game));
        Play(game, "Fraying Sanity", "{2}{U}");
        foreach (var x in game.State.Player(P1).Graveyard.Skip(1).Take(1).ToList()) game.MoveToZone(x, Zone.Exile);
        Dies(game, Mine(game));
        Dies(game, Token(game, P1));
        var mine = GraveOf(game);
        Begin(game, Step.End);
        Assert.Equal((total + 1 - (total > 0 ? 1 : 0), mine), (game.State.Player(P1).Graveyard.Count, GraveOf(game)));
        Turn(game, P1);
        foreach (var x in game.State.Player(P1).Library.Take(5).ToList()) game.MoveToZone(x, Zone.Graveyard);
        Begin(game, Step.End, P1);
        Assert.Equal(total + 1 - (total > 0 ? 1 : 0) + 10, game.State.Player(P1).Graveyard.Count);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Cleric Warrior", 3)]
    [InlineData("Cleric Cleric+Rogue Wizard Warrior", 4)]
    [InlineData("Wizard", 1)]
    public void Cascade_Seer_scries_for_its_party(string party, int cards)
    {
        var game = Start();
        foreach (var type in party.Split(' ', StringSplitOptions.RemoveEmptyEntries)) Mine(game, name: type, type: type.Replace('+', ' '));
        Foe(game, type: "Rogue");
        Play(game, "Cascade Seer", "{3}{U}");
        Assert.Equal($"{cards}", Scried(game));
    }

    [Fact]
    public void Nantuko_Shrine_gives_the_caster_squirrels_for_each_namesake_in_the_graveyards()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Nantuko Shrine", "{1}{G}{G}");
        Grave(game, "Lightning Bolt");
        Grave(game, "Lightning Bolt", P1);
        Grave(game, "Shock");
        var bolt = Cast(game, "Lightning Bolt", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, "1/1 Green Creature Squirrel, 1/1 Green Creature Squirrel", ""), (In(game, bolt), Made(game), Made(game, P1)));
        Settle(game);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((2, 3), (Tokens(game).Count, Tokens(game, P1).Count));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(0, 0)]
    public void Tangled_Colony_scatters_into_rats_for_the_damage_dealt_to_it(int damage, int rats)
    {
        var game = Start();
        var (foe, it) = (Foe(game), Play(game, "Tangled Colony", "{1}{B}"));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        game.Emit(new CombatEnded());
        if (damage > 0) Hit(game, foe, it, 1);
        if (damage > 1) Hit(game, foe, it, damage - 1);
        if (In(game, it) == Zone.Battlefield) Dies(game, it);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Black Creature Rat", rats)), Made(game));
        if (rats == 0) return;
        Turn(game, P1, Step.Untap);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (Tokens(game)[0].Id, foe)));
    }

    [Theory]
    [InlineData("Foe|Stone", "TTU")]
    [InlineData("Foe", "TUU")]
    public void Elvish_Mariner_taps_a_permanent_for_each_card_looked_at(string aims, string tapped)
    {
        var game = Start(new Do(aims));
        Say(game, "target", aims);
        var (foe, stone, third, land) = (Foe(game), Stone(game, P1), Foe(game, name: "Third"), Put(game, "Plains", P1));
        var it = Play(game, "Elvish Mariner", "{2}{U}");
        Cast(game, "Preordain");
        Assert.Equal((tapped, false), (Turned(game, foe, stone, third), Tapped(game, land)));
        Assert.DoesNotContain("Plains", Offer(game, "target"));
        Turn(game, P0);
        Say(game, "target", "Third");
        Declare(game, it);
        Assert.True(Tapped(game, third));
    }

    [Fact]
    public void Teval_Arbiter_of_Virtue_lends_delve_and_takes_life_for_it()
    {
        var game = Start();
        var it = Play(game, "Teval, Arbiter of Virtue", "{2}{B}{G}{U}");
        Assert.Equal(("6/6", "Flying,Lifelink", 20), (PT(game, it), All(game, it, "Flying", "Lifelink"), Life(game)));
        for (var i = 0; i < 2; i++) Grave(game, Trick(name: "Dust"));
        for (var i = 0; i < 2; i++) Grave(game, Trick(name: "Dust"), P1);
        var (big, theirs) = (Held(game, Trick("{3}{R}", "Instant")), Held(game, Trick("{3}", "Instant"), P1));
        Assert.False(For(game, big, "{R}"));
        Assert.False(For(game, theirs, "{1}", by: P1));
        As(game, big, "{1}{R}");
        Assert.Equal(("16:20", "Trick", 2), (Lives(game), GraveOf(game), game.State.Player(P0).Exile.Count));
        As(game, theirs, "{3}", by: P1);
        Assert.Equal("16:20", Lives(game));
    }

    [Fact]
    public void Within_Range_drains_for_each_attacker()
    {
        var game = Start();
        var jace = Walker(game, "Jace Beleren", 9, P1);
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Within Range", "{3}{B}");
        Assert.Equal("1/1 Red Creature Warrior, 1/1 Red Creature Warrior", Made(game));
        ObjectId[] warriors = [.. Tokens(game).Select(x => x.Id)];
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, [mine, .. warriors]);
        Assert.Equal("20:17", Lives(game));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("20:17", Lives(game));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [mine, warriors[0]], new[] { (mine, TargetRef.Of(jace)), (warriors[0], TargetRef.Of(P1)) }.ToImmutableDictionary(x => x.Item1, x => x.Item2)));
        Settle(game);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Eye_Collector_mills_each_player()
    {
        var game = Start();
        var (mine, theirs) = (Deck(game, "A:1 B:1"), Deck(game, "C:1 D:1", P1));
        var it = Play(game, "Eye Collector", "{B}");
        Hit(game, it, P1, 1, false);
        Assert.Equal(("", ""), (GraveOf(game), GraveOf(game, P1)));
        Fight(game, [it]);
        Assert.Equal(("A", "C", true), (GraveOf(game), GraveOf(game, P1), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, "17:17")]
    [InlineData(false, "17:20")]
    public void Curse_of_Echoes_lets_you_copy_what_the_cursed_player_casts(bool yes, string lives)
    {
        var game = Start(new Do("P1", yes: yes), new Do("P0"));
        Play(game, "Curse of Echoes", "{4}{U}");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(lives, Lives(game));
        Cast(game, "Shock");
        Assert.Equal(int.Parse(lives.Split(':')[1]) - 2, Life(game, P1));
        Turn(game, P1);
        As(game, Body("Ox"), "{1}{G}", by: P1);
        Assert.Equal((0, 1), (On(game, "Ox"), On(game, "Ox", P1)));
    }

    [Theory]
    [InlineData("P1", true, 1, 0)]
    [InlineData("P1", false, 0, 0)]
    [InlineData("P0", true, 0, 1)]
    public void Curse_of_Shallow_Graves_gives_the_attacker_of_the_cursed_player_a_zombie(string cursed, bool yes, int mine, int theirs)
    {
        var game = Start(new Do(cursed, yes: yes), new Do(yes: yes));
        var (one, two, foe) = (Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game));
        Play(game, "Curse of Shallow Graves", "{2}{B}");
        Declare(game, one, two);
        game.Emit(new CombatEnded());
        Assert.Equal((mine, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        if (mine > 0) Assert.Equal(("2/2 Black Creature Zombie", true, false), (Made(game), Tokens(game)[0].Tapped, Tokens(game)[0].Attacking));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("{3}{G}", true, "Battlefield,Hand")]
    [InlineData("{3}{G}", false, "Hand,Hand")]
    [InlineData("{2}{C}{G}", true, "Hand,Hand")]
    public void Wumpus_Aberration_lets_the_opponent_put_a_creature_down_if_no_colorless_mana_was_spent(string mana, bool yes, string zones)
    {
        var game = Start(null, new Do("Ox", yes: yes));
        var (ox, rune) = (Held(game, Body("Ox"), P1), Held(game, Trick(), P1));
        var it = Held(game, "Wumpus Aberration");
        Pool(game, "");
        foreach (var x in Symbols(mana)) for (var i = 0; i < (int.TryParse(x, out var n) ? n : 1); i++) game.Emit(new ManaAdded(P0, x is "C" ? null : Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        game.CheckStateAndTriggers();
        if (zones.StartsWith("Battlefield")) { ResolveTop(game); Assert.Equal(Zone.Stack, In(game, it)); }
        Settle(game);
        Assert.Equal((zones, "6/6 Colorless Creature Beast Eldrazi", true), (Zones(game, ox, rune), Looks(game, it), Has(game, it, "Trample")));
        if (In(game, ox) == Zone.Battlefield) Assert.Equal(P1, Whose(game, ox));
    }

    [Theory]
    [InlineData("Angel", "Battlefield")]
    [InlineData("Demon", "Battlefield")]
    [InlineData("Dragon", "Battlefield")]
    [InlineData("Ox", "Hand")]
    public void Kaalia_of_the_Vast_brings_an_angel_demon_or_dragon_to_the_attack(string type, string zone)
    {
        var game = Start();
        var held = Held(game, Body("Big", 5, 5, type));
        var jace = Walker(game, "Jace Beleren", 9, P1);
        var it = Play(game, "Kaalia of the Vast", "{1}{R}{W}{B}");
        Assert.True(Has(game, it, "Flying"));
        Assail(game, jace, it);
        Assert.Equal(Zone.Hand, In(game, held));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal(zone, Zones(game, held));
        if (zone == "Hand") return;
        Assert.Equal((true, true), (Tapped(game, held), game.State.Object(held).Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal((13, 9), (Life(game, P1), Counters(game, jace, "loyalty")));
    }

    [Fact]
    public void Riveteers_Ascendancy_returns_a_cheaper_creature_once_a_turn()
    {
        var game = Start(new Do(yes: false));
        ObjectId Dead(string name, string cost) => Grave(game, Body(name, cost: cost));
        var (one, two, three, _) = (Dead("One", "{1}"), Dead("Two", "{2}"), Dead("Three", "{3}"), Grave(game, Body("Theirs", cost: "{1}"), P1));
        Play(game, "Riveteers Ascendancy", "{B}{R}{G}");
        var altar = Put(game, "Ashnod's Altar");
        var (want, yes) = ("", false);
        Of(game).Says = (state, asked) => asked switch
        {
            YesNo => new DecisionResponse(Yes: yes),
            ChooseTargets ask => DecisionResponse.Of(ask.Candidates.Where(x => Name(state, x) is { } name && (name == "Food" || name == want)).Take(1)),
            _ => null,
        };
        void Feed(string cost, string aim)
        {
            want = aim;
            Mine(game, name: "Food", cost: cost);
            Act(game, altar, "");
        }
        Feed("{3}", "Two");
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, one, two, three));
        yes = true;
        Feed("{3}", "Two");
        Assert.Equal(("Graveyard,Battlefield,Graveyard", true, "One,Two"), (Zones(game, one, two, three), Tapped(game, two), Offers(game)[^1]));
        Feed("{3}", "One");
        Assert.Equal(Zone.Graveyard, In(game, one));
        Dies(game, Mine(game, cost: "{9}"));
        Turn(game, P1);
        Dies(game, Mine(game, cost: "{9}"));
        Assert.Equal(Zone.Graveyard, In(game, one));
        Feed("{3}", "One");
        Assert.Equal("Battlefield", Zones(game, one));
    }

    [Theory]
    [InlineData("Holy Strength", true, true)]
    [InlineData("Bonesplitter", false, true)]
    [InlineData("Bonesplitter", true, false)]
    public void Danitha_Benalias_Hope_arrives_armed(string what, bool hand, bool yes)
    {
        var game = Start(new Do(what, yes: yes));
        Mine(game);
        Grave(game, "Wild Growth");
        var card = hand ? Held(game, what) : Grave(game, what);
        var it = Play(game, "Danitha, Benalia's Hope", "{4}{W}");
        Assert.Equal("FirstStrike,Lifelink,Vigilance", All(game, it, "FirstStrike", "Lifelink", "Vigilance"));
        Assert.Equal((yes ? it : null, yes ? Zone.Battlefield : hand ? Zone.Hand : Zone.Graveyard, !yes ? "4/4" : what == "Bonesplitter" ? "6/4" : "5/6"), (game.State.Object(card).AttachedTo, In(game, card), PT(game, it)));
    }

    [Fact]
    public void Flameblade_Angel_answers_each_wound_with_one()
    {
        var game = Start();
        var it = Play(game, "Flameblade Angel", "{4}{R}{R}");
        var (foe, mine) = (Foe(game, 1, 9), Mine(game, 1, 9));
        Hit(game, foe, P0, 2, false);
        Assert.Equal(("18:19", true), (Lives(game), Has(game, it, "Flying")));
        Hit(game, foe, mine, 2);
        Assert.Equal("18:18", Lives(game));
        Hit(game, mine, P0, 1, false);
        Hit(game, foe, foe, 1);
        Assert.Equal("17:18", Lives(game));
        Of(game).Says = (_, asked) => asked is YesNo ? new DecisionResponse(Yes: false) : null;
        Hit(game, foe, P0, 1, false);
        Assert.Equal("16:18", Lives(game));
    }

    [Theory]
    [InlineData("Odd", true, "Graveyard,Battlefield,Battlefield")]
    [InlineData("Odd", false, "Battlefield,Battlefield,Battlefield")]
    public void Gilt_Leaf_Winnower_destroys_a_misshapen_creature(string aim, bool yes, string zones)
    {
        var game = Start(new Do(aim, yes: yes));
        var (odd, even, elf) = (Foe(game, 2, 3, "Odd"), Foe(game, name: "Even"), Foe(game, 2, 3, "Elf", "Elf"));
        var late = Mine(game, name: "Grown");
        Count(game, late, "+1/+0", 1);
        var it = Play(game, "Gilt-Leaf Winnower", "{3}{B}{B}");
        Assert.Equal((zones, true), (Zones(game, odd, even, elf), Has(game, it, "Menace")));
        Assert.Equal("Grown,Odd", Offer(game));
    }

    [Fact]
    public void Gilt_Leaf_Winnower_spares_a_creature_that_has_grown_even()
    {
        var game = Start(new Do("Odd"));
        var odd = Foe(game, 2, 3, "Odd");
        Put(game, "Gilt-Leaf Winnower");
        Before(game, () => game.Emit(new CountersChanged(odd, "+1/+0", 1)));
        Assert.Equal(Zone.Battlefield, In(game, odd));
    }

    [Fact]
    public void Leovold_Emissary_of_Trest_draws_as_you_or_yours_are_targeted_and_holds_opponents_to_a_card()
    {
        var game = Start(new Do("P1"), new Do("Mine"));
        var (_, land) = (Mine(game, 9, 9), Put(game, "Forest"));
        As(game, "Leovold, Emissary of Trest", "{B}{G}{U}");
        Cast(game, "Shock", P1);
        Assert.Equal(1, Hand(game));
        Say(game, "", "P0", P1);
        Cast(game, "Shock", P1);
        Assert.Equal(2, Hand(game));
        Say(game, "", "Forest", P1);
        Act(game, Put(game, "Icy Manipulator", P1), "{1}", by: P1);
        Assert.Equal((3, true), (Hand(game), Tapped(game, land)));
        Say(game, "", "Mine");
        Cast(game, "Giant Growth");
        Assert.Equal((3, 0), (Hand(game), Hand(game, P1)));
        Draws(game, 3, P1);
        Draws(game, 2);
        Assert.Equal((5, 1), (Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Draws(game, 1, P1);
        Draws(game, 1, P1);
        Assert.Equal(2, Hand(game, P1));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Verity_Circle_draws_as_an_opponents_creature_is_tapped_but_not_to_attack(bool yes, int cards)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, _, mine, rock) = (Foe(game), Foe(game, name: "Kite", keywords: "Flying"), Mine(game), Stone(game, P1));
        var it = Play(game, "Verity Circle", "{2}{U}");
        Tire(game, mine, rock);
        Settle(game);
        Assert.Equal(0, Hand(game));
        Pay(game, it, "{4}{U}", "tap target");
        Assert.Equal((true, cards, "Foe,Mine"), (Tapped(game, foe), Hand(game), Offer(game)));
        Act(game, it, "{4}{U}", "tap target");
        Assert.Equal(cards, Hand(game));
        Turn(game, P1, Step.Untap);
        Fight(game, [foe]);
        Assert.Equal((18, true, cards), (Life(game), Tapped(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Cold_Eyed_Selkie_draws_as_many_cards_as_it_deals_damage(bool yes, int cards)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Island", P1);
        var foe = Foe(game);
        var it = As(game, "Cold-Eyed Selkie", "{1}{G}{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        Count(game, it, "+1/+1", 2);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal((17, cards), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Pucas_Mischief_trades_for_something_no_dearer(bool yes, int now)
    {
        var game = Start(new Do("Three|Two", yes: yes));
        var (mine, two, four) = (Mine(game, name: "Three", cost: "{3}"), Foe(game, name: "Two", cost: "{2}"), Foe(game, name: "Four", cost: "{5}"));
        Mine(game, name: "Penny", cost: "{1}");
        Put(game, "Plains", P1);
        Play(game, "Puca's Mischief", "{3}{U}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(P0, Whose(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((new PlayerId(now), new PlayerId(1 - now), P1), (Whose(game, mine), Whose(game, two), Whose(game, four)));
        Assert.All(Offers(game), x => Assert.DoesNotContain("Penny", x));
        Assert.All(Offers(game), x => Assert.DoesNotContain("Four", x));
    }

    [Theory]
    [InlineData(true, "Exile", "Battlefield")]
    [InlineData(false, "Battlefield", "Battlefield")]
    public void Fiend_Hunter_holds_a_creature_until_it_leaves(bool yes, string held, string after)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, _, _) = (Foe(game), Mine(game), Stone(game));
        game.Emit(new ControlChanged(foe, P0));
        var it = Play(game, "Fiend Hunter", "{1}{W}{W}");
        Assert.Equal((held, "Foe,Mine"), (Zones(game, foe), Offer(game)));
        Dies(game, it);
        Assert.Equal((after, yes ? P1 : P0), (Zones(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Fiend_Hunter_gone_before_it_resolves_keeps_the_creature_for_good()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Fiend Hunter");
        Before(game, () =>
        {
            game.MoveToZone(it, Zone.Graveyard);
            game.CheckStateAndTriggers();
        });
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(true, 17, "Exile")]
    [InlineData(false, 20, "Graveyard")]
    public void Torrential_Gearhulk_casts_an_instant_from_your_graveyard(bool yes, int life, string zone)
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: yes));
        var (bolt, spike, theirs) = (Grave(game, "Lightning Bolt"), Grave(game, "Lava Spike"), Grave(game, "Shock", P1));
        Turn(game, P1);
        var it = As(game, "Torrential Gearhulk", "{4}{U}{U}");
        Assert.Equal((life, zone, "Graveyard,Graveyard", "5/6"), (Life(game, P1), Zones(game, bolt), Zones(game, spike, theirs), PT(game, it)));
        Assert.Equal(yes ? 1 : 0, game.Log.OfType<SpellCast>().Count(x => x.Item.Source == bolt));
    }

    [Theory]
    [InlineData("Lightning Bolt", 0, 2, 1)]
    [InlineData("Lightning Bolt", 0, 3, 0)]
    [InlineData("Lightning Bolt", 1, 2, 0)]
    public void Aegar_the_Freezing_Flame_draws_for_excess_damage_after_a_spell_of_yours(string spell, int by, int toughness, int cards)
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game, 2, toughness);
        Play(game, "Aegar, the Freezing Flame", "{1}{U}{R}");
        Cast(game, spell, new PlayerId(by));
        Assert.Equal((cards, toughness <= 3 ? Zone.Graveyard : Zone.Battlefield), (Hand(game), In(game, foe)));
    }

    [Fact]
    public void Aegar_the_Freezing_Flame_counts_what_a_giant_or_wizard_dealt_earlier_in_the_turn()
    {
        var game = Start();
        Put(game, "Aegar, the Freezing Flame");
        var (bear, giant) = (Mine(game, 9, 9), Mine(game, 1, 1, "Giant", "Giant"));
        ObjectId Target(string name, PlayerId owner) => Put(game, Body(name, 4, 4), owner);
        Hit(game, bear, Target("A", P1), 9);
        Assert.Equal(0, Hand(game));
        var b = Target("B", P1);
        Hit(game, giant, b, 1);
        Assert.Equal(0, Hand(game));
        Hit(game, bear, b, 4);
        Assert.Equal(1, Hand(game));
        Hit(game, giant, Target("C", P0), 9);
        Assert.Equal(1, Hand(game));
        Hit(game, giant, Walker(game, "Jace Beleren", 3, P1), 4);
        Assert.Equal(2, Hand(game));
        var d = Target("D", P1);
        Hit(game, giant, d, 1);
        Turn(game, P1);
        Hit(game, bear, d, 9);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void White_Glove_Gourmand_cooks_once_if_another_human_of_yours_died()
    {
        var game = Start();
        var it = Play(game, "White Glove Gourmand", "{2}{W}{B}");
        Assert.Equal("1/1 White Creature Human Soldier, 1/1 White Creature Human Soldier", Made(game));
        foreach (var x in new[] { Mine(game), Foe(game, type: "Human") }) Dies(game, x);
        Begin(game, Step.End);
        Assert.Equal(0, On(game, "Food"));
        Turn(game, P1);
        Dies(game, Tokens(game)[0].Id);
        Begin(game, Step.End, P1);
        Assert.Equal(0, On(game, "Food"));
        Turn(game, P0);
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Mine(game, type: "Human"));
        Begin(game, Step.End);
        Assert.Equal((1, Zone.Battlefield), (On(game, "Food"), In(game, it)));
    }

    [Fact]
    public void Tunnel_Ignus_burns_a_player_for_each_land_after_the_first_in_a_turn()
    {
        var game = Start();
        Play(game, "Tunnel Ignus", "{1}{R}");
        void Land(PlayerId who)
        {
            Put(game, "Plains", who);
            Settle(game);
        }
        Land(P0);
        Land(P0);
        Land(P1);
        Assert.Equal("20:20", Lives(game));
        Land(P1);
        Assert.Equal("20:17", Lives(game));
        Land(P1);
        Assert.Equal("20:14", Lives(game));
        Turn(game, P1);
        Land(P1);
        Assert.Equal("20:14", Lives(game));
        Turn(game, P0);
        Top(game, "Forest", P1);
        Top(game, "Forest", P1);
        Turn(game, P1);
        Cast(game, "Skyshroud Claim", P1);
        Assert.Equal("20:8", Lives(game));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Spiny_Starfish_grows_a_starfish_for_each_time_it_regenerated(int times, int made)
    {
        var game = Start();
        var it = Play(game, "Spiny Starfish", "{2}{U}");
        Turn(game, P1);
        Pay(game, it, "{U}", "regenerate");
        for (var i = 0; i < times; i++)
        {
            if (i > 0) Pay(game, it, "{U}", "regenerate");
            game.Destroy(it);
            Settle(game);
        }
        Assert.Equal((Zone.Battlefield, times > 0), (In(game, it), Tapped(game, it)));
        Begin(game, Step.End, P1);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("0/1 Blue Creature Starfish", made)), Made(game));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Fact]
    public void Tinybones_Trinket_Thief_draws_as_a_turn_ends_in_which_an_opponent_discarded()
    {
        var game = Start();
        var it = Play(game, "Tinybones, Trinket Thief", "{1}{B}");
        void Throw(PlayerId who)
        {
            game.Discard(who, Junk(game, who));
            Settle(game);
        }
        Throw(P0);
        Begin(game, Step.End);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        Turn(game, P1);
        Throw(P1);
        Throw(P1);
        Begin(game, Step.End, P1);
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
        Turn(game, P0);
        var card = Junk(game, P1);
        Pay(game, it, "{4}{B}{B}", "loses 10 life");
        Assert.Equal("19:20", Lives(game));
        game.MoveToZone(card, Zone.Library);
        Pay(game, it, "{4}{B}{B}", "loses 10 life");
        Assert.Equal("19:10", Lives(game));
    }

    [Fact]
    public void Runaway_Steam_Kin_heats_up_with_red_spells_and_lets_it_all_out()
    {
        var game = Start();
        var it = Play(game, "Runaway Steam-Kin", "{1}{R}");
        Spell(game, "{G}");
        Spell(game, "{R}", by: P1);
        Assert.Equal(0, Counters(game, it));
        for (var i = 1; i <= 2; i++)
        {
            Spell(game, "{R}{W}");
            Assert.Equal(i, Counters(game, it));
        }
        Assert.Equal("", Ready(game, it));
        for (var i = 0; i < 2; i++) Spell(game, "{R}");
        Assert.Equal(3, Counters(game, it));
        Assert.Equal(("RRR", 0), (Makes(game, it), Counters(game, it)));
    }

    /// <summary>"RRR" if it can be used for mana now.</summary>
    static string Ready(Game game, ObjectId id)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var can = game.LegalActions(P0).Any(x => x is ActivateAbility use && use.Source == id);
        game.TapsForManaByHand = [];
        return can ? "RRR" : "";
    }

    [Theory]
    [InlineData(true, "22:18")]
    [InlineData(false, "20:20")]
    public void Knights_of_the_Black_Rose_avenge_the_crown_you_had_as_the_turn_began(bool had, string lives)
    {
        var game = Start();
        Play(game, "Knights of the Black Rose", "{3}{W}{B}");
        Assert.Equal((P0, "20:20"), (game.State.Monarch, Lives(game)));
        if (had) Turn(game, P1);
        game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal(lives, Lives(game));
        Turn(game, P0);
        game.Emit(new BecameMonarch(P0));
        game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Guardian_of_the_Ages_wakes_for_good_as_you_or_your_planeswalker_are_attacked(bool walker)
    {
        var game = Start();
        var it = Play(game, "Guardian of the Ages", "{7}");
        var (mine, foe) = (Mine(game), Foe(game));
        var jace = Walker(game, "Jace Beleren", 5);
        Assert.Equal("Mine", Declare(game, it, mine));
        Assert.Equal("Defender", All(game, it, "Defender", "Trample"));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        game.Emit(new StepBegan(Step.BeginCombat, P1));
        if (walker) Assail(game, jace, foe); else Attack(game, foe);
        Assert.Equal("Trample", All(game, it, "Defender", "Trample"));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Assert.Equal("Guardian of the Ages", Declare(game, it));
        Turn(game, P1);
        Assert.Equal("Trample", All(game, it, "Defender", "Trample"));
    }

    [Fact]
    public void All_Will_Be_One_hears_energy_and_the_poison_of_several_attackers_at_once()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 20);
        var (one, two) = (Put(game, "Glistener Elf"), Put(game, "Glistener Elf"));
        Put(game, "All Will Be One");
        Cast(game, "Attune with Aether");
        Assert.Equal(2, Damage(game, foe));
        Cast(game, "Glimmer of Genius", P1);
        Assert.Equal(2, Damage(game, foe));
        Fight(game, [one, two]);
        Assert.Equal((4, 2, "2,2"), (Damage(game, foe), game.State.Player(P1).Poison, string.Join(",", game.Log.OfType<DamageDealt>().Where(x => x.Target.Object == foe).Select(x => x.Amount))));
    }

    [Fact]
    public void Ob_Nixilis_Captive_Kingpin_kin_Exquisite_Blood_drinks_one_combat_in_a_single_draught()
    {
        var game = Start();
        var (one, two) = (Mine(game, name: "One"), Mine(game, 1, 1, "Two"));
        Put(game, "Exquisite Blood");
        Fight(game, [one, two]);
        Assert.Equal(("23:17", "3"), (Lives(game), string.Join(",", game.Log.OfType<LifeChanged>().Where(x => x.Player == P0).Select(x => x.Delta))));
        Hit(game, one, P1, 1, false);
        Hit(game, two, P1, 1, false);
        Assert.Equal("25:15", Lives(game));
    }

    [Fact]
    public void Pucas_Mischief_kin_Spawnbroker_offers_only_what_has_a_partner()
    {
        var game = Start();
        var (big, small, foe) = (Mine(game, 3, 3, "Big"), Mine(game, 1, 1, "Small"), Foe(game, 3, 3));
        Play(game, "Spawnbroker", "{2}{U}");
        Assert.Equal((P1, P0, P0), (Whose(game, big), Whose(game, foe), Whose(game, small)));
        Assert.All(Offers(game), x => Assert.DoesNotContain("Small", x));
    }

    [Fact]
    public void Nantuko_Shrine_counts_the_spell_itself_once_it_is_countered()
    {
        var game = Start(new Do("P1"), new Do("Lightning Bolt"));
        Put(game, "Nantuko Shrine");
        Grave(game, "Lightning Bolt");
        var bolt = Cast(game, "Lightning Bolt", settle: false);
        game.CheckStateAndTriggers();
        Cast(game, "Counterspell");
        Assert.Equal((Zone.Graveyard, 20, 2), (In(game, bolt), Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Aven Shrine", "22:20", 1)]
    [InlineData("Dwarven Shrine", "16:20", 1)]
    [InlineData("Cabal Shrine", "20:20", 0)]
    public void Nantuko_Shrine_and_its_kin_know_the_name_of_a_countered_spell(string shrine, string lives, int held)
    {
        var game = Start(new Do("P1"), new Do("Lightning Bolt"));
        Put(game, shrine);
        Grave(game, "Lightning Bolt");
        var bolt = Cast(game, "Lightning Bolt", settle: false);
        game.CheckStateAndTriggers();
        var card = Junk(game);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Graveyard, lives, held), (In(game, bolt), Lives(game), Hand(game)));
    }

    [Fact]
    public void Nantuko_Shrine_kin_Bloodbond_March_returns_the_countered_creature_itself()
    {
        var game = Start(new Do("Glistener Elf"));
        Put(game, "Bloodbond March");
        var old = Grave(game, "Glistener Elf", P1);
        var bears = Cast(game, "Glistener Elf", settle: false);
        game.CheckStateAndTriggers();
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, bears), In(game, old)));
    }
}
