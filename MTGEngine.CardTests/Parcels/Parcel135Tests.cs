using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 135: cards with an ability no other card has, much of it "if you do", "when you do" and "if you don't".</summary>
public sealed class Parcel135Tests : CardPlay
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

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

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

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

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

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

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

    /// <summary>Casts the back face of a card from the hand for exactly this mana.</summary>
    static ObjectId Back(Game game, string card, string mana)
    {
        var id = Held(game, card);
        bool Open() => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id && x.Alternative == Game.BackFaceCast);
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.False(Open(), $"castable for {less}");
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == id && x.Alternative == Game.BackFaceCast), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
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

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    /// <summary>The last defense counter is gone: the siege is defeated.</summary>
    static void Defeat(Game game, ObjectId siege) => Count(game, siege, "defense", -Counters(game, siege, "defense"));

    /// <summary>What is on the stack once all that triggered has been put there.</summary>
    static int Waiting(Game game)
    {
        game.CheckStateAndTriggers();
        return game.State.Stack.Count;
    }

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    /// <summary>Opens a locked door of a room for exactly this mana.</summary>
    static void Unlock(Game game, ObjectId room, string mana)
    {
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Open(less), $"opens for {less}");
        Assert.True(Open(mana), "can't be unlocked");
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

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

    /// <summary>The next coin flipped comes up like this.</summary>
    static void Coin(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next(2);
    }

    static bool Out(Game game, ObjectId id) => game.State.Object(id) is { Zone: Zone.Battlefield, PhasedOut: true };

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order());

    static ObjectId Id(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    [Theory]
    [InlineData("Ox:3", "Cow:2", 2)]
    [InlineData("Ox:2", "Cow:2", 2)]
    [InlineData("Ox:1", "Cow:2", 0)]
    public void Cait_Cage_Brawler_grows_if_you_discard_the_dearest_card_or_one_as_dear(string mine, string theirs, int counters)
    {
        var game = Start(new Do("Ox"), new Do("Cow"));
        Deck(game, mine);
        Deck(game, theirs, P1);
        Junk(game);
        Junk(game, P1);
        var it = Play(game, "Cait, Cage Brawler", "{R}{G}");
        Declare(game, it);
        Assert.Equal(("Ox", "Cow", "Junk", "Junk", counters), (GraveOf(game), GraveOf(game, P1), HandOf(game), HandOf(game, P1), Counters(game, it)));
        Assert.True(Has(game, it, "Indestructible"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Cait_Cage_Brawler_does_not_grow_if_you_had_no_card_to_discard()
    {
        var game = Start();
        var it = Put(game, "Cait, Cage Brawler");
        Put(game, "Possessed Portal", P1);
        Junk(game, P1);
        Declare(game, it);
        Assert.Equal((0, 0, "Junk"), (Counters(game, it), Hand(game), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData("Ox", "2/2 Black Creature Rogue", 20)]
    [InlineData("Forest", "Colorless Artifact Treasure", 20)]
    [InlineData("Trick", "", 23)]
    [InlineData("Dryad Arbor", "2/2 Black Creature Rogue, Colorless Artifact Treasure", 20)]
    public void Misfortune_Teller_makes_of_an_exiled_card_what_its_type_says(string dead, string made, int life)
    {
        var game = Start(new Do(dead + "|Late"));
        var it = Grave(game, dead switch { "Ox" => Body("Ox"), "Trick" => Trick(), _ => Named(dead) }, P1);
        var teller = Play(game, "Misfortune Teller", "{3}{B}");
        Assert.Equal((made, life, Zone.Exile, true), (Made(game), Life(game), In(game, it), Has(game, teller, "Deathtouch")));
        var late = Grave(game, Trick(name: "Late"));
        Fight(game, [teller]);
        Assert.Equal((life + 3, 17, Zone.Exile, made), (Life(game), Life(game, P1), In(game, late), Made(game)));
    }

    [Fact]
    public void Lavabrink_Floodgates_bursts_at_the_third_counter_each_player_choosing_in_their_own_upkeep()
    {
        var game = Start();
        var (mine, tough, foe) = (Mine(game, 2, 6), Mine(game, 2, 7, "Tough"), Foe(game, 6, 6));
        var it = Play(game, "Lavabrink Floodgates", "{3}{R}");
        Assert.Equal("RR", Makes(game, it));
        string Upkeep(PlayerId whose, string choice)
        {
            Say(game, "doom counter", choice == "no" ? "no" : "yes", whose);
            Say(game, "choose one", choice, whose);
            Turn(game, whose, Step.Upkeep);
            return In(game, it) == Zone.Battlefield ? $"{Counters(game, it, "doom")}" : "gone";
        }
        Assert.Equal("1,2,1,1,2,gone", string.Join(",", Upkeep(P0, "put"), Upkeep(P1, "put"), Upkeep(P0, "remove"), Upkeep(P1, "no"), Upkeep(P0, "put"), Upkeep(P1, "put")));
        Assert.Equal(("Graveyard,Battlefield,Graveyard", 6, "20:20"), (Zones(game, mine, tough, foe), Damage(game, tough), Lives(game)));
        Assert.NotEqual(0, Times(game, "When your opponent does, ", P1));
    }

    [Fact]
    public void Lavabrink_Floodgates_does_not_burst_when_it_goes_in_another_way()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Put(game, "Lavabrink Floodgates");
        Count(game, it, "doom", 3);
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Theory]
    [InlineData("", 19)]
    [InlineData("Cleric Warrior", 19)]
    [InlineData("Cleric Rogue Warrior", 17)]
    [InlineData("Cleric+Wizard Rogue+Cleric Warrior+Rogue", 17)]
    [InlineData("Cleric+Rogue Warrior", 19)]
    public void The_Destined_Black_Mage_hurts_for_noncreature_spells_and_more_with_a_full_party(string party, int life)
    {
        var game = Start(new Do("Mine"));
        foreach (var type in party.Split(' ', StringSplitOptions.RemoveEmptyEntries)) Mine(game, name: type, type: type.Replace('+', ' '));
        Foe(game, type: "Rogue");
        var it = Play(game, "The Destined Black Mage", "{2}{B}");
        As(game, Body("Ox"), "{1}{G}");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0);
        Spell(game, "{1}");
        Assert.Equal($"20:{life}", Lives(game));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{B}{T}", "deathtouch");
        Assert.Equal((true, false, true), (Has(game, mine, "Deathtouch"), Has(game, foe, "Deathtouch"), Has(game, it, "Deathtouch")));
        Assert.DoesNotContain("The Destined Black Mage", Offer(game));
    }

    [Theory]
    [InlineData("Wizard Rogue", 1)]
    [InlineData("Wizard Rogue Warrior", 3)]
    public void The_Destined_White_Mage_strengthens_a_creature_when_you_gain_life_and_thrice_with_a_full_party(string party, int counters)
    {
        var game = Start(new Do("Mine"));
        foreach (var type in party.Split(' ')) Mine(game, name: type, type: type);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "The Destined White Mage", "{2}{W}");
        Gain(game, 2, P1);
        Assert.Equal(0, Counters(game, mine));
        Gain(game, 2);
        Assert.Equal((counters, 0), (Counters(game, mine), Counters(game, it)));
        Pay(game, it, "{W}{T}", "lifelink");
        Assert.Equal((true, false, true), (Has(game, mine, "Lifelink"), Has(game, foe, "Lifelink"), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Sab_Sunen_Luxa_Embodied_fights_while_its_counters_are_even_and_draws_when_they_become_odd()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Sab-Sunen, Luxa Embodied", "{3}{G}{U}");
        Assert.Equal("Indestructible,Reach,Trample", All(game, it, "Indestructible", "Reach", "Trample"));
        Assert.Equal("Sab-Sunen, Luxa Embodied", Declare(game, it));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((1, 2, ""), (Counters(game, it), Hand(game), Declare(game, it)));
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Assert.Equal((1, 2), (Counters(game, it), Hand(game)));
        Turn(game, P1, Step.Main1);
        Declare(game, foe);
        Assert.Equal(("", 1), (Blocks(game, (it, foe)), Counters(game, it)));
        Strike(game);
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((2, 2, "Sab-Sunen, Luxa Embodied"), (Counters(game, it), Hand(game), Declare(game, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Turn(game, P1, Step.Untap);
        Declare(game, foe);
        Assert.Equal("Sab-Sunen, Luxa Embodied", Blocks(game, (it, foe)));
        Strike(game);
        Count(game, it, "charge", 1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((3, 2, "Sab-Sunen, Luxa Embodied"), (Counters(game, it), Hand(game), Declare(game, it)));
    }

    [Theory]
    [InlineData(true, "Mine|Foe", "2,1,6,1")]
    [InlineData(false, "Mine|Foe", "1,1,3,1")]
    [InlineData(true, "Mine", "4,0,6,1")]
    public void Court_of_Garenbrig_distributes_two_counters_and_doubles_yours_for_the_monarch(bool monarch, string aims, string counters)
    {
        var game = Start();
        var (mine, foe, other, theirs) = (Mine(game), Foe(game), Mine(game, name: "Other"), Foe(game, name: "Theirs"));
        Count(game, other, "+1/+1", 3);
        Count(game, other, "charge", 1);
        Count(game, theirs, "+1/+1", 1);
        Play(game, "Court of Garenbrig", "{1}{G}{G}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) game.Emit(new BecameMonarch(P1));
        Say(game, "target", aims);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("0,0,3,1", Counted(game, "+1/+1", mine, foe, other, theirs));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((counters, 1), (Counted(game, "+1/+1", mine, foe, other, theirs), Counters(game, other, "charge")));
    }

    [Theory]
    [InlineData("Forest", true, Zone.Battlefield)]
    [InlineData("Forest", false, Zone.Hand)]
    [InlineData("Ox:2", true, Zone.Hand)]
    public void Risen_Reef_puts_a_land_down_tapped_or_takes_the_card(string top, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var card = Deck(game, top).Single();
        var it = Play(game, "Risen Reef", "{1}{G}{U}");
        Assert.Equal(zone, In(game, card));
        if (zone == Zone.Battlefield) Assert.True(Tapped(game, card));
        var next = Deck(game, top).Single();
        Come(game, Body("Bear"));
        Come(game, Body("Theirs", type: "Elemental"), P1);
        Assert.Equal(Zone.Library, In(game, next));
        Come(game, Body("Spark", type: "Elemental"));
        Assert.Equal((zone, "1/1"), (In(game, next), PT(game, it)));
    }

    [Theory]
    [InlineData("Ox:2", true, Zone.Battlefield)]
    [InlineData("Ox:2", false, Zone.Hand)]
    [InlineData("Forest", true, Zone.Battlefield)]
    [InlineData("Rune:1:Instant", true, Zone.Hand)]
    public void NYami_Class_Mother_Ship_puts_down_the_permanent_card_on_top_or_takes_it(string top, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var crew = Mine(game, 3, 3);
        var card = Deck(game, top).Single();
        var it = Play(game, "N'Yami-Class Mother Ship", "{6}");
        Pay(game, it, "", "crew");
        Assert.Equal(("5/7", "Flying,Haste,Vigilance", true), (PT(game, it), All(game, it, "Flying", "Haste", "Vigilance"), Tapped(game, crew)));
        Fight(game, [it]);
        Assert.Equal((15, zone, false), (Life(game, P1), In(game, card), Tapped(game, it)));
        if (zone == Zone.Battlefield) Assert.False(Tapped(game, card));
    }

    [Theory]
    [InlineData("Ox:2", true, "Battlefield", "")]
    [InlineData("Ox:2", false, "Exile", "1/1 Blue Creature Fish")]
    [InlineData("Rune:1:Instant", true, "Exile", "1/1 Blue Creature Fish")]
    public void Fishing_Gear_hauls_in_their_top_card_or_else_a_fish(string top, bool yes, string zone, string made)
    {
        var game = Start(new Do(yes: yes));
        var mine = Mine(game);
        var card = Deck(game, top, P1).Single();
        var it = Play(game, "Fishing Gear", "{3}");
        Pay(game, it, "{2}", "equip");
        Fight(game, [mine]);
        Assert.Equal((zone, made, 18), (Zones(game, card), Made(game), Life(game, P1)));
        if (zone == "Battlefield") Assert.Equal(P0, Whose(game, card));
    }

    [Theory]
    [InlineData("Ghoul:2", "Hand", true, true)]
    [InlineData("Ghoul:2", "Graveyard", false, true)]
    [InlineData("Ghoul:2", "Library", false, false)]
    [InlineData("Ox:2", "Graveyard", true, true)]
    [InlineData("Ox:2", "Library", true, false)]
    public void Archghoul_of_Thraben_digs_for_a_zombie_as_one_of_yours_dies(string top, string zone, bool take, bool bury)
    {
        var game = Start();
        Say(game, "graveyard", bury ? "yes" : "no");
        Say(game, "reveal", take ? "yes" : "no");
        var card = Top(game, Body(top.Split(':')[0], type: top.StartsWith("Ghoul") ? "Zombie" : "Bear"));
        var it = Play(game, "Archghoul of Thraben", "{2}{B}");
        Dies(game, Mine(game, name: "Bear"));
        Dies(game, Foe(game, type: "Zombie"));
        Assert.Equal(0, Of(game).Asked.Count(x => x is YesNo));
        Dies(game, Mine(game, type: "Zombie"));
        Assert.Equal(zone, Zones(game, card));
        var last = Top(game, Body(top.Split(':')[0], type: top.StartsWith("Ghoul") ? "Zombie" : "Bear"));
        Dies(game, it);
        Assert.Equal(zone, Zones(game, last));
    }

    [Theory]
    [InlineData("Forest", "Battlefield", 20)]
    [InlineData("Ox", "Battlefield", 20)]
    [InlineData("Lava Spike", "Graveyard", 17)]
    [InlineData("Giant Growth", "Exile", 20)]
    public void Omen_Machine_stops_draws_and_has_the_player_of_the_turn_play_their_top_card(string top, string zone, int life)
    {
        var game = Start(new Do("none"), new Do("P0", yes: false));
        Play(game, "Omen Machine", "{6}");
        var card = Top(game, top == "Ox" ? Body("Ox") : Named(top), P1);
        var mine = Library(game);
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P1, Step.Draw);
        Assert.Equal((zone, life, mine, 0), (Zones(game, card), Life(game), Library(game), Hand(game, P1)));
        if (zone == "Battlefield") Assert.Equal((P1, false), (Whose(game, card), Tapped(game, card)));
    }

    [Theory]
    [InlineData("Ally", true, "Battlefield")]
    [InlineData("Ally", false, "Library")]
    [InlineData("Stranger", true, "Library")]
    [InlineData("Rune", true, "Library")]
    public void Descendants_Path_lets_you_cast_a_relative_for_nothing_or_buries_the_card(string top, bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        Mine(game, type: "Elf Druid");
        Foe(game, type: "Goblin");
        var card = Top(game, top == "Rune" ? Trick(name: "Rune") : Body(top, type: top == "Ally" ? "Human Druid" : "Goblin"));
        Play(game, "Descendants' Path", "{2}{G}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(top, Topmost(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, zone == "Library" ? top : "Forest"), (Zones(game, card), Bottoms(game, 1)));
        Assert.Equal(zone == "Library" ? 0 : 1, game.Log.OfType<SpellCast>().Count(x => x.Item.Source == card));
    }

    [Theory]
    [InlineData("Bear", false, true, 17)]
    [InlineData("Giant", false, true, 14)]
    [InlineData("Giant", true, true, 14)]
    [InlineData("Giant", false, false, 20)]
    public void Surtland_Flinger_flings_another_creature_for_its_power_and_a_giant_for_twice_that(string type, bool token, bool yes, int life)
    {
        var game = Start(new Do("Ally|P1", yes: yes));
        var ally = Put(game, Body("Ally", 2, 2, type) with { IsToken = token }, P0);
        Count(game, ally, "+1/+1", 1);
        var it = Play(game, "Surtland Flinger", "{3}{R}{R}");
        Declare(game, it);
        Assert.Equal((life, yes ? 0 : 1, "4/6"), (Life(game, P1), On(game, "Ally"), PT(game, it)));
    }

    [Fact]
    public void Lim_Dul_the_Necromancer_raises_the_dead_of_the_opponent_as_zombies_for_pay()
    {
        var game = Start();
        var (foe, other, mine) = (Foe(game, type: "Elf"), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Lim-Dûl the Necromancer", "{5}{B}{B}");
        Pool(game, "{1}{B}");
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, 2), (In(game, mine), game.P0().Pool.Total));
        Dies(game, foe);
        Assert.Equal(("2/2 Green Creature Elf Zombie", P0, 0), (Looks(game, foe), Whose(game, foe), game.P0().Pool.Total));
        Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, other));
        Say(game, "target", "Foe");
        Pay(game, it, "{1}{B}", "regenerate");
        Assert.Equal("Foe", Offer(game, "target"));
        Hit(game, it, foe, 5);
        Assert.Equal((Zone.Battlefield, true), (In(game, foe), Tapped(game, foe)));
    }

    [Fact]
    public void Lim_Dul_the_Necromancer_makes_no_zombie_of_a_card_that_is_no_creature()
    {
        var game = Start();
        var land = Put(game, "Mutavault", P1);
        Put(game, "Lim-Dûl the Necromancer");
        Use(game, land, "becomes a 2/2", P1);
        Assert.True(Now(game, land).IsCreature);
        Pool(game, "{1}{B}");
        Dies(game, land);
        Assert.Equal(("Colorless Land", P0), (Looks(game, land), Whose(game, land)));
    }

    [Fact]
    public void Shapeshifters_Marrow_becomes_the_creature_card_the_opponent_reveals_and_stays_so()
    {
        var game = Start();
        var it = Play(game, "Shapeshifter's Marrow", "{2}{U}{U}");
        var mine = Library(game);
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("Blue Enchantment", "Plains", mine), (Looks(game, it), Topmost(game, P1), Library(game)));
        var card = Top(game, "Serra Angel", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("4/4 White Creature Angel", "Flying,Vigilance", Zone.Graveyard), (Looks(game, it), Kw(game, it), In(game, card)));
        Top(game, "Shivan Dragon", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("4/4 White Creature Angel", "Shivan Dragon"), (Looks(game, it), Topmost(game, P1)));
    }

    [Fact]
    public void Identity_Thief_takes_the_place_of_a_creature_until_the_end_of_the_turn()
    {
        var game = Start(new Do("Serra Angel"));
        var angel = Put(game, "Serra Angel", P1);
        Put(game, Body("Tok") with { IsToken = true }, P1);
        var it = Play(game, "Identity Thief", "{2}{U}{U}");
        Assert.Equal("0/3", PT(game, it));
        Declare(game, it);
        Assert.Equal(("4/4 White Creature Angel", Zone.Exile, true), (Looks(game, it), In(game, angel), game.State.Object(it).Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal(16, Life(game, P1));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1, "4/4"), (In(game, angel), Whose(game, angel), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("0/3 Blue Creature Shapeshifter", Looks(game, it));
    }

    [Fact]
    public void Identity_Thief_stays_itself_if_you_will_not_and_offers_no_token()
    {
        var game = Start(new Do("Foe", yes: false));
        var foe = Foe(game);
        Put(game, Body("Tok") with { IsToken = true }, P1);
        var it = Put(game, "Identity Thief");
        Declare(game, it);
        Assert.Equal(("0/3", Zone.Battlefield), (PT(game, it), In(game, foe)));
        Assert.DoesNotContain("Tok", string.Join(",", Offers(game)));
    }

    [Theory]
    [InlineData(true, "20:14", "Graveyard")]
    [InlineData(false, "20:20", "Hand")]
    public void Krark_the_Thumbless_copies_your_spell_or_hands_it_back(bool won, string lives, string zone)
    {
        var game = Start(new Do("P1"));
        Play(game, "Krark, the Thumbless", "{1}{R}");
        Coin(game, won);
        var bolt = Cast(game, "Lightning Bolt");
        Assert.Equal((lives, zone), (Lives(game), Zones(game, bolt)));
        Turn(game, P1);
        Of(game, P1).Picks["target"] = "P0";
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Krark_the_Thumbless_lets_the_copy_have_another_target_and_leaves_creature_spells_alone()
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game, 3, 3);
        Put(game, "Krark, the Thumbless");
        var (ox, flips) = (As(game, Body("Ox"), "{1}{G}"), game.Log.Count);
        Assert.Equal(Zone.Battlefield, In(game, ox));
        Coin(game, true);
        Cast(game, "Lightning Bolt", settle: false);
        game.CheckStateAndTriggers();
        Say(game, "target", "Foe");
        Settle(game);
        Assert.Equal(("20:17", Zone.Graveyard), (Lives(game), In(game, foe)));
    }

    [Theory]
    [InlineData("Black", true, "Exile", "Battlefield")]
    [InlineData("Black", false, "Graveyard", "Graveyard")]
    [InlineData("Green", true, "Graveyard", "Graveyard")]
    public void Ichorid_returns_for_a_black_creature_card_in_your_upkeep_and_goes_at_the_end(string color, bool yes, string food, string zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ichorid", "{3}{B}");
        Assert.True(Has(game, it, "Haste"));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var dead = Grave(game, Body("Dead", cost: color == "Black" ? "{1}{B}" : "{1}{G}"));
        Grave(game, Trick("{B}"));
        Grave(game, Body("Theirs", cost: "{B}"), P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((food, zone), (Zones(game, dead), Zones(game, it)));
    }

    [Fact]
    public void Alania_Divergent_Storm_copies_the_first_instant_sorcery_and_otter_of_a_turn_for_a_card()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Alania, Divergent Storm", "{3}{U}{R}");
        Cast(game, "Lightning Bolt");
        Assert.Equal(("20:14", 1), (Lives(game), Hand(game, P1)));
        Cast(game, "Lightning Bolt");
        Assert.Equal(("20:11", 1), (Lives(game), Hand(game, P1)));
        Cast(game, "Lava Spike");
        Assert.Equal(("20:5", 2), (Lives(game), Hand(game, P1)));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal((1, 2), (On(game, "Ox"), Hand(game, P1)));
        As(game, Body("Otty", type: "Otter"), "{1}{G}");
        Assert.Equal((2, 3, 1), (On(game, "Otty"), Hand(game, P1), Tokens(game).Count));
        As(game, Body("Otto", type: "Otter"), "{1}{G}");
        Assert.Equal((1, 3, "3/5"), (On(game, "Otto"), Hand(game, P1), PT(game, it)));
        Turn(game, P0);
        Say(game, "draw", "no");
        Cast(game, "Lightning Bolt");
        Assert.Equal(("20:2", 3), (Lives(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "Exile", 18, "1/1 White Creature Angel")]
    [InlineData(false, "Graveyard", 20, "")]
    public void Kinzu_of_the_Bleak_Coven_makes_a_toxic_likeness_of_your_dead(bool yes, string zone, int life, string made)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Kinzu of the Bleak Coven", "{4}{B}");
        var angel = Put(game, "Serra Angel");
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Assert.Equal(("20:20", true, "5/4"), (Lives(game), Has(game, it, "Flying"), PT(game, it)));
        Dies(game, angel);
        Assert.Equal((zone, life, made), (Zones(game, angel), Life(game), Made(game)));
        if (!yes) return;
        var token = Tokens(game).Single().Id;
        Assert.Equal("Flying,Vigilance", All(game, token, "Flying", "Vigilance"));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [token]);
        Assert.Equal((19, 1), (Life(game, P1), game.P1().Poison));
        Dies(game, token);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(true, "1-1")]
    [InlineData(false, "0-0")]
    public void Hordewing_Skaab_lifts_the_other_zombies_and_loots_once_for_their_damage(bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var (one, two, bear, theirs) = (Mine(game, type: "Zombie"), Mine(game, name: "Two", type: "Zombie"), Mine(game, name: "Bear"), Foe(game, type: "Zombie"));
        var it = Play(game, "Hordewing Skaab", "{4}{U}");
        Assert.Equal("Flying,Flying,,,Flying", string.Join(",", new[] { one, two, bear, theirs, it }.Select(x => All(game, x, "Flying"))));
        Fight(game, [bear]);
        Assert.Equal("0-0", Flow(game));
        Go(game, Step.Main2);
        Junk(game);
        Fight(game, [one, two]);
        Assert.Equal((flow, 14), (Flow(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Foot_Chopper_draws_for_the_power_of_the_sacrificed_creature(bool yes, int drawn)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Foot Chopper", "{1}{B}");
        var ninja = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Black Creature Ninja", ninja, true), (Looks(game, ninja), game.State.Object(it).AttachedTo.Value, Has(game, ninja, "Flying")));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{2}", "equip");
        Assert.Equal((mine, false), (game.State.Object(it).AttachedTo.Value, Has(game, ninja, "Flying")));
        Fight(game, [mine, ninja]);
        Assert.Equal((drawn, yes ? "Graveyard,Battlefield,Battlefield" : "Battlefield,Battlefield,Battlefield", 16), (Hand(game), Zones(game, mine, ninja, it), Life(game, P1)));
    }

    [Fact]
    public void Lorehold_the_Historian_rummages_in_the_upkeep_of_the_opponent_and_gives_miracle()
    {
        var game = Start(new Do("Junk|P1"));
        var it = Play(game, "Lorehold, the Historian", "{3}{R}{W}");
        Assert.Equal(("5/5", "Flying,Haste"), (PT(game, it), All(game, it, "Flying", "Haste")));
        var spike = Top(game, "Lava Spike");
        Junk(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Junk", HandOf(game));
        Turn(game, P1);
        Pool(game, "{2}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("Junk,Lava Spike", "20:17", 0), (GraveOf(game), Lives(game), game.P0().Pool.Total));
        Assert.Equal(Zone.Graveyard, In(game, spike));
    }

    [Theory]
    [InlineData("Ox:3", true, 0)]
    [InlineData("Lava Spike", false, 2)]
    [InlineData("Lava Spike", true, 1)]
    public void Lorehold_the_Historian_gives_miracle_only_to_an_instant_or_sorcery_drawn_first(string top, bool second, int mana)
    {
        var game = Start(new Do("Junk|P1"));
        Put(game, "Lorehold, the Historian");
        Junk(game);
        if (top.Contains(':')) Deck(game, top); else Top(game, top);
        Turn(game, P1);
        if (!top.Contains(':') && !second) Say(game, "discard", "no");
        Pool(game, $"{{{(mana == 0 ? 2 : mana)}}}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Banon_the_Returners_Leader_casts_one_creature_a_turn_that_was_put_into_your_graveyard_from_elsewhere()
    {
        var game = Start();
        var it = Play(game, "Banon, the Returners' Leader", "{R}{W}");
        var (ox, cow) = (Held(game, Body("Ox")), Held(game, Body("Cow")));
        var (dead, old, rune) = (Mine(game, name: "Dead"), Held(game, Body("Old")), Held(game, Trick("{1}{G}", name: "Rune")));
        game.Discard(P0, old);
        Turn(game, P0);
        foreach (var id in new[] { ox, cow, rune }) game.Discard(P0, id);
        Dies(game, dead);
        Assert.Equal("yes,yes,no,no,no", string.Join(",", new[] { ox, cow, dead, old, rune }.Select(x => For(game, x, "{1}{G}") ? "yes" : "no")));
        Assert.False(For(game, ox, "{2}"));
        As(game, ox, "{1}{G}");
        Assert.Equal((Zone.Battlefield, false, "1/3"), (In(game, ox), For(game, cow, "{1}{G}"), PT(game, it)));
        Turn(game, P0);
        Assert.False(For(game, cow, "{1}{G}"));
    }

    [Fact]
    public void Banon_the_Returners_Leader_casts_from_milled_and_countered_cards_but_not_in_the_opponents_turn()
    {
        var game = Start();
        Put(game, "Banon, the Returners' Leader");
        var flash = Top(game, Body("Quick", keywords: "Flash"));
        Turn(game, P1);
        game.MoveToZone(flash, Zone.Graveyard);
        Assert.False(For(game, flash, "{1}{G}"));
        var ox = Top(game, Body("Ox"));
        Turn(game, P0);
        game.MoveToZone(ox, Zone.Graveyard);
        Assert.Equal((true, false), (For(game, ox, "{1}{G}"), For(game, flash, "{1}{G}")));
    }

    [Theory]
    [InlineData("{1}", true, 1, "1-1")]
    [InlineData("{1}", true, 0, "0-0")]
    [InlineData("", true, 1, "0-0")]
    [InlineData("{1}", false, 1, "0-0")]
    public void Banon_the_Returners_Leader_rummages_for_pay_whenever_you_attack(string mana, bool yes, int cards, string flow)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Banon, the Returners' Leader");
        for (var i = 0; i < cards; i++) Junk(game);
        Combat(game, Step.BeginCombat, []);
        var (one, two) = (Mine(game), Mine(game, name: "Two"));
        Pool(game, mana);
        Combat(game, Step.DeclareAttackers, [one, two]);
        Assert.Equal((flow, "Mine,Two"), (Flow(game), Attacking(game)));
    }

    [Theory]
    [InlineData(true, 1, "Stone")]
    [InlineData(false, 0, "")]
    public void Saw_cuts_up_another_permanent_for_a_card(bool yes, int drawn, string gone)
    {
        var game = Start(new Do("Mine|Stone", yes: yes));
        var mine = Mine(game);
        Stone(game);
        Stone(game, P1, "Theirs");
        var it = Play(game, "Saw", "{2}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        Declare(game, mine);
        Assert.Equal((drawn, gone), (Hand(game), GraveOf(game)));
        if (!yes) return;
        Turn(game, P0);
        Declare(game, mine);
        Assert.Equal((1, "Stone"), (Hand(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("Stone", "Exile", 1)]
    [InlineData("", "Battlefield", 0)]
    public void Thief_of_Existence_steals_as_it_is_cast_and_gives_a_card_back_when_it_leaves_if_it_did(string aim, string zone, int drawn)
    {
        var game = Start();
        var stone = Stone(game, P1);
        Stone(game);
        Foe(game);
        Put(game, Thing("Dear", "{5}", "Artifact"), P1);
        Put(game, "Plains", P1);
        Say(game, "target", aim);
        var it = Held(game, "Thief of Existence");
        Assert.False(For(game, it, "{W}{B}{G}"));
        As(game, it, "{2}{G}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((zone, Zone.Stack, "Stone"), (Zones(game, stone), In(game, it), Offer(game, "target")));
        Settle(game);
        Assert.Equal("3/4 Colorless Creature Eldrazi", Looks(game, it));
        Dies(game, it);
        Assert.Equal((drawn, 0), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(3, 1, 2, false)]
    [InlineData(2, 2, 0, true)]
    [InlineData(1, 3, 0, true)]
    public void Mr_Foxglove_draws_up_to_the_opponents_hand_or_lets_a_creature_out(int theirs, int mine, int drawn, bool down)
    {
        var game = Start();
        var it = Play(game, "Mr. Foxglove", "{2}{G}{W}{U}");
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        for (var i = 1; i < mine; i++) Junk(game);
        var ox = Held(game, Body("Ox"));
        Declare(game, it);
        Assert.Equal((drawn, down ? Zone.Battlefield : Zone.Hand, true), (game.Log.OfType<Drew>().Count(x => x.Player == P0), In(game, ox), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData("yes", "yes", "Battlefield,Hand,Hand,Hand")]
    [InlineData("no", "yes", "Hand,Hand,Hand,Battlefield")]
    [InlineData("no", "no", "Hand,Hand,Hand,Hand")]
    public void Kellan_the_Kid_follows_a_spell_from_elsewhere_with_a_permanent_or_a_land(string cast, string land, string zones)
    {
        var game = Start();
        var it = Play(game, "Kellan, the Kid", "{G}{W}{U}");
        Assert.Equal("Flying,Lifelink", All(game, it, "Flying", "Lifelink"));
        ObjectId[] held = [Held(game, Body("Small", cost: "{G}")), Held(game, Body("Big", cost: "{1}{G}")), Held(game, Trick()), Held(game, "Forest")];
        Spell(game, "{1}");
        Assert.Equal("Hand,Hand,Hand,Hand", Zones(game, held));
        Of(game).Says = (_, x) => x is YesNo asked ? new DecisionResponse(Yes: (asked.Prompt.Contains("land card") && !asked.Prompt.Contains("permanent") ? land : cast) == "yes") : null;
        var far = Grave(game, "Faithless Looting");
        As(game, far, "{2}{R}", "with flashback", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        while (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal(zones, Zones(game, held));
    }

    [Theory]
    [InlineData("Ally", "Graveyard", true)]
    [InlineData("no", "Battlefield", false)]
    public void Reno_and_Rude_let_you_play_the_exiled_card_this_turn_with_any_mana_for_a_sacrifice(string pay, string zone, bool can)
    {
        var game = Start(new Do("Ally", yes: pay != "no"));
        var ally = Stone(game, name: "Ally");
        var card = Top(game, Body("Cow", cost: "{1}{W}"), P1);
        var it = Play(game, "Reno and Rude", "{1}{B}");
        Assert.True(Has(game, it, "Menace"));
        Fight(game, [it]);
        Assert.Equal((zone, Zone.Exile, 18), (Zones(game, ally), In(game, card), Life(game, P1)));
        Go(game, Step.Main2);
        Assert.Equal((can, false), (For(game, card, "{U}{B}"), For(game, card, "{W}")));
        if (!can) return;
        Turn(game, P0);
        Assert.False(For(game, card, "{1}{W}"));
    }

    [Theory]
    [InlineData("Ally", "yes", 5, "Graveyard,Battlefield")]
    [InlineData("Ally", "no", 3, "Battlefield,Battlefield")]
    [InlineData("Crovax the Cursed", "yes", -1, "Battlefield,Graveyard")]
    public void Crovax_the_Cursed_feeds_on_a_creature_each_upkeep_or_shrinks(string food, string yes, int counters, string zones)
    {
        var game = Start(new Do(food, yes: yes == "yes"));
        var (ally, foe) = (Mine(game, name: "Ally"), Foe(game));
        var it = Play(game, "Crovax the Cursed", "{2}{B}{B}");
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(4, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, ally, it), In(game, foe)));
        if (counters < 0) return;
        Assert.Equal((counters, $"{counters}/{counters}"), (Counters(game, it), PT(game, it)));
        Assert.False(Has(game, it, "Flying"));
        Pay(game, it, "{B}", "flying");
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(5, 3, "15:20", 2)]
    [InlineData(3, 5, "20:15", 0)]
    [InlineData(4, 4, "16:16", 2)]
    [InlineData(0, 0, "20:20", 2)]
    public void Menacing_Ogre_hurts_who_chose_the_highest_number_and_grows_if_that_is_you(int mine, int theirs, string lives, int counters)
    {
        var game = Start(new Do(number: mine), new Do(number: theirs));
        var it = Play(game, "Menacing Ogre", "{3}{R}{R}");
        Assert.Equal((lives, counters, "Haste,Trample"), (Lives(game), Counters(game, it), All(game, it, "Haste", "Trample")));
        Assert.True(Of(game, P1).Asked.OfType<ChooseNumber>().Single() is { Min: 0, Max: >= 20 });
    }

    [Theory]
    [InlineData(0, "Charm|Queen", "Charm,Queen", 0)]
    [InlineData(0, "Queen", "Queen", 0)]
    [InlineData(0, "", "", 1)]
    [InlineData(1, "Charm|Queen|Third", "Charm,Queen,Third", 0)]
    public void Nashi_Searcher_in_the_Dark_mills_for_the_damage_and_takes_legends_and_enchantments_or_grows(int more, string aims, string taken, int counters)
    {
        var game = Start();
        foreach (var card in new[] { Thing("Third", "{1}", "Enchantment"), Legend("Queen", "{2}"), Thing("Charm", "{1}", "Enchantment") }) Top(game, card);
        Say(game, "", aims);
        var it = Play(game, "Nashi, Searcher in the Dark", "{U}{B}");
        Assert.True(Has(game, it, "Menace"));
        Count(game, it, "+1/+1", more);
        Fight(game, [it]);
        Assert.Equal((taken, counters + more, more == 0 ? "Third" : "Forest", 2 + more), (HandOf(game), Counters(game, it), Topmost(game), Hand(game) + GraveOf(game).Split(',', StringSplitOptions.RemoveEmptyEntries).Length));
    }

    [Fact]
    public void Nashi_Searcher_in_the_Dark_may_take_neither_a_plain_creature_nor_a_land_and_then_grows()
    {
        var game = Start();
        Deck(game, "Ox:2 Forest");
        var it = Put(game, "Nashi, Searcher in the Dark");
        Fight(game, [it]);
        Assert.Equal(("", "Forest,Ox", 1), (HandOf(game), GraveOf(game), Counters(game, it)));
    }

    [Theory]
    [InlineData(2, true, 1, 0)]
    [InlineData(3, true, 1, 1)]
    [InlineData(1, true, 0, 1)]
    [InlineData(2, false, 0, 2)]
    public void Aegis_Sculptor_grows_for_two_cards_exiled_from_your_graveyard(int cards, bool yes, int counters, int left)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < cards; i++) Grave(game, Trick());
        Grave(game, Trick(name: "Theirs"), P1);
        var it = Play(game, "Aegis Sculptor", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((counters, left, "Theirs"), (Counters(game, it), game.P0().Graveyard.Count, GraveOf(game, P1)));
        Of(game, P1).Picks["target"] = "Aegis Sculptor";
        Turn(game, P1);
        Put(game, "Mountain", P1);
        var bolt = Held(game, "Lightning Bolt", P1);
        As(game, bolt, "{R}", by: P1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
    }

    static CardDefinition Snow(CardDefinition card) => card with { Supertypes = ["Snow"] };

    [Theory]
    [InlineData("{G}", 1)]
    [InlineData("{W}", 1)]
    [InlineData("{U}", 1)]
    [InlineData("{R}", 0)]
    public void Isu_the_Abominable_grows_for_green_white_or_blue_as_another_snow_permanent_of_yours_enters(string mana, int counters)
    {
        var game = Start();
        var it = Play(game, "Isu the Abominable", "{3}{U}{U}");
        Assert.Equal((0, "5/5"), (Counters(game, it), PT(game, it)));
        Pool(game, mana);
        Come(game, Body("Ox"));
        Come(game, Snow(Body("Theirs")), P1);
        Assert.Equal((0, 1), (Counters(game, it), game.P0().Pool.Total));
        Come(game, Snow(Body("Yeti")));
        Assert.Equal((counters, 1 - counters), (Counters(game, it), game.P0().Pool.Total));
    }

    [Fact]
    public void Isu_the_Abominable_plays_snow_cards_from_the_top_of_your_library()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Isu the Abominable");
        var ox = Top(game, Body("Ox"));
        Assert.False(For(game, ox, "{1}{G}"));
        var yeti = Top(game, Snow(Body("Yeti")));
        Assert.Equal((false, true), (For(game, yeti, "{G}"), For(game, yeti, "{1}{G}")));
        As(game, yeti, "{1}{G}");
        var plain = Top(game, "Island");
        Assert.False(CanCast(game, plain));
        Settle(game);
        Assert.Equal((true, false), (game.State.Object(plain).IsKnownTo(P0), game.State.Object(plain).IsKnownTo(P1)));
        var land = Top(game, "Snow-Covered Island");
        Assert.True(CanCast(game, land));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Assert.Equal("Battlefield,Battlefield,Library", Zones(game, yeti, land, plain));
    }

    [Fact]
    public void Immard_the_Stormcleaver_puts_a_charge_counter_on_or_removes_one_for_a_mode()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9);
        Say(game, "", "put");
        var it = Play(game, "Immard, the Stormcleaver", "{1}{U}{R}{W}");
        Assert.Equal((1, 0), (Counters(game, it, "charge"), Damage(game, foe)));
        Count(game, it, "charge", 1);
        string mode = "4 damage";
        Of(game).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(Math.Max(one.Options.FindIndex(y => y.Contains("remove", StringComparison.OrdinalIgnoreCase)), one.Options.FindIndex(y => y.Contains(mode, StringComparison.OrdinalIgnoreCase)))) : null;
        Of(game).Picks.Clear();
        Declare(game, it);
        Assert.Equal((1, 4, ""), (Counters(game, it, "charge"), Damage(game, foe), All(game, it, "Lifelink", "Indestructible")));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        mode = "lifelink";
        Declare(game, it);
        Assert.Equal((0, 4, "Lifelink,Indestructible"), (Counters(game, it, "charge"), Damage(game, foe) + 4 * (Damage(game, foe) == 0 ? 1 : 0), All(game, it, "Lifelink", "Indestructible")));
        Turn(game, P0, Step.Untap);
        Assert.Equal("", All(game, it, "Lifelink", "Indestructible"));
        Of(game).Says = null;
        Say(game, "", "remove");
        Declare(game, it);
        Assert.Equal("", All(game, it, "Lifelink", "Indestructible"));
    }

    [Theory]
    [InlineData("Foe", "Battlefield", false)]
    [InlineData("", "Graveyard", true)]
    public void Gilded_Drake_changes_places_with_a_creature_of_the_opponent_or_is_sacrificed(string aim, string zone, bool theirs)
    {
        var game = Start();
        Say(game, "target", aim);
        var (foe, mine) = (Foe(game, 5, 5), Mine(game));
        var it = Play(game, "Gilded Drake", "{1}{U}");
        Assert.Equal((zone, theirs ? P1 : P0, "Foe"), (Zones(game, it), Whose(game, foe), Offer(game, "target")));
        if (!theirs) Assert.Equal((P1, P0, "3/3 Flying"), (Whose(game, it), Whose(game, mine), Is(game, it)));
        Turn(game, P1);
        if (!theirs) Assert.Equal((P1, P0), (Whose(game, it), Whose(game, foe)));
    }

    [Fact]
    public void Gilded_Drake_is_sacrificed_when_its_target_has_gone()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Gilded Drake", "{1}{U}", settle: false);
        ResolveTop(game);
        Before(game, () => game.MoveToZone(foe, Zone.Graveyard));
        Assert.Equal("Graveyard", Zones(game, it));
    }

    [Theory]
    [InlineData("Dead|Gone", true, false, 22, 20)]
    [InlineData("Dead", true, false, 21, 20)]
    [InlineData("Dead|Gone", false, false, 20, 18)]
    [InlineData("Dead|Gone", true, true, 20, 20)]
    public void Rysorian_Badger_unblocked_digs_up_the_defenders_dead_for_life_instead_of_biting(string aims, bool yes, bool blocked, int life, int theirs)
    {
        var game = Start();
        Say(game, "You may", yes ? "yes" : "no");
        Say(game, "target", aims);
        ObjectId[] dead = [Grave(game, Body("Dead"), P1), Grave(game, Body("Gone"), P1), Grave(game, Body("Third"), P1), Grave(game, Trick(), P1)];
        Grave(game, Body("Ours"));
        var foe = Foe(game, 0, 4);
        var it = Play(game, "Rysorian Badger", "{2}{G}");
        Declare(game, it);
        Blocks(game, blocked ? [(foe, it)] : []);
        Strike(game);
        Assert.Equal((life, theirs, life - 20), (Life(game), Life(game, P1), dead.Count(x => In(game, x) == Zone.Exile)));
        if (!blocked) Assert.Equal("Dead,Gone,Third", Offer(game, "target"));
        if (!yes || blocked) return;
        Turn(game, P0, Step.Untap);
        Say(game, "target", "");
        Say(game, "You may", "no");
        Fight(game, [it]);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Spellweaver_Volute_casts_a_copy_of_its_instant_and_moves_on_to_another()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var (bolt, shock) = (Grave(game, "Lightning Bolt"), Grave(game, "Shock", P1));
        var it = Held(game, "Spellweaver Volute");
        Assert.False(For(game, it, "{4}{U}"));
        As(game, it, "{3}{U}{U}");
        Assert.Equal((bolt, Zone.Battlefield), (game.State.Object(it).AttachedTo.Value, In(game, it)));
        Spell(game, "{1}");
        Assert.Equal("20:20", Lives(game));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(("20:17", "Exile,Battlefield,Graveyard", shock), (Lives(game), Zones(game, bolt, it, shock), game.State.Object(it).AttachedTo.Value));
        Turn(game, P1);
        Spell(game, "{1}", "Sorcery", P1);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P0);
        foreach (var x in game.P0().Graveyard.ToList()) game.MoveToZone(x, Zone.Exile);
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(("20:15", "Exile,Graveyard,Exile"), (Lives(game), Zones(game, bolt, it, shock)));
    }

    [Fact]
    public void Spellweaver_Volute_stays_where_it_is_if_you_do_not_cast_the_copy()
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: false));
        var bolt = Grave(game, "Lightning Bolt");
        Grave(game, "Shock");
        var it = As(game, "Spellweaver Volute", "{3}{U}{U}");
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(("20:20", bolt, "Lightning Bolt,Shock,Trick"), (Lives(game), game.State.Object(it).AttachedTo.Value, GraveOf(game)));
    }

    [Theory]
    [InlineData("Lightning Bolt", "P1", "{R}", "Battlefield")]
    [InlineData("Lightning Bolt", "P1", "", "Graveyard")]
    [InlineData("Lightning Bolt", "Foe", "{R}", "Graveyard")]
    [InlineData("Lava Spike", "P1", "{R}", "Battlefield")]
    public void Bloodfeather_Phoenix_rises_when_your_spell_burns_the_opponent(string spell, string aim, string mana, string zone)
    {
        var game = Start(new Do(aim));
        Foe(game, 1, 9);
        var it = Play(game, "Bloodfeather Phoenix", "{1}{R}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Turn(game, P1);
        var foe = Foe(game, name: "Raider");
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Strike(game);
        Turn(game, P0);
        Dies(game, it);
        Hit(game, foe, P1, 1, combat: false);
        Pool(game, "{R}" + mana);
        var bolt = Held(game, spell);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(zone, Zones(game, it));
        if (zone == "Battlefield") Assert.True(Has(game, it, "Haste"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Haste"));
    }

    [Theory]
    [InlineData(true, "Forest", "Ox,Rune")]
    [InlineData(false, "", "")]
    public void Avenging_Druid_finds_a_land_when_it_hurts_the_opponent(bool yes, string land, string grave)
    {
        var game = Start(new Do(yes: yes));
        Deck(game, "Ox:2 Rune:1:Instant Forest Cow:2");
        var (it, foe) = (Play(game, "Avenging Druid", "{2}{G}"), Foe(game));
        Hit(game, it, foe, 1);
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal("Ox", Topmost(game));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal((land, grave, yes ? "Cow" : "Ox"), (string.Join(",", Board(game).Split(',').Where(x => x == "Forest")), GraveOf(game), Topmost(game)));
        if (yes) Assert.False(Tapped(game, Id(game, "Forest")));
        if (!yes) return;
        Deck(game, "Island");
        Fight(game, [it]);
        Assert.Equal((1, 18), (On(game, "Island"), Life(game, P1)));
    }

    [Theory]
    [InlineData("{2}{R}", "Red", 12)]
    [InlineData("{2}{R}", "Green", 13)]
    [InlineData("{2}{R}", "Black", 14)]
    [InlineData("{2}{G}", "Red", 14)]
    public void Darigaaz_the_Igniter_burns_for_the_cards_of_a_color_in_the_opponents_hand(string mana, string color, int life)
    {
        var game = Start();
        foreach (var cost in new[] { "{R}", "{1}{R}{G}" }) Held(game, Body("Theirs", cost: cost), P1);
        Held(game, "Mountain", P1);
        Held(game, Body("Ours", cost: "{R}"));
        var it = Play(game, "Darigaaz, the Igniter", "{3}{B}{R}{G}");
        Assert.Equal("6/6 Flying", Is(game, it));
        Say(game, "color", color);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Combat(game, Step.DeclareBlockers, []);
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        Pool(game, mana);
        Hit(game, it, P1, 6);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(3, "20:17", "Graveyard", false)]
    [InlineData(0, "13:20", "", true)]
    public void Xathrid_Demon_eats_another_creature_and_their_life_or_taps_and_takes_yours(int power, string lives, string zone, bool tapped)
    {
        var game = Start(new Do(yes: false));
        Foe(game);
        var it = Play(game, "Xathrid Demon", "{3}{B}{B}{B}");
        Assert.Equal("7/7 Flying,Trample", Is(game, it));
        var food = power > 0 ? Mine(game, power, 1) : (ObjectId?)null;
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, zone, tapped, Zone.Battlefield), (Lives(game), food is { } eaten ? Zones(game, eaten) : "", Tapped(game, it), In(game, it)));
    }

    [Fact]
    public void Gogo_Mysterious_Mime_becomes_another_creature_of_yours_and_both_run_at_the_opponent()
    {
        var game = Start(new Do("Serra Angel"));
        var it = Play(game, "Gogo, Mysterious Mime", "{3}{R}");
        var (angel, foe) = (Put(game, "Serra Angel"), Put(game, "Serra Angel", P1));
        Begin(game, Step.BeginCombat);
        Assert.Equal(("6/4 White Creature Angel", "6/4 White Creature Angel", "4/4"), (Looks(game, it), Looks(game, angel), PT(game, foe)));
        Assert.Equal(("Gogo, Mysterious Mime", "Serra Angel"), (Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name, Offer(game, "target")));
        Assert.Equal(("Flying,Haste,Vigilance", "Flying,Haste,Vigilance"), (All(game, it, "Flying", "Haste", "Vigilance"), All(game, angel, "Flying", "Haste", "Vigilance")));
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal("Gogo, Mysterious Mime,Serra Angel", Attacking(game));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Assert.Equal(("2/2 Red Creature Wizard", "4/4", false), (Looks(game, it), PT(game, angel), Has(game, angel, "Haste")));
    }

    [Fact]
    public void Gogo_Mysterious_Mime_may_stay_itself_and_then_nothing_happens()
    {
        var game = Start(new Do("Mine", yes: false));
        var it = Put(game, "Gogo, Mysterious Mime");
        var mine = Mine(game);
        Begin(game, Step.BeginCombat);
        Assert.Equal("2/2; 2/2", Is(game, it, mine));
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal("", Attacking(game));
    }

    [Theory]
    [InlineData(true, false, 4, 20)]
    [InlineData(false, false, 0, 18)]
    [InlineData(true, true, 0, 20)]
    public void Farrels_Mantle_lets_an_unblocked_attacker_strike_another_creature_instead(bool yes, bool blocked, int damage, int life)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var (mine, foe, wall) = (Mine(game), Foe(game, 0, 9), Foe(game, 0, 9, "Wall"));
        var it = Play(game, "Farrel's Mantle", "{2}{W}");
        Assert.Equal(mine, game.State.Object(it).AttachedTo.Value);
        Declare(game, mine);
        Blocks(game, blocked ? [(wall, mine)] : []);
        Assert.Equal(damage, Damage(game, foe));
        if (!blocked) Assert.Equal("Foe,Wall", Offer(game, "target"));
        Strike(game);
        Assert.Equal((life, 0), (Life(game, P1), Damage(game, mine)));
    }

    [Fact]
    public void Farrels_Mantle_on_their_creature_asks_them()
    {
        var game = Start(new Do("Foe|Mine", yes: false), new Do("Mine"));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game));
        Play(game, "Farrel's Mantle", "{2}{W}");
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((4, 20), (Damage(game, mine), Life(game)));
    }

    [Theory]
    [InlineData(true, 2, "U", 1)]
    [InlineData(true, 0, "T", 0)]
    [InlineData(false, 2, "T", 2)]
    public void Apathy_holds_a_creature_down_unless_its_controller_discards_at_random(bool yes, int cards, string turned, int left)
    {
        var game = Start(new Do("Foe"), new Do(yes: yes));
        var foe = Foe(game);
        for (var i = 0; i < cards; i++) Junk(game, P1);
        Junk(game);
        Play(game, "Apathy", "{U}");
        Tire(game, foe);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(("T", cards, 1), (Turned(game, foe), Hand(game, P1), Hand(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("T", Turned(game, foe));
        Go(game, Step.Upkeep);
        Assert.Equal((turned, left, 1), (Turned(game, foe), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Rune", 1, "Spear", "Hand")]
    [InlineData("Forest", 0, "Spear", "Hand")]
    [InlineData("Rune", 1, "", "Graveyard")]
    public void Obscura_Interceptor_connives_and_then_returns_a_spell(string discard, int counters, string aim, string zone)
    {
        var game = Start(new Do(discard));
        Say(game, "target", aim);
        Deck(game, discard == "Forest" ? "Forest" : "Rune:1:Instant");
        Junk(game, name: "Kept");
        var spear = As(game, Trick("{1}", "Instant", "Spear"), "{1}", by: P1, settle: false);
        var it = Play(game, "Obscura Interceptor", "{1}{W}{U}{B}");
        Assert.Equal((zone, counters, discard, "Kept"), (Zones(game, spear), Counters(game, it), GraveOf(game), HandOf(game)));
        Assert.Equal("Lifelink,Flash", All(game, it, "Lifelink", "Flash"));
    }

    [Theory]
    [InlineData("Ant:1 Bee:2 Cow:3 Dog:4 Elk:5", 1)]
    [InlineData("Ant:1 Bee:2 Ant:3 Dog:4 Elk:5 Fox:1 Gnu:1 Hen:1 Ibis:1", 2)]
    [InlineData("Ant:1 Bee:2 Ant:3 Dog:4 Elk:5 Fox:1 Elk:1 Hen:1 Ant:1 Bee:2 Cow:3 Dog:4 Elk:1", 3)]
    public void Scalpelexis_exiles_by_fours_as_long_as_two_share_a_name(string top, int times)
    {
        var game = Start();
        Only(game, top + " Yak:1 Yew:2", P1);
        var (mine, theirs) = (Library(game), Library(game, P1));
        var it = Play(game, "Scalpelexis", "{4}{U}");
        Fight(game, [it]);
        Assert.Equal((4 * times, theirs - 4 * times, mine, "1/5 Flying"), (game.P1().Exile.Count, Library(game, P1), Library(game), Is(game, it)));
    }

    [Theory]
    [InlineData("Dead", "Ox", "Ant,Cow", "Elk")]
    [InlineData("", "", "", "Ant")]
    public void Corpse_Appraiser_looks_at_three_cards_if_it_exiled_a_creature_card(string aim, string hand, string grave, string top)
    {
        var game = Start(new Do("Ox"));
        Say(game, "target", aim);
        Deck(game, "Ant:1 Ox:2 Cow:3 Elk:4");
        var dead = Grave(game, Body("Dead"), P1);
        Grave(game, "Forest", P1);
        var it = Play(game, "Corpse Appraiser", "{U}{B}{R}");
        Assert.Equal((aim == "" ? Zone.Graveyard : Zone.Exile, hand, grave, top, "3/3"), (In(game, dead), HandOf(game), GraveOf(game), Topmost(game), PT(game, it)));
        Assert.Equal("Dead", Offer(game, "target"));
    }

    [Theory]
    [InlineData("Forest", "Forest", 20)]
    [InlineData("Dusty Burg", "Dusty Burg", 22)]
    [InlineData("", "", 20)]
    public void Town_Greeter_takes_a_milled_land_and_is_glad_of_a_town(string aim, string hand, int life)
    {
        var game = Start();
        Say(game, "You may", aim == "" ? "no" : "yes");
        Say(game, "", aim);
        Deck(game, "Ox:1 Forest");
        Top(game, Cards.Basic("Forest") with { Name = "Dusty Burg", Subtypes = ["Town"], Supertypes = [] });
        Top(game, Trick(name: "Rune"));
        Play(game, "Town Greeter", "{1}{G}");
        Assert.Equal((hand, life, aim == "" ? 4 : 3), (HandOf(game), Life(game), game.P0().Graveyard.Count));
        Assert.Equal(aim == "" ? null : "Dusty Burg,Forest", Offer(game));
    }

    [Fact]
    public void Emrakul_the_Promised_End_is_cheaper_for_card_types_and_takes_over_the_opponents_next_turn()
    {
        var game = Start(new Do("P1"));
        foreach (var card in new[] { Golem(), Trick("{1}", "Instant"), Trick(), Body("Ox"), Cards.Basic("Forest") }) Grave(game, card);
        Grave(game, Thing("Theirs", "{1}", "Enchantment"), P1);
        var it = Held(game, "Emrakul, the Promised End");
        Assert.False(For(game, it, "{7}"));
        As(game, it, "{8}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        Settle(game);
        Assert.Equal("13/13 Flying,Trample", string.Join(" ", PT(game, it), All(game, it, "Flying", "Trample")));
        Dies(game, it);
        var (one, two) = (Foe(game), Foe(game, name: "Two"));
        (Of(game, P0).Rest.Attacking, Of(game, P1).Rest.Attacking) = ([one], [two]);
        game.PlayTurn(P1);
        Assert.Equal((true, false, 18), (Tapped(game, one), Tapped(game, two), Life(game)));
        Assert.Equal([P1], game.ExtraTurns);
        game.PlayTurn(game.ExtraTurns.Pop());
        Assert.Equal((false, true, 16, 0), (Tapped(game, one), Tapped(game, two), Life(game), game.ExtraTurns.Count));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Mine", 2, 1)]
    [InlineData("Lightning Bolt", "Foe", 1, 1)]
    [InlineData("Lightning Bolt", "P1", 1, 1)]
    public void Frontline_Heroism_copies_a_spell_aimed_at_one_creature_of_yours_onto_a_new_soldier(string spell, string aim, int soldiers, int left)
    {
        var game = Start(new Do(aim));
        var (mine, foe) = (Mine(game, 1, 9), Foe(game, 1, 9));
        Play(game, "Frontline Heroism", "{2}{R}");
        Assert.Equal(("1/1 Red Creature Soldier", true), (Made(game), Has(game, Tokens(game)[0].Id, "Haste")));
        Cast(game, spell);
        Assert.Equal((soldiers, left), (game.Log.OfType<ObjectCreated>().Count(x => x.Object.IsToken && x.Object.Card.Name == "Soldier"), Tokens(game).Count));
        Assert.Equal((aim == "Mine" ? 3 : 0, aim == "Foe" ? 3 : 0), (Damage(game, mine), Damage(game, foe)));
    }

    [Fact]
    public void Frontline_Heroism_strengthens_the_soldier_with_the_copy_and_ignores_what_has_two_targets_or_none()
    {
        var game = Start(new Do("Mine|Also"));
        var mine = Mine(game);
        Put(game, "Frontline Heroism");
        Settle(game);
        Cast(game, "Giant Growth");
        Assert.Equal(("5/5", "1/1 Red Creature Soldier, 4/4 Red Creature Soldier", true), (PT(game, mine), Made(game), Tokens(game).All(x => Has(game, x.Id, "Haste"))));
        Mine(game, name: "Also");
        Spell(game, "{1}");
        Cast(game, "Hearts on Fire");
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        Of(game, P1).Picks["target"] = "Mine";
        Cast(game, "Giant Growth", P1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Arcane_Bombardment_exiles_a_spell_a_turn_and_casts_copies_of_all_of_them()
    {
        var game = Start(new Do("P1"));
        Play(game, "Arcane Bombardment", "{4}{R}{R}");
        var bolt = Grave(game, "Lightning Bolt");
        Grave(game, Body("Ox"));
        As(game, Body("Cow"), "{1}{G}");
        Assert.Equal("20:20", Lives(game));
        var first = Spell(game, "{1}");
        Assert.Equal(("20:17", "Exile,Graveyard"), (Lives(game), Zones(game, bolt, first)));
        Spell(game, "{1}");
        Assert.Equal("20:17", Lives(game));
        game.Emit(new ZoneMoved(first, Zone.Graveyard, Zone.Exile, P0));
        foreach (var x in game.P0().Graveyard.Where(x => game.State.Object(x).Card.Name == "Trick").ToList()) game.MoveToZone(x, Zone.Exile);
        var shock = Grave(game, "Shock");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(("20:17", Zone.Graveyard), (Lives(game), In(game, shock)));
        Spell(game, "{1}");
        Assert.Equal(("20:12", "Exile,Exile"), (Lives(game), Zones(game, bolt, shock)));
    }

    [Fact]
    public void Chira_All_In_grows_for_every_kind_of_chance_and_makes_tapped_treasures()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Chira, All In", "{3}{R}");
        string State() => $"{Counters(game, it)}{Turned(game, [.. Tokens(game).Select(x => x.Id)])}";
        Junk(game);
        game.Discard(P0, game.P0().Hand[0]);
        Settle(game);
        Assert.Equal("0", State());
        for (var i = 0; i < 3; i++) Junk(game);
        Cast(game, "Goblin Lore");
        Assert.Equal("1T", State());
        Cast(game, "Stitch in Time");
        Assert.Equal("2TT", State());
        Roll(game, 3, 20);
        Cast(game, "Contact Other Plane");
        Assert.Equal("3TTT", State());
        Assert.Equal("Colorless Artifact Treasure", Made(game).Split(", ")[0]);
        Turn(game, P1);
        Cast(game, "Stitch in Time", P1);
        Assert.Equal("3TTT", State());
    }

    [Fact]
    public void Firion_Wild_Rose_Warrior_forges_a_cheaper_copy_of_each_equipment_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Firion, Wild Rose Warrior", "{2}{R}");
        Assert.False(Has(game, mine, "Haste"));
        Put(game, "Bonesplitter", P1);
        Settle(game);
        Assert.Empty(Tokens(game));
        var it = Play(game, "Vulshok Morningstar", "{2}");
        var token = Tokens(game).Single();
        Assert.Equal(("Vulshok Morningstar", false, true), (token.Card.Name, Offered(game, it, "{1}", "equip"), Offered(game, it, "{2}", "equip")));
        Pay(game, token.Id, "", "equip");
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Haste")));
        Pay(game, it, "{2}", "equip");
        Assert.Equal("6/6", PT(game, mine));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("4/4", "", "Graveyard"), (PT(game, mine), Made(game), token.Id == it ? "" : game.Log.OfType<ZoneMoved>().Last(x => x.Object == token.Id).To.ToString()));
    }

    [Fact]
    public void Alien_Invasion_lands_a_stronger_alien_each_turn()
    {
        var game = Start();
        var it = Play(game, "Alien Invasion", "{1}{R}{R}{G}");
        Begin(game, Step.BeginCombat);
        Assert.Equal(("1/1 Red Creature Alien", 1), (Made(game), Counters(game, it, "invasion")));
        var first = Tokens(game)[0].Id;
        Assert.True(Has(game, first, "Haste"));
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal("Alien", Attacking(game));
        game.Emit(new CombatEnded());
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(1, Counters(game, it, "invasion"));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("1/1 Red Creature Alien, 2/2 Red Creature Alien", 2), (Made(game), Counters(game, it, "invasion")));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("1/1 Red Creature Alien, 2/2 Red Creature Alien, 3/3 Red Creature Alien", 3, 1), (Made(game), Counters(game, it, "invasion"), Counters(game, Tokens(game).Single(x => PT(game, x.Id) == "2/2").Id)));
    }

    [Fact]
    public void Gemini_Engine_attacks_beside_a_twin_of_its_size_until_the_end_of_combat()
    {
        var game = Start(new Do("Gemini Engine"));
        var it = Play(game, "Gemini Engine", "{6}");
        Count(game, it, "+1/+1", 1);
        Assert.Equal("Gemini Engine,Twin", Declare(game, it));
        var twin = Tokens(game).Single().Id;
        Assert.Equal(("4/5 Colorless Artifact Creature Construct", false, true), (Looks(game, twin), Tapped(game, twin), Tapped(game, it)));
        Cast(game, "Giant Growth");
        Assert.Equal(("7/8", "4/5"), (PT(game, it), PT(game, twin)));
        Blocks(game);
        Go(game, Step.CombatDamage);
        Assert.Equal((9, 1), (Life(game, P1), Tokens(game).Count));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
        Assert.Equal(Zone.Graveyard, game.Log.OfType<ZoneMoved>().Last(x => x.Object == twin).To);
    }

    [Fact]
    public void Old_Hob_Alleycat_Blues_raises_a_mutant_for_a_turn_and_can_save_it_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Old Hob, Alleycat Blues", "{4}{R}");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("", Made(game));
        Turn(game, P0, Step.BeginCombat);
        var first = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Red Creature Mutant", true, false), (Made(game), Has(game, first, "Haste"), Offered(game, it, "{1}{W}")));
        Combat(game, Step.DeclareAttackers, [first]);
        Pay(game, it, "{1}{W}", "indestructible");
        game.Emit(new CombatEnded());
        Go(game, Step.End);
        Assert.Equal("2/2 Red Creature Mutant", Made(game));
        Turn(game, P1, Step.End);
        Assert.Equal((1, false), (Tokens(game).Count, Has(game, first, "Haste")));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(2, Tokens(game).Count);
        Go(game, Step.End);
        Assert.Equal(first, Tokens(game).Single().Id);
    }

    [Fact]
    public void Primo_the_Unbounded_enters_with_twice_x_and_makes_a_fractal_of_the_damage_of_base_zero_creatures()
    {
        var game = Start();
        var it = As(game, "Primo, the Unbounded", "{2}{G}{G}{U}");
        Assert.Equal((4, "4/4 Trample"), (Counters(game, it), Is(game, it)));
        var (small, bear) = (Mine(game, 0, 1, "Small"), Mine(game, name: "Bear"));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [bear]);
        Assert.Equal("", Made(game));
        Count(game, small, "+1/+1", 1);
        Go(game, Step.Main2);
        Count(game, it, "charge", 1);
        Fight(game, [it, small]);
        Assert.Equal(("5/5 Blue Green Creature Fractal", 5, 13), (Made(game), Counters(game, Tokens(game)[0].Id), Life(game, P1)));
    }

    [Fact]
    public void Primo_the_Unbounded_heeds_base_power_and_not_what_a_creature_was_made()
    {
        var game = Start(new Do("Bear"));
        Put(game, "Primo, the Unbounded");
        var bear = Mine(game, name: "Bear");
        Count(game, bear, "-1/-1", 1);
        Fight(game, [bear]);
        Assert.Equal(("", 19), (Made(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("profit", "security", 2, 1)]
    [InlineData("security", "security", 0, 2)]
    [InlineData("profit", "profit", 4, 0)]
    public void Emissary_Green_has_both_players_vote_for_treasures_or_counters(string mine, string theirs, int treasures, int counters)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var (ally, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Emissary Green", "{4}{G}");
        Declare(game, it);
        Assert.Equal((treasures, $"{counters},{counters},0"), (On(game, "Treasure"), Counted(game, "+1/+1", it, ally, foe)));
        Assert.Equal((treasures, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Low|Thin|Grown", "Thin,Low,Grown", 3)]
    [InlineData("Low", "Low", 1)]
    [InlineData("", "", 0)]
    public void Angelic_Aberration_turns_creatures_of_base_power_or_toughness_1_into_angels(string aims, string gone, int angels)
    {
        var game = Start();
        Mine(game, 1, 5, "Low");
        Mine(game, 5, 1, "Thin");
        Count(game, Mine(game, 0, 1, "Grown"), "+1/+1", 3);
        Count(game, Mine(game, 2, 2, "Shrunk"), "-1/-1", 1);
        Mine(game, name: "Bear");
        Foe(game, 1, 1);
        Say(game, "", aims);
        var it = Play(game, "Angelic Aberration", "{5}{W}");
        Assert.Equal(("Grown,Low,Thin", string.Join(",", gone.Split(',').Order())), (Offer(game), GraveOf(game)));
        Assert.Equal(("4/4 Colorless Creature Angel Eldrazi", "Flying,Vigilance"), (Looks(game, it), All(game, it, "Flying", "Vigilance")));
        Assert.Equal((angels, string.Join(", ", Enumerable.Repeat("4/4 Colorless Creature Angel Eldrazi", angels))), (Tokens(game).Count, Made(game)));
        Assert.All(Tokens(game), x => Assert.Equal("Flying,Vigilance", All(game, x.Id, "Flying", "Vigilance")));
    }

    [Fact]
    public void Angels_Trumpet_taps_the_idle_creatures_of_the_player_whose_turn_ends_and_hurts_for_each()
    {
        var game = Start();
        Play(game, "Angel's Trumpet", "{3}");
        ObjectId[] mine = [Mine(game), Mine(game, name: "Idle"), Mine(game, name: "Lazy"), Mine(game, name: "Tired")];
        var foe = Foe(game);
        Tire(game, mine[3]);
        Assert.True(Has(game, foe, "Vigilance"));
        Fight(game, [mine[0]]);
        Assert.Equal("UUUT", Turned(game, mine));
        Begin(game, Step.End);
        Assert.Equal(("UTTT", "U", "18:18"), (Turned(game, mine), Turned(game, foe), Lives(game)));
        Turn(game, P1, Step.End);
        Assert.Equal(("T", "18:17"), (Turned(game, foe), Lives(game)));
    }

    [Fact]
    public void Silver_Surfer_Cosmic_Voyager_takes_permanents_along_until_the_end_step_and_lands_return_tapped()
    {
        var game = Start();
        var (mine, land, stone, stolen) = (Mine(game), Put(game, "Forest"), Stone(game), Foe(game, name: "Stolen"));
        game.Emit(new ControlChanged(stolen, P0));
        Tire(game, stone);
        Foe(game);
        Say(game, "target", "Mine|Forest|Stone|Stolen");
        Turn(game, P1);
        var it = As(game, "Silver Surfer, Cosmic Voyager", "{4}{U}{U}");
        Assert.Equal(("5/5 Flash,Flying", "Exile,Exile,Exile,Exile"), (Is(game, it), Zones(game, mine, land, stone, stolen)));
        Assert.Equal("Forest,Mine,Stolen,Stone", Offer(game, "target"));
        Begin(game, Step.End, P1);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield", "UTUU", P0, P1), (Zones(game, mine, land, stone, stolen), Turned(game, mine, land, stone, stolen), Whose(game, mine), Whose(game, stolen)));
    }

    [Fact]
    public void Meandering_Towershell_attacks_again_by_itself_on_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Meandering Towershell", "{3}{G}{G}");
        Declare(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Declare(game);
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Declare(game);
        game.Emit(new CombatEnded());
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P0);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(Zone.Exile, In(game, it));
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((Zone.Battlefield, "Meandering Towershell", true, "5/9"), (In(game, it), Attacking(game), Tapped(game, it), PT(game, it)));
        Put(game, "Island", P1);
        var foe = Foe(game);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(15, Life(game, P1));
        Turn(game, P0);
        Declare(game);
        Assert.Equal((Zone.Battlefield, ""), (In(game, it), Attacking(game)));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    public void Xira_the_Golden_Sting_lays_an_egg_that_hatches_as_the_creature_dies(bool egg, bool there, int hatched)
    {
        var game = Start(new Do("Foe"));
        var (foe, laid) = (Foe(game), Foe(game, name: "Laid"));
        Count(game, laid, "egg", 1);
        var it = Play(game, "Xira, the Golden Sting", "{1}{B}{R}{G}");
        Declare(game, it);
        Assert.Equal((1, "Flying,Haste", "Foe"), (Counters(game, foe, "egg"), All(game, it, "Flying", "Haste"), Offer(game) ?? "Foe"));
        Assert.Equal(1, Counters(game, laid, "egg"));
        if (!egg) Count(game, foe, "egg", -1);
        if (!there) Dies(game, it);
        Turn(game, P1);
        Dies(game, laid);
        Assert.Equal(0, Hand(game));
        Dies(game, foe);
        Assert.Equal((hatched, hatched == 0 ? "" : "1/1 Black Creature Insect"), (Hand(game), Made(game)));
        if (hatched == 1) Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Living_Laser_attacks_with_a_copy_for_each_card_you_discarded_this_turn(int discarded)
    {
        var game = Start();
        var it = Play(game, "Living Laser", "{4}{R}");
        game.Discard(P1, Junk(game, P1));
        for (var i = 0; i < discarded; i++) game.Discard(P0, Junk(game));
        Settle(game);
        Assert.Equal(1 + discarded, Declare(game, it).Split(',').Length);
        Assert.Equal((discarded, new string('T', discarded)), (Tokens(game).Count, Turned(game, [.. Tokens(game).Select(x => x.Id)])));
        Assert.All(Tokens(game), x => Assert.Equal(("4/4 Red Creature Elemental Villain", true), (Looks(game, x.Id), Has(game, x.Id, "Haste"))));
        Blocks(game);
        Strike(game);
        Assert.Equal(20 - 4 * (1 + discarded), Life(game, P1));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Shambling_Swarm_weakens_creatures_until_the_end_step()
    {
        var game = Start(new Do("Foe|Big", number: 1));
        var (foe, big, mine) = (Foe(game, 1, 1), Foe(game, 5, 5, "Big"), Mine(game));
        var it = Play(game, "Shambling Swarm", "{1}{B}{B}{B}");
        Count(game, big, "-1/-1", 1);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, "2/2", "2/2"), (In(game, foe), PT(game, big), PT(game, mine)));
        Begin(game, Step.End);
        Assert.Equal((1, "4/4"), (Counters(game, big, "-1/-1"), PT(game, big)));
    }

    [Theory]
    [InlineData("Mine", 1, true)]
    [InlineData("Foe", 0, true)]
    [InlineData("Lent", 0, true)]
    [InlineData("", 0, false)]
    public void Phelia_Exuberant_Shepherd_hides_a_permanent_and_grows_if_it_comes_back_to_you(string aim, int counters, bool gone)
    {
        var game = Start();
        Tire(game, Put(game, "Forest"));
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, name: "Lent")];
        game.Emit(new ControlChanged(all[2], P0));
        Say(game, "target", aim);
        var it = Play(game, "Phelia, Exuberant Shepherd", "{1}{W}");
        Assert.True(Has(game, it, "Flash"));
        Declare(game, it);
        Assert.Equal((gone ? 1 : 0, "Foe,Lent,Mine"), (all.Count(x => In(game, x) == Zone.Exile), Offer(game, "target")));
        game.Emit(new CombatEnded());
        Begin(game, Step.End);
        Assert.Equal((counters, 0, $"P0,P1,{(aim == "Lent" ? "P1" : "P0")}"), (Counters(game, it), all.Count(x => In(game, x) != Zone.Battlefield), string.Join(",", all.Select(x => "P" + Whose(game, x).Value))));
    }

    [Theory]
    [InlineData(0, false, 2)]
    [InlineData(2, true, 1)]
    [InlineData(2, false, 2)]
    public void Sabertooth_Cobra_poisons_again_at_the_next_upkeep_unless_they_pay(int lands, bool pays, int poison)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        var it = Play(game, "Sabertooth Cobra", "{2}{G}");
        Fight(game, [it]);
        Assert.Equal((1, 18), (game.P1().Poison, Life(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, game.P1().Poison);
        game.Emit(new PriorityGiven(P1));
        var offers = game.LegalActions(P1).OfType<PayBeforehand>().ToList();
        Assert.Equal(lands == 0 ? 0 : 1, offers.Count);
        if (pays) game.Take(offers[0], P1);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(poison, game.P1().Poison);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal((poison, 0), (game.P1().Poison, game.P0().Poison));
    }

    [Theory]
    [InlineData("Ox:4", 0)]
    [InlineData("Ox:3", 1)]
    [InlineData("", 1)]
    public void Hollow_Marauder_draws_if_the_opponent_discarded_nothing_dear(string held, int drawn)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < 2; i++) Grave(game, Body("Dead"));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        if (held != "") Held(game, Body("Ox", cost: $"{{{held[3..]}}}"), P1);
        var it = Play(game, "Hollow Marauder", "{4}{B}");
        Assert.Equal(("4/2 Flying", drawn, 0), (Is(game, it), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Triton_Tactics_braces_two_blockers_and_freezes_what_they_blocked()
    {
        var game = Start(new Do("Mine|Two"));
        var (mine, two, three) = (Mine(game), Mine(game, name: "Two"), Mine(game, name: "Three"));
        ObjectId[] foes = [Foe(game, 1, 9), Foe(game, 1, 9, "Second"), Foe(game, 1, 9, "Third"), Foe(game, 1, 9, "Free")];
        foreach (var x in foes) game.Emit(new Tapped(x));
        Tire(game, mine, two);
        Turn(game, P1, Step.Untap);
        Play(game, "Triton Tactics", "{U}");
        Assert.Equal(("2/5; 2/5; 2/2", "UUU"), (Is(game, mine, two, three), Turned(game, mine, two, three)));
        Declare(game, foes);
        Blocks(game, (mine, foes[0]), (two, foes[1]), (three, foes[2]));
        Go(game, Step.CombatDamage);
        foreach (var x in foes) game.Emit(new Untapped(x));
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Assert.Equal("TTUU", Turned(game, foes));
        Turn(game, P0);
        Assert.Equal("2/2; 2/2; 2/2", Is(game, mine, two, three));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TTUU", Turned(game, foes));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUUU", Turned(game, foes));
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Exile, true)]
    [InlineData(Zone.Graveyard, false)]
    public void God_Eternal_Rhonas_doubles_the_power_of_your_others_and_goes_third_from_the_top(Zone to, bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (mine, big, foe) = (Mine(game), Mine(game, 3, 3, "Big"), Foe(game));
        Count(game, big, "+1/+1", 1);
        var it = Play(game, "God-Eternal Rhonas", "{3}{G}{G}");
        Assert.Equal("4/2 Vigilance; 8/4 Vigilance; 2/2; 5/5 Deathtouch", Is(game, mine, big, foe, it));
        Turn(game, P1);
        Assert.Equal("2/2; 4/4; 2/2", Is(game, mine, big, foe));
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal((yes ? Zone.Library : to, yes ? 2 : -1), (In(game, it), game.P0().Library.IndexOf(it)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Sensational_Spider_Man_stuns_a_creature_and_draws_for_the_stun_counters_taken_off(int drawn)
    {
        var game = Start(new Do("Foe|Mine", number: drawn));
        var (foe, mine) = (Foe(game), Mine(game));
        Count(game, mine, "stun", 4);
        var it = Play(game, "Sensational Spider-Man", "{1}{W}{U}");

        Declare(game, it);
        Assert.Equal((drawn, true, 5 - drawn), (Hand(game), Tapped(game, foe), Counters(game, foe, "stun") + Counters(game, mine, "stun")));

    }

    [Fact]
    public void Coveted_Jewel_draws_three_makes_three_of_a_color_and_goes_to_who_attacks_you_unblocked()
    {
        var game = Start();
        var it = Play(game, "Coveted Jewel", "{6}");
        Assert.Equal(3, Hand(game));
        Say(game, "color", "Red");
        Say(game, "mana", "Red");
        var made = Makes(game, it);
        Assert.Equal((3, 1), (made.Length, made.Distinct().Count()));
        Assert.True(Tapped(game, it));
        var (mine, foe, other) = (Mine(game, 1, 9), Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (mine, foe));
        Strike(game);
        Assert.Equal((P0, 0), (Whose(game, it), Hand(game, P1)));
        Turn(game, P1, Step.Untap);
        Declare(game, foe, other);
        Blocks(game, (mine, foe));
        Assert.Equal((P1, 3, 3, false), (Whose(game, it), Hand(game, P1), Hand(game), Tapped(game, it)));
        Strike(game);
        Turn(game, P0);
        Assert.Equal(P1, Whose(game, it));
    }

    [Fact]
    public void Dream_Thiefs_Bandana_steals_the_top_card_face_down_to_be_played_with_any_mana()
    {
        var game = Start();
        var mine = Mine(game);
        var card = Top(game, Body("Cow", cost: "{1}{W}"), P1);
        var it = Play(game, "Dream-Thief's Bandana", "{2}");
        Pay(game, it, "{1}", "equip");
        Fight(game, [mine]);
        Assert.Equal((Zone.Exile, true), (In(game, card), game.State.Object(card).FaceDown));
        Dies(game, it);
        Turn(game, P1);
        Assert.False(For(game, card, "{1}{W}", by: P1));
        Turn(game, P0);
        Assert.Equal((false, true), (For(game, card, "{B}"), For(game, card, "{B}{B}")));
        As(game, card, "{B}{B}");
        Assert.Equal((Zone.Battlefield, P0, "2/2"), (In(game, card), Whose(game, card), PT(game, card)));
    }

    [Fact]
    public void Commander_Liara_Portyr_exiles_a_card_to_cast_for_one_less_this_turn()
    {
        var game = Start();
        Put(game, "Commander Liara Portyr", P1);
        var it = Play(game, "Commander Liara Portyr", "{3}{R}{W}");
        Assert.Equal("5/3", PT(game, it));
        var mine = Mine(game);
        var card = Top(game, Body("Ox", cost: "{2}{G}"));
        Declare(game, mine);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, false, true), (In(game, card), For(game, card, "{G}"), For(game, card, "{1}{G}")));
        Assert.False(For(game, Held(game, Body("Cow", cost: "{2}{G}")), "{1}{G}"));
        As(game, card, "{1}{G}");
        var left = Top(game, Body("Late", cost: "{1}{G}"));
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Strike(game);
        Turn(game, P0);
        Assert.Equal((Zone.Exile, false), (In(game, left), For(game, left, "{1}{G}")));
    }

    [Fact]
    public void Commander_Liara_Portyr_lets_no_land_be_played_from_exile()
    {
        var game = Start();
        Put(game, "Commander Liara Portyr");
        var land = Top(game, "Island");
        Declare(game, Mine(game));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, false), (In(game, land), CanCast(game, land)));
    }

    [Theory]
    [InlineData(true, "Hand")]
    [InlineData(false, "Library")]
    public void Yannik_Scavenging_Sentinel_calls_its_partner(bool yes, string zone)
    {
        var game = Start(new Do("P0|Nikara, Lair Scavenger", yes: yes));
        ObjectId[] cards = [Top(game, "Nikara, Lair Scavenger"), Top(game, Body("Ox"))];
        Put(game, "Yannik, Scavenging Sentinel");
        Settle(game);
        Assert.Equal($"{zone},Library", Zones(game, cards));
    }

    [Theory]
    [InlineData("Yannik, Scavenging Sentinel", 3, 0)]
    [InlineData("Yannik, Scavenging Sentinel|Other", 2, 1)]
    public void Yannik_Scavenging_Sentinel_keeps_a_creature_in_exile_and_hands_out_its_power_as_counters(string aims, int own, int others)
    {
        var game = Start(new Do("Mine", number: aims.Contains('|') ? 2 : null));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Say(game, "target", aims);
        Say(game, "counter", "2");
        Say(game, "exile", "Mine");
        var it = Play(game, "Yannik, Scavenging Sentinel", "{2}{G}{W}");
        Assert.Equal((Zone.Exile, true), (In(game, mine), Has(game, it, "Vigilance")));
        Assert.Equal($"{own},{others},0", Counted(game, "+1/+1", it, other, foe));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Counters(game, mine)));
    }

    [Theory]
    [InlineData("Foe", "Exile,Battlefield", true)]
    [InlineData("", "Battlefield,Battlefield", false)]
    public void Aerial_Extortionist_exiles_a_permanent_for_its_owner_to_cast_again_and_you_to_draw(string aim, string zones, bool gone)
    {
        var game = Start();
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Put(game, "Plains", P1);
        Say(game, "target", aim);
        var it = Play(game, "Aerial Extortionist", "{3}{W}{W}");
        Assert.Equal((zones, "4/3 Flying", "Aerial Extortionist,Foe,Other"), (Zones(game, foe, other), Is(game, it), Offer(game, "target")));
        if (!gone) return;
        Say(game, "target", "Other");
        Fight(game, [it]);
        Assert.Equal(Zone.Exile, In(game, other));
        Assert.False(For(game, foe, "{1}{G}"));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(0, Hand(game));
        As(game, foe, "{1}{G}", by: P1);
        Assert.Equal((Zone.Battlefield, P1, 1), (In(game, foe), Whose(game, foe), Hand(game)));
        Turn(game, P0);
        Turn(game, P1);
        As(game, other, "{1}{G}", by: P1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Radiant_Scrollwielder_gives_your_spells_lifelink_and_one_from_your_graveyard_back_for_a_turn()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Radiant Scrollwielder", "{2}{R}{W}");
        Cast(game, "Shock");
        Assert.Equal(("22:18", "2/4"), (Lives(game), PT(game, it)));
        var bolt = Grave(game, "Lightning Bolt");
        game.MoveToZone(game.P0().Graveyard[0], Zone.Exile);
        Grave(game, Body("Ox"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, bolt));
        Cast(game, "Shock", P1);
        Assert.Equal("20:18", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, false, true), (In(game, bolt), For(game, bolt, ""), For(game, bolt, "{R}")));
        As(game, bolt, "{R}");
        Assert.Equal(("23:15", Zone.Exile, false), (Lives(game), In(game, bolt), For(game, bolt, "{R}")));
        var spike = Grave(game, "Lava Spike");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, spike));
        Turn(game, P0);
        Assert.False(For(game, spike, "{R}"));
    }

    [Fact]
    public void Dire_Fleet_Daredevil_casts_a_spell_from_the_opponents_graveyard_with_any_mana_this_turn()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var bolt = Grave(game, "Lightning Bolt", P1);
        Grave(game, "Shock");
        Grave(game, Body("Ox"), P1);
        var it = Play(game, "Dire Fleet Daredevil", "{1}{R}");
        Assert.Equal((Zone.Exile, true, "2/1"), (In(game, bolt), Has(game, it, "FirstStrike"), PT(game, it)));
        Assert.Equal((false, true), (For(game, bolt, ""), For(game, bolt, "{G}")));
        As(game, bolt, "{G}");
        Assert.Equal(("20:17", "Lightning Bolt"), (Lives(game), ExileOf(game, P1)));
        var shock = Grave(game, "Shock", P1);
        Say(game, "target", "Shock");
        Play(game, "Dire Fleet Daredevil", "{1}{R}");
        Assert.Equal(Zone.Exile, In(game, shock));
        Turn(game, P0);
        Assert.False(For(game, shock, "{R}"));
    }

    [Theory]
    [InlineData("Mutavault|Wasteland", "yes", "Graveyard,Graveyard", 1, 1)]
    [InlineData("Wasteland", "no", "Battlefield,Graveyard", 0, 0)]
    [InlineData("", "yes", "Battlefield,Battlefield", 0, 0)]
    public void Krenkos_Buzzcrusher_wrecks_up_to_a_nonbasic_land_of_each_player_who_may_fetch_a_basic(string aims, string fetch, string zones, int mine, int theirs)
    {
        var game = Start(second: new Do(yes: fetch == "yes"));
        var (ours, other) = (Put(game, "Mutavault"), Put(game, "Wasteland", P1));
        Put(game, "Mountain", P1);
        Say(game, "", aims);
        Say(game, "search", "yes");
        var it = Held(game, "Krenko's Buzzcrusher");
        Of(game).Says = (state, x) => x is ChooseTargets pick && pick.Candidates.Any(y => y.IsObject && state.Object(y.Object.Value).Zone == Zone.Library) ? DecisionResponse.Of(pick.Candidates.Take(1)) : null;
        As(game, it, "{2}{R}{R}");
        Assert.Equal((zones, "4/4 Flying,Trample"), (Zones(game, ours, other), Is(game, it)));
        Assert.Equal((mine, theirs, 1), (On(game, "Forest"), On(game, "Plains", P1), On(game, "Mountain", P1)));
        if (mine > 0) Assert.True(Tapped(game, Id(game, "Forest")));
        if (theirs > 0) Assert.True(Tapped(game, Id(game, "Plains")));
    }

    [Theory]
    [InlineData("Foe", "T", 1)]
    [InlineData("", "U", 0)]
    public void Hapatra_the_Desert_Frost_freezes_up_to_one_creature_and_can_untap_one(string aim, string turned, int stun)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        Say(game, "target", aim);
        var it = Play(game, "Hapatra, the Desert Frost", "{3}{U}");
        Assert.Equal((turned, stun, "Foe", "4/3"), (Turned(game, foe), Counters(game, foe, "stun"), Offer(game, "target"), PT(game, it)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((turned, 0), (Turned(game, foe), Counters(game, foe, "stun")));
        Tire(game, mine);
        Say(game, "target", "Mine");
        Pay(game, it, "{2}{U}", "untap");
        Assert.Equal("U", Turned(game, mine));
    }

    [Fact]
    public void Shield_Broker_holds_a_creature_while_its_shield_lasts()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Shield Broker", "{3}{U}{U}");
        Assert.Equal((P0, 1, "3/4", "Foe,Other"), (Whose(game, foe), Counters(game, foe, "shield"), PT(game, it), Offer(game) ?? "Foe,Other"));
        Dies(game, it);
        Turn(game, P0);
        Assert.Equal((P0, P1, P0), (Whose(game, foe), Whose(game, other), Whose(game, mine)));
        Hit(game, other, foe, 5);
        Assert.Equal((Zone.Battlefield, 0, P1), (In(game, foe), Counters(game, foe, "shield"), Whose(game, foe)));
    }

    [Fact]
    public void Popular_Egotist_bleeds_the_opponent_for_each_permanent_you_sacrifice()
    {
        var game = Start(new Do("Mine|P1"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Popular Egotist", "{2}{B}");
        Pay(game, it, "{1}{B}", "sacrifice");
        Assert.Equal((Zone.Graveyard, "21:19", true, true), (In(game, mine), Lives(game), Has(game, it, "Indestructible"), Tapped(game, it)));
        Assert.False(Offered(game, it, "{1}{B}"));
        var charm = Charm(game);
        Assert.True(Offered(game, it, "{1}{B}"));
        Dies(game, charm);
        Dies(game, foe);
        Assert.Equal("21:19", Lives(game));
        game.Sacrifice(P0, it);
        Settle(game);
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Syr_Vondam_Sunstar_Exemplar_grows_as_others_of_yours_die_or_are_exiled()
    {
        var game = Start();
        var it = Play(game, "Syr Vondam, Sunstar Exemplar", "{W}{B}");
        Assert.Equal("2/2 Menace,Vigilance", Is(game, it));
        Dies(game, Mine(game));
        game.MoveToZone(Mine(game), Zone.Exile);
        Settle(game);
        Assert.Equal((2, 22), (Counters(game, it), Life(game)));
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        game.MoveToZone(Grave(game, Body("Dead")), Zone.Exile);
        Settle(game);
        game.MoveToZone(Mine(game), Zone.Hand);
        Settle(game);
        Assert.Equal((2, 22), (Counters(game, it), Life(game)));
    }

    [Theory]
    [InlineData(2, Zone.Graveyard, "Stone", "Graveyard")]
    [InlineData(2, Zone.Exile, "Stone", "Graveyard")]
    [InlineData(2, Zone.Exile, "", "Battlefield")]
    [InlineData(1, Zone.Graveyard, "Stone", "Battlefield")]
    public void Syr_Vondam_Sunstar_Exemplar_takes_a_permanent_along_if_it_was_strong(int counters, Zone to, string aim, string zone)
    {
        var game = Start();
        var stone = Stone(game, P1);
        Put(game, "Plains", P1);
        var it = Put(game, "Syr Vondam, Sunstar Exemplar");
        Count(game, it, "+1/+1", counters);
        Say(game, "target", aim);
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal((zone, 20), (Zones(game, stone), Life(game)));
    }

    [Theory]
    [InlineData("Foe", "Foe,Small")]
    public void Grishnakh_Brash_Instigator_borrows_a_creature_no_stronger_than_his_army(string aim, string offered)
    {
        var game = Start(new Do(aim));
        var (foe, small) = (Foe(game), Foe(game, 1, 1, "Small"));
        Foe(game, 3, 3, "Big");
        Put(game, Legend("Queen", "{1}", 1, 1), P1);
        Tire(game, foe);
        var it = Play(game, "Grishnákh, Brash Instigator", "{2}{R}");
        Assert.Equal(("2/2 Black Creature Army Orc", offered), (Made(game), Offer(game)));
        Assert.Equal((P0, false, true, P1, "1/1"), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), Whose(game, small), PT(game, it)));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Grishnakh_Brash_Instigator_reckons_with_the_grown_army()
    {
        var game = Start(new Do("Foe"));
        Put(game, Body("Horde", 2, 2, "Orc Army") with { IsToken = true }, P0);
        var foe = Foe(game, 4, 4);
        Foe(game, 5, 5, "Big");
        Play(game, "Grishnákh, Brash Instigator", "{2}{R}");
        Assert.Equal((P0, 1), (Whose(game, foe), Tokens(game).Count));
    }

    [Fact]
    public void Witch_king_of_Angmar_has_who_hurt_you_sacrificed_and_the_ring_tempt_you()
    {
        var game = Start(new Do("Junk"), new Do("Idle|Foe"));
        var (foe, idle) = (Foe(game), Foe(game, name: "Idle"));
        var second = Foe(game, name: "Second");
        var it = Play(game, "Witch-king of Angmar", "{3}{B}{B}");
        Assert.Equal("5/3 Flying", Is(game, it));
        Turn(game, P1);
        Fight(game, [foe, second]);
        Assert.Equal(("Graveyard,Battlefield,Battlefield", 16, 1, 0), (Zones(game, foe, second, idle), Life(game), game.P0().RingTempted, game.P1().RingTempted));
        Junk(game);
        Pay(game, it, "", "indestructible");
        Assert.Equal(("Junk", true, true), (GraveOf(game), Has(game, it, "Indestructible"), Tapped(game, it)));
        Assert.False(Offered(game, it));
        Turn(game, P0);
        Assert.False(Has(game, it, "Indestructible"));
        Hit(game, second, P0, 1, combat: false);
        Assert.Equal(1, game.P0().RingTempted);
    }

    [Fact]
    public void Stilt_Man_Towering_Terror_steals_a_thing_until_the_end_of_your_next_turn_that_cannot_be_sacrificed()
    {
        var game = Start(new Do("Treasure"));
        var (bear, other) = (Mine(game, name: "Bear"), Mine(game, name: "Other", type: "Villain"));
        Turn(game, P1);
        Cast(game, "Strike It Rich", P1);
        var (mine, theirs) = (Held(game, Trick("{1}", "Instant")), Held(game, Trick("{1}", "Instant"), P1));
        Assert.True(For(game, theirs, "", by: P1));
        Turn(game, P0);
        var it = Play(game, "Stilt-Man, Towering Terror", "{2}{R}");
        Assert.Equal("4/2 Reach", Is(game, it));
        Foe(game, type: "Villain");
        Fight(game, [bear]);
        Assert.Empty(Tokens(game));
        Go(game, Step.Main2);
        Fight(game, [it, other]);
        Assert.Equal((12, 1, "Treasure"), (Life(game, P1), On(game, "Treasure"), Offer(game) ?? "Treasure"));
        var loot = Tokens(game).Single().Id;
        Assert.False(For(game, mine, ""));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((P0, false), (Whose(game, loot), For(game, mine, "")));
        Turn(game, P1);
        Assert.Equal((P1, true), (Whose(game, loot), For(game, theirs, "", by: P1)));
    }

    [Theory]
    [InlineData("Ox:3", "Cow:2", "yes,yes")]
    [InlineData("Ox:3", "Cow:3", "yes,no")]
    [InlineData("Forest", "Cow:1", "yes,no")]
    [InlineData("Ox:2", "Plains", "yes,yes")]
    public void Triple_Triad_lets_you_play_your_card_and_a_cheaper_one_of_theirs_for_nothing_this_turn(string mine, string theirs, string plays)
    {
        var game = Start();
        Play(game, "Triple Triad", "{3}{R}{R}{R}");
        ObjectId[] cards = [Deck(game, mine).Single(), Deck(game, theirs, P1).Single()];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Library,Library", Zones(game, cards));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal("Exile,Exile", Zones(game, cards));
        bool Can(ObjectId id)
        {
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == id || x is PlayLand land && land.Card == id);
        }
        Assert.Equal(plays, string.Join(",", cards.Select(x => Can(x) ? "yes" : "no")));
        if (mine == "Ox:3" && theirs == "Cow:2")
        {
            As(game, cards[1], "");
            Assert.Equal((P0, true), (Whose(game, cards[1]), Can(cards[0])));
        }
        Turn(game, P0);
        Assert.False(Can(cards[0]));
    }

    [Fact]
    public void Anim_Pakal_Thousandth_Moon_grows_and_brings_as_many_gnomes_into_the_attack()
    {
        var game = Start();
        var it = Play(game, "Anim Pakal, Thousandth Moon", "{1}{R}{W}");
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal((1, "1/1 Colorless Artifact Creature Gnome", "Gnome,Mine"), (Counters(game, it), Made(game), Attacking(game)));
        var gnome = Tokens(game).Single().Id;
        Assert.True(Tapped(game, gnome));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
        Turn(game, P0, Step.Untap);
        Declare(game, gnome);
        Assert.Equal((1, 1), (Counters(game, it), Tokens(game).Count));
        Strike(game);
        Turn(game, P0, Step.Untap);
        Declare(game, it, mine, gnome);
        Assert.Equal((2, 3, "3/4"), (Counters(game, it), Tokens(game).Count, PT(game, it)));
    }

    [Theory]
    [InlineData("{2}", true, "20:20", false)]
    [InlineData("{1}", true, "18:20", true)]
    [InlineData("{2}", false, "18:20", true)]
    public void Primordial_Ooze_grows_each_upkeep_and_must_be_fed_its_counters_in_mana(string mana, bool yes, string lives, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Primordial Ooze", "{R}");
        Count(game, it, "+1/+1", 1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, Counters(game, it));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Pool(game, mana);
        Begin(game, Step.Upkeep);
        Assert.Equal((2, "3/3", lives, tapped), (Counters(game, it), PT(game, it), Lives(game), Tapped(game, it)));
        if (mana == "{2}" && yes) Assert.Equal(0, game.P0().Pool.Total);
        game.Emit(new Untapped(it));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal("Primordial Ooze", Attacking(game));
    }

    /// <summary>The next two rolls of a d20 come up so that this holds of them.</summary>
    static void Rolls(Game game, Func<int, int, bool> fit)
    {
        while (true)
        {
            var rng = game.Rng.Copy();
            if (fit(rng.Next(1, 21), rng.Next(1, 21))) return;
            game.Rng.Next(1, 21);
        }
    }

    [Theory]
    [InlineData("above", "Chaos Dragon")]
    [InlineData("below", "")]
    [InlineData("even", "")]
    public void Chaos_Dragon_attacks_only_an_opponent_who_did_not_roll_highest(string roll, string attacking)
    {
        var game = Start();
        var it = Play(game, "Chaos Dragon", "{1}{R}{R}");
        var mine = Mine(game);
        Rolls(game, (me, you) => roll == "above" ? me > you : roll == "below" ? me < you : me == you);
        Combat(game, Step.BeginCombat, []);

        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((attacking, "4/4 Flying,Haste"), (Attacking(game), Is(game, it)));
        game.Emit(new CombatEnded());
        Rolls(game, (me, you) => me > you);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal(roll == "above" ? "Mine" : "Chaos Dragon,Mine", Attacking(game));
    }

    [Theory]
    [InlineData("Lightning Bolt", "20:17", "Exile,Graveyard")]
    [InlineData("Shock", "20:18", "Graveyard,Exile")]
    [InlineData("", "20:20", "Graveyard,Graveyard")]
    public void Diviner_of_Mist_mills_four_and_casts_a_cheap_spell_from_your_graveyard_for_nothing(string aim, string lives, string zones)
    {
        var game = Start();
        ObjectId[] cards = [Grave(game, "Lightning Bolt"), Top(game, "Shock")];
        Grave(game, Trick("{5}", "Sorcery", "Dear"));
        Grave(game, Trick("{1}", "Sorcery", "Theirs"), P1);
        Grave(game, Body("Ox"));
        var it = Play(game, "Diviner of Mist", "{4}{U}");
        Say(game, "You may", aim == "" ? "no" : "yes");
        Say(game, "target", "P1");
        Say(game, "", aim);
        var library = Library(game);
        Declare(game, it);
        Assert.Equal((lives, zones, library - 4, "4/5 Flying"), (Lives(game), Zones(game, cards), Library(game), Is(game, it)));
        if (aim != "") Assert.Contains("Lightning Bolt,Shock", Offers(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bruna_Light_of_Alabaster_gathers_auras_from_everywhere_as_she_attacks_or_blocks(bool attacks)
    {
        var game = Start(new Do("Holy Strength|Unholy Strength|Giant Strength"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 1));
        var holy = Wear(game, "Holy Strength", foe, P1);
        var pacifism = Wear(game, "Pacifism", mine, P1);
        var land = Put(game, "Forest");
        Tire(game, land);
        Wear(game, "Wild Growth", land);
        var it = Play(game, "Bruna, Light of Alabaster", "{3}{W}{W}{U}");
        ObjectId[] own = [Held(game, "Unholy Strength"), Grave(game, "Giant Strength"), Held(game, "Wild Growth"), Held(game, Body("Ox"))];
        var theirs = Grave(game, "Unholy Strength", P1);
        if (attacks) Declare(game, it);
        else
        {
            Turn(game, P1);
            Declare(game, foe);
            Assert.Equal("Bruna, Light of Alabaster", Blocks(game, (it, foe)));
        }
        Assert.Equal(("10/10 Flying,Vigilance", "Battlefield,Battlefield,Hand,Hand", Zone.Graveyard), (Is(game, it), Zones(game, own), In(game, theirs)));
        Assert.Equal((it, mine, P1), (game.State.Object(holy).AttachedTo.Value, game.State.Object(pacifism).AttachedTo.Value, Whose(game, holy)));
        Assert.DoesNotContain("Wild Growth", string.Join(",", Offers(game)));
    }

    [Fact]
    public void Bruna_Light_of_Alabaster_need_not_take_any()
    {
        var game = Start(new Do(yes: false));
        var holy = Wear(game, "Holy Strength", Foe(game), P1);
        var it = Put(game, "Bruna, Light of Alabaster");
        var held = Held(game, "Unholy Strength");
        Declare(game, it);
        Assert.Equal(("5/5", Zone.Hand, false), (PT(game, it), In(game, held), game.State.Object(holy).AttachedTo == it));
    }

    [Theory]
    [InlineData(1, "20:17", "Exile", "Lightning Bolt,Shock")]
    [InlineData(2, "20:20", "Graveyard", "Rune")]
    [InlineData(-1, "20:20", "Graveyard", null)]
    public void Halo_Forager_pays_x_to_cast_a_spell_of_that_cost_from_any_graveyard(int x, string lives, string zone, string offered)
    {
        var game = Start(new Do("Lightning Bolt|P1", number: x));
        Say(game, "{x}", x < 0 ? "no" : "yes");
        var bolt = Grave(game, "Lightning Bolt", P1);
        Grave(game, "Shock");
        Grave(game, Trick("{2}", "Sorcery", "Rune"));
        Grave(game, Body("Ox", cost: "{1}"));
        Of(game).Picks.Clear();
        Of(game).Says = (_, asked) => asked switch { YesNo q when x < 0 => new DecisionResponse(Yes: false), ChooseNumber n => new DecisionResponse(Number: Math.Min(x, n.Max)), _ => null };
        var it = Held(game, "Halo Forager");
        As(game, it, "{4}{U}{B}", left: 3, settle: false);
        Settle(game);
        Assert.Equal((lives, zone, offered, "3/1 Flying"), (Lives(game), Zones(game, bolt), Offers(game).FirstOrDefault(), Is(game, it)));
        Assert.Equal(3 - Math.Max(x, 0), game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("Bear", true, 2, 2)]
    [InlineData("Bear", false, 2, 0)]
    [InlineData("Human Wizard", true, 2, 0)]
    public void Wildborn_Preserver_grows_by_what_you_pay_as_a_non_Human_of_yours_enters(string type, bool yes, int mana, int counters)
    {
        var game = Start(new Do(number: yes ? null : 0));
        var it = Play(game, "Wildborn Preserver", "{1}{G}");
        Assert.Equal("2/2 Flash,Reach", Is(game, it));
        Pool(game, $"{{{mana}}}");
        Come(game, Body("Theirs"), P1);
        Assert.Equal(0, Counters(game, it));
        Come(game, Body("New", type: type));
        Assert.Equal((counters, mana - counters), (Counters(game, it), game.P0().Pool.Total));
    }

    /// <summary>Of a cost that may be paid any number of times, pays it this often.</summary>
    static void Paying(Game game, int times) =>
        Of(game).Says = (_, x) => x is YesNo asked && asked.Prompt.Contains("times so far") ? new DecisionResponse(Yes: !asked.Prompt.Contains($"paid {times} times")) : null;

    [Theory]
    [InlineData("{1}{W}{1}{W}", 1, "2/2; 2/2; 4/2", 2)]
    [InlineData("{1}{W}{1}{W}", 2, "3/3; 2/2; 5/3", 0)]
    [InlineData("{1}{W}{1}{W}", 0, "1/1; 2/2; 3/1", 4)]
    [InlineData("{1}{1}{W}", 9, "2/2; 2/2; 4/2", 1)]
    public void Intrepid_Adversary_strengthens_all_of_yours_for_each_time_you_paid(string mana, int times, string sizes, int left)
    {
        var game = Start();
        Paying(game, times);
        var (mine, foe) = (Mine(game, 1, 1), Foe(game));
        var it = As(game, Held(game, "Intrepid Adversary"), "{1}{W}" + mana, left: Symbols(mana).Count);
        Assert.Equal((sizes, left, true), (string.Join("; ", PT(game, mine), PT(game, foe), PT(game, it)), game.P0().Pool.Total, Has(game, it, "Lifelink")));
        Assert.Equal((Symbols(mana).Count - left) / 2, Counters(game, it, "valor"));
    }

    [Theory]
    [InlineData(2, "Forest|Island", "3/3 Green Creature Land Forest Wolf; 3/3 Blue Creature Land Island Wolf", 2)]
    [InlineData(2, "Forest", "3/3 Creature Land Forest Wolf", 2)]
    [InlineData(1, "Island", "3/3 Creature Land Island Wolf", 1)]
    [InlineData(0, "Island", "", 0)]
    public void Primal_Adversary_grows_and_wakes_lands_for_each_time_you_paid(int times, string aims, string looks, int counters)
    {
        var game = Start();
        Paying(game, times);
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Island"), Put(game, "Swamp")];
        Tire(game, lands);
        Put(game, "Mountain", P1);
        Say(game, "target", aims);
        var it = As(game, Held(game, "Primal Adversary"), "{2}{G}{1}{G}{1}{G}", left: 4);
        var awake = lands.Where(x => Now(game, x).IsCreature).ToList();
        Assert.Equal((counters, 4 - 2 * times, looks == "" ? 0 : looks.Split("; ").Length), (Counters(game, it), game.P0().Pool.Total, awake.Count));
        Assert.All(awake, x => Assert.Equal(("3/3", true, true, true, true), (PT(game, x), Has(game, x, "Haste"), Now(game, x).Types.Contains("Land"), Now(game, x).Subtypes.Contains("Wolf"), aims.Contains(game.State.Object(x).Card.Name))));
        if (times > 0) Assert.Equal((0, times, "Forest,Island,Swamp"), (Of(game).Asked.OfType<ChooseTargets>().Last().Min, Of(game).Asked.OfType<ChooseTargets>().Last().Max, Offer(game)));
        Turn(game, P0);
        Assert.Equal((awake.Count, $"{4 + counters}/{3 + counters} Trample"), (lands.Count(x => Now(game, x).IsCreature), Is(game, it)));
    }

    [Theory]
    [InlineData(2, "Foe|Mine", "oooi", 2)]
    [InlineData(1, "Stone", "iioi", 1)]
    [InlineData(1, "", "iiii", 1)]
    public void Spectral_Adversary_grows_and_lets_other_permanents_phase_out_for_each_time_you_paid(int times, string aims, string phased, int counters)
    {
        var game = Start();
        Paying(game, times);
        ObjectId[] all = [Foe(game), Mine(game), Stone(game), Put(game, "Island")];
        Tire(game, all[3]);
        if (times == 2) Wear(game, "Holy Strength", all[0], P1);
        Say(game, "target", aims);
        var it = As(game, Held(game, "Spectral Adversary"), "{1}{U}{1}{U}{1}{U}", left: 4);
        string State() => string.Concat(all.Select(x => Out(game, x) ? "o" : "i"));
        Assert.Equal((times == 2 ? "ooii" : phased, counters, 4 - 2 * times), (State(), Counters(game, it), game.P0().Pool.Total));
        Assert.Equal((times == 2 ? "Foe,Holy Strength,Mine,Stone" : "Foe,Mine,Stone", "Flash,Flying"), (Offer(game, "target"), All(game, it, "Flash", "Flying")));
        if (times == 2) Assert.True(Out(game, game.State.Battlefield.Concat(game.State.Objects.Values).First(x => x.Card.Name == "Holy Strength").Id));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("iiii", State());
    }

    [Fact]
    public void Whispersteel_Dagger_lets_you_cast_one_creature_from_the_graveyard_of_the_player_it_hit()
    {
        var game = Start();
        var mine = Mine(game);
        ObjectId[] dead = [Grave(game, Body("Cow", cost: "{1}{W}"), P1), Grave(game, Body("Yak", cost: "{1}{W}"), P1), Grave(game, Trick("{1}{W}"), P1), Grave(game, Body("Ours"))];
        var it = Play(game, "Whispersteel Dagger", "{2}{B}");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        Fight(game, [mine]);
        Go(game, Step.Main2);
        Assert.Equal((16, "yes,yes,no,no"), (Life(game, P1), string.Join(",", dead.Select(x => For(game, x, "{B}{B}") ? "yes" : "no"))));
        Assert.False(For(game, dead[0], "{B}"));
        As(game, dead[0], "{B}{B}");
        Assert.Equal((P0, false), (Whose(game, dead[0]), For(game, dead[1], "{B}{B}")));
    }

    [Fact]
    public void Whispersteel_Dagger_allows_it_this_turn_only()
    {
        var game = Start();
        var mine = Mine(game);
        var cow = Grave(game, Body("Cow", cost: "{1}{W}"), P1);
        Wear(game, "Whispersteel Dagger", mine);
        Fight(game, [mine]);
        Go(game, Step.Main2);
        Assert.True(For(game, cow, "{1}{W}"));
        Turn(game, P0);
        Assert.False(For(game, cow, "{1}{W}"));
    }

    [Theory]
    [InlineData("Sorcery", "{2}{R}", "{1}{R}", "Exile")]
    [InlineData("Instant", "{2}{R}", "{1}{R}", "Exile")]
    [InlineData("Artifact", "{3}", "{2}", "Battlefield")]
    [InlineData("Artifact", "{3}", "{1}", "Graveyard")]
    [InlineData("Enchantment", "{1}", "{2}", "Graveyard")]
    public void Bilbo_Thief_in_the_Night_casts_a_spell_from_your_graveyard_for_one_less_as_he_attacks(string type, string cost, string mana, string zone)
    {
        var game = Start();
        var it = Play(game, "Bilbo, Thief in the Night", "{1}{U}");
        var card = Grave(game, Thing("Rune", cost, type));
        Grave(game, Thing("Theirs", "{1}", "Artifact"), P1);
        Combat(game, Step.BeginCombat, [it]);
        Pool(game, mana);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((zone, "2/2"), (Zones(game, card), PT(game, it)));
        if (zone != "Graveyard") Assert.Equal(1, game.Log.OfType<SpellCast>().Count(x => x.Item.Source == card));
    }

    [Fact]
    public void Bilbo_Thief_in_the_Night_makes_no_spell_from_your_hand_cheaper_and_none_after_combat()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Bilbo, Thief in the Night");
        var card = Grave(game, Thing("Rune", "{3}", "Artifact"));
        Assert.False(For(game, Held(game, Trick("{3}")), "{2}"));
        var looting = Grave(game, "Faithless Looting");
        Assert.True(For(game, looting, "{1}{R}", "with flashback"));
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Graveyard, false), (In(game, card), For(game, card, "{3}")));
    }

    [Theory]
    [InlineData(true, 1, "Battlefield")]
    [InlineData(false, 2, "Graveyard")]
    public void Slumbering_Walker_wakes_and_raises_a_small_creature_for_each_counter(bool yes, int left, string zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Slumbering Walker", "{3}{W}{W}");
        Assert.Equal((2, "2/5"), (Counters(game, it, "-1/-1"), PT(game, it)));
        var dead = Grave(game, Body("Dead"));
        Grave(game, Body("Big", 3, 1));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        Begin(game, Step.End, P1);
        Assert.Equal(2, Counters(game, it, "-1/-1"));
        Begin(game, Step.End);
        Assert.Equal((left, zone, $"{4 - left}/{7 - left}"), (Counters(game, it, "-1/-1"), Zones(game, dead), PT(game, it)));
        if (!yes) return;
        Count(game, it, "-1/-1", -1);
        var late = Grave(game, Body("Late"));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, late));
        Count(game, it, "charge", 1);
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, 0), (In(game, late), Counters(game, it, "charge")));
    }

    [Theory]
    [InlineData("{2}", true, "1/5; 3/4; 3/4; 2/2", 2)]
    [InlineData("{1}", true, "2/7; 2/2; 2/2; 2/2", 0)]
    [InlineData("{2}", false, "2/7; 2/2; 2/2; 2/2", 0)]
    public void Three_Dog_Galaxy_News_DJ_broadcasts_an_aura_to_the_other_attackers(string mana, bool yes, string sizes, int tokens)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Three Dog, Galaxy News DJ", "{1}{R}{W}");
        ObjectId[] all = [it, Mine(game), Mine(game, name: "Two"), Mine(game, name: "Idle")];
        var aura = Wear(game, "Holy Strength", it);
        Wear(game, "Unholy Strength", Foe(game));
        Combat(game, Step.BeginCombat, all[..3]);
        Pool(game, mana);
        Combat(game, Step.DeclareAttackers, all[..3]);
        Assert.Equal((sizes, tokens, tokens > 0 ? Zone.Graveyard : Zone.Battlefield), (string.Join("; ", all.Select(x => PT(game, x))), Tokens(game).Count, In(game, aura)));
        Assert.All(Tokens(game), x => Assert.Equal("Holy Strength", x.Card.Name));
    }

    [Theory]
    [InlineData(2, "Ox,Rune", "Ox", 18)]
    [InlineData(1, "Ox", "Ox", 19)]
    [InlineData(0, null, "", 20)]
    public void Vizkopa_Confessor_pays_life_to_see_cards_and_exiles_one(int paid, string offered, string exiled, int life)
    {
        var game = Start(new Do("Ox", number: paid), new Do("Ox|Rune"));
        Held(game, Body("Ox"), P1);
        Held(game, Trick(name: "Rune"), P1);
        Held(game, "Plains", P1);
        var it = Play(game, "Vizkopa Confessor", "{3}{W}{B}");
        Assert.Equal((life, exiled, "1/3"), (Life(game), ExileOf(game, P1), PT(game, it)));
        if (paid > 1) Assert.Equal(offered, Offers(game).Last(x => x.Contains("Ox")));
        Pool(game, "{1}{W}");
        var spell = Held(game, Trick());
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal($"{life + 1}:19", Lives(game));
    }

    [Fact]
    public void Oubliette_phases_a_creature_out_with_its_aura_until_it_leaves_and_it_comes_back_tapped()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var holy = Wear(game, "Holy Strength", foe, P1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Oubliette", "{1}{B}{B}");
        Assert.Equal((true, true), (Out(game, foe), Out(game, holy)));
        Turn(game, P1, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.True(Out(game, foe));
        Dies(game, it);
        Assert.Equal((false, false, true, "4/5", foe), (Out(game, foe), Out(game, holy), Tapped(game, foe), PT(game, foe), game.State.Object(holy).AttachedTo.Value));
    }

    [Fact]
    public void Oubliette_gone_before_its_ability_resolves_takes_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Oubliette", "{1}{B}{B}", settle: false);
        ResolveTop(game);
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal((false, false), (Out(game, foe), Tapped(game, foe)));
    }

    [Fact]
    public void Haunted_Hellride_sharpens_and_untaps_a_creature_whenever_you_attack()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Haunted Hellride", "{1}{U}{B}");
        Pay(game, it, "", "crew");
        Assert.Equal("3/3 Artifact Creature Vehicle", $"{PT(game, it)} {string.Join(" ", Now(game, it).Types.Order())} Vehicle");
        Assert.True(Tapped(game, mine));
        Declare(game, it);
        Assert.Equal(("3/2 Deathtouch", false, true, "Haunted Hellride,Mine"), (Is(game, mine), Tapped(game, mine), Tapped(game, it), Offer(game, "target")));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
        Declare(game, foe);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Aloe_Alchemist_strengthens_a_creature_as_it_is_plotted_and_is_cast_free_later()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Held(game, "Aloe Alchemist");
        Assert.False(For(game, it, "{G}", "plot"));
        As(game, it, "{1}{G}", "plot");
        Assert.Equal((Zone.Exile, "5/4 Trample"), (In(game, it), Is(game, mine)));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, mine));
        As(game, it, "", "plotted");
        Assert.Equal((Zone.Battlefield, "3/2", true, "2/2"), (In(game, it), PT(game, it), Has(game, it, "Trample"), Is(game, mine)));
    }

    [Fact]
    public void Virtue_of_Loyalty_strengthens_and_untaps_yours_at_your_end_step_after_the_knight_of_Ardenvale_Fealty()
    {
        var game = Start();
        var it = Back(game, "Virtue of Loyalty // Ardenvale Fealty", "{1}{W}");
        Assert.Equal(("2/2 White Creature Knight", true, Zone.Exile), (Made(game), Has(game, Tokens(game)[0].Id, "Vigilance"), In(game, it)));
        Assert.False(For(game, it, "{3}{W}{1}"));
        As(game, it, "{3}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        var stone = Stone(game);
        Tire(game, mine, foe, stone);
        Turn(game, P1, Step.End);
        Assert.Equal((0, "T"), (Counters(game, mine), Turned(game, mine)));
        Turn(game, P0, Step.End);
        Assert.Equal(("3/3 White Creature Knight", 1, 0, "UTT"), (Made(game), Counters(game, mine), Counters(game, foe), Turned(game, mine, foe, stone)));
    }

    [Theory]
    [InlineData(true, 1, "U")]
    [InlineData(false, 0, "T")]
    public void Brightfield_Mustang_grows_and_untaps_as_it_attacks_saddled(bool saddled, int counters, string turned)
    {
        var game = Start();
        Mine(game);
        var it = Play(game, "Brightfield Mustang", "{3}{W}");
        if (saddled) Pay(game, it, "", "saddle");
        Declare(game, it);
        Assert.Equal((counters, turned, $"{3 + counters}/{3 + counters}"), (Counters(game, it), Turned(game, it), PT(game, it)));
    }

    [Fact]
    public void Lost_in_the_Maze_taps_x_creatures_stuns_those_of_others_and_hides_your_tapped_ones()
    {
        var game = Start(new Do("Foe|Mine"));
        ObjectId[] all = [Foe(game), Mine(game), Foe(game, name: "Other"), Mine(game, name: "Second")];
        Turn(game, P1);
        var it = Held(game, "Lost in the Maze");
        Assert.False(For(game, it, "{2}{U}"));
        As(game, it, "{2}{U}{U}");
        Assert.Equal(("TTUU", "1,0,0,0"), (Turned(game, all), Counted(game, "stun", all)));
        Assert.Equal("no,yes,no,no", string.Join(",", all.Select(x => Has(game, x, "Hexproof") ? "yes" : "no")));
        Assert.Equal((2, 2), (Of(game).Asked.OfType<ChooseTargets>().Last().Min, Of(game).Asked.OfType<ChooseTargets>().Last().Max));
    }

    [Theory]
    [InlineData("Rune|Ox", "TT", 2)]
    [InlineData("Rune|Forest", "TU", 1)]
    [InlineData("Forest|Island", "UU", null)]
    public void Seasoned_Cryomancer_taps_and_stuns_for_each_nonland_card_its_looting_discards(string discards, string turned, int? most)
    {
        var game = Start(new Do(discards));
        ObjectId[] foes = [Foe(game), Foe(game, name: "Two")];
        foreach (var x in new[] { Trick(name: "Rune"), Body("Ox") }) Held(game, x);
        Deck(game, "Forest Island");
        Say(game, "target", "Foe|Two");
        var it = Play(game, "Seasoned Cryomancer", "{1}{U}{U}");
        Assert.Equal((turned, string.Join(",", turned.Select(x => x == 'T' ? 1 : 0)), 2), (Turned(game, foes), Counted(game, "stun", foes), Hand(game)));
        Assert.Equal(most, Of(game).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains("target"))?.Max);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Seasoned_Cryomancer_heeds_no_other_discard_and_draws_two_from_the_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Seasoned Cryomancer");
        game.Discard(P0, Junk(game));
        Settle(game);
        Assert.Equal("U", Turned(game, foe));
        Dies(game, it);
        Pay(game, it, "{3}{U}{U}");
        Assert.Equal((2, Zone.Exile), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Marina_Vendrell_takes_the_enchantments_of_the_top_seven()
    {
        var game = Start();
        Deck(game, "Charm:1:Enchantment Ox:2 Idol:3:Artifact+Enchantment Rune:1:Instant Ox:2 Ox:2 Veil:4:Enchantment Late:1:Enchantment");
        var it = Play(game, "Marina Vendrell", "{W}{U}{B}{R}{G}");
        Assert.Equal(("Charm,Idol,Veil", "Late", "Ox,Ox,Ox,Rune", "3/5"), (HandOf(game), Topmost(game), Bottoms(game, 4), PT(game, it)));
    }

    [Fact]
    public void Marina_Vendrell_unlocks_and_locks_the_doors_of_your_rooms()
    {
        var game = Start();
        var it = Put(game, "Marina Vendrell");
        Count(game, it, "-1/-1", 1);
        var (big, foe) = (Mine(game, 3, 1), Foe(game, 4, 4));
        var room = Back(game, "Restricted Office // Lecture Hall", "{5}{U}{U}");
        Put(game, "Ticket Booth // Tunnel of Hate", P1);
        Say(game, "", "Restricted Office // Lecture Hall");
        OnlyAsASorcery(game, it, "{T}", "door");
        Of(game).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(y => y.Contains("Restricted Office")))) : null;
        Pay(game, it, "{T}", "door");
        Assert.Equal("Graveyard,Graveyard", Zones(game, big, foe));
        var mine = Mine(game);
        Assert.True(Has(game, mine, "Hexproof"));
        game.Emit(new Untapped(it));
        Of(game).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(y => y.Contains("Lecture Hall")))) : null;
        Pay(game, it, "{T}", "door");
        Assert.False(Has(game, mine, "Hexproof"));
        Unlock(game, room, "{5}{U}{U}");
        Assert.True(Has(game, mine, "Hexproof"));
    }

    [Fact]
    public void Vile_Mutilator_costs_a_sacrifice_and_takes_a_nontoken_enchantment_and_creature_of_theirs()
    {
        var game = Start(new Do("Charm"), new Do("Veil|Foe"));
        var it = Held(game, "Vile Mutilator");
        Assert.False(For(game, it, "{5}{B}{B}"));
        var (charm, mine) = (Charm(game), Mine(game));
        ObjectId[] theirs = [Charm(game, P1, "Veil"), Charm(game, P1, "Other"), Foe(game), Foe(game, name: "Big"), Put(game, Body("Tok") with { IsToken = true }, P1)];
        As(game, it, "{5}{B}{B}");
        Assert.Equal(("Graveyard,Battlefield", "Graveyard,Battlefield,Graveyard,Battlefield,Battlefield", "6/5 Flying,Trample"), (Zones(game, charm, mine), Zones(game, theirs), Is(game, it)));
    }

    [Fact]
    public void Vile_Mutilator_asks_first_for_the_enchantment_so_an_enchantment_creature_leaves_the_other_creature_in_peril()
    {
        var game = Start(new Do("Mine"), new Do("Idol|Foe"));
        Mine(game);
        var idol = Put(game, Body("Idol") with { Types = ["Enchantment", "Creature"] }, P1);
        var foe = Foe(game);
        Cast(game, "Vile Mutilator");
        Assert.Equal("Graveyard,Graveyard", Zones(game, idol, foe));
    }

    [Theory]
    [InlineData(true, "Battlefield", "4/5")]
    [InlineData(false, "Hand", "")]
    public void Auratouched_Mage_finds_an_aura_that_could_enchant_it_and_puts_it_on_or_into_your_hand(bool there, string zone, string size)
    {
        var game = Start();
        ObjectId[] cards = [Top(game, "Holy Strength"), Top(game, "Wild Growth"), Top(game, Charm(game) is var _ ? Thing("Veil", "{1}", "Enchantment") : null)];
        var it = Play(game, "Auratouched Mage", "{5}{W}", settle: false);
        ResolveTop(game);
        Before(game, () => { if (!there) game.MoveToZone(it, Zone.Graveyard); });
        Assert.Equal((zone + ",Library,Library", true), (Zones(game, cards), Shuffled(game)));
        if (there) Assert.Equal((size, it), (PT(game, it), game.State.Object(cards[0]).AttachedTo.Value));
    }

    [Theory]
    [InlineData(2, "{2}{B}{B}", "P1", 23, "23:10")]
    [InlineData(0, "{6}{B}{B}", "P0", 3, "10:20")]
    [InlineData(1, "{4}{B}{B}", "", 3, "3:20")]
    [InlineData(4, "{B}{B}", "P0", 23, "10:20")]
    public void Torgaar_Famine_Incarnate_is_cheaper_for_sacrifices_and_sets_a_life_total_to_ten(int food, string mana, string aim, int life, string lives)
    {
        var game = Start(new Do("Mine", number: food));
        for (var i = 0; i < food; i++) Mine(game);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        Say(game, "target", aim);
        var it = Held(game, "Torgaar, Famine Incarnate");
        Assert.False(For(game, it, mana.Replace("{B}{B}", "{B}{1}")));
        As(game, it, mana);
        Assert.Equal((lives, 0, "7/6"), (Lives(game), On(game, "Mine"), PT(game, it)));
    }

    [Theory]
    [InlineData("Fay", "Exile", "TTU", "Battlefield")]
    [InlineData("", "Battlefield", "UUU", "Graveyard")]
    public void Mistbind_Clique_champions_a_faerie_and_then_taps_all_lands_of_a_player(string champion, string fay, string turned, string zone)
    {
        var game = Start(new Do("P1|Fay", yes: champion != ""));
        var faerie = Mine(game, name: "Fay", type: "Faerie");
        ObjectId[] lands = [Put(game, "Plains", P1), Put(game, "Island", P1), Stone(game, P1)];
        var own = Put(game, "Swamp");
        Tire(game, own);

        Turn(game, P1);
        var it = Play(game, "Mistbind Clique", "{3}{U}");
        Assert.Equal((fay, turned, zone), (Zones(game, faerie), Turned(game, lands), Zones(game, it)));
        if (champion == "") return;
        Assert.Equal("4/4", PT(game, it));
        Assert.Equal("Flash,Flying", All(game, it, "Flash", "Flying"));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, faerie));
    }

    [Theory]
    [InlineData(true, true, "Graveyard", "Battlefield")]
    [InlineData(true, false, "Battlefield", "Exile")]
    [InlineData(false, true, "", "Exile")]
    public void Demonlord_of_Ashmouth_is_exiled_unless_fed_and_comes_back_once(bool food, bool yes, string eaten, string zone)
    {
        var game = Start(new Do("Mine", yes: yes));
        Foe(game);
        var mine = food ? Mine(game) : (ObjectId?)null;
        var it = Play(game, "Demonlord of Ashmouth", "{2}{B}{B}");
        Assert.Equal((eaten, zone), (mine is { } id ? Zones(game, id) : "", Zones(game, it)));
        if (zone == "Exile") return;
        Assert.Equal("5/4 Flying", Is(game, it));
        Mine(game);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1, "6/5", 0), (In(game, it), Counters(game, it), PT(game, it), On(game, "Mine")));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("{4}", true, true, 0)]
    [InlineData("{4}", false, true, 1)]
    [InlineData("{3}", true, true, 1)]
    [InlineData("", true, false, 0)]
    public void Mystic_Remora_draws_for_their_noncreature_spells_unless_they_pay_four(string mana, bool pays, bool draws, int drawn)
    {
        var game = Start(new Do(yes: draws), new Do(yes: pays));
        Play(game, "Mystic Remora", "{U}");
        Spell(game, "{1}");
        Turn(game, P1);
        As(game, Body("Ox"), "{1}{G}", by: P1);
        Assert.Equal(0, Hand(game));
        var spell = Held(game, Trick("{1}", "Instant"), P1);
        Pool(game, "{1}" + mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == spell), P1);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Mystic_Remora_costs_more_each_upkeep()
    {
        var game = Start();
        var it = Put(game, "Mystic Remora");
        Settle(game);
        string Upkeep(string mana)
        {
            game.Emit(new TurnBegan(game.State.Turn + 1, P0));
            Pool(game, mana);
            Begin(game, Step.Upkeep);
            return $"{In(game, it)} {Counters(game, it, "age")} {game.P0().Pool.Total}";
        }
        Assert.Equal("Battlefield 1 0", Upkeep("{1}"));
        Assert.Equal("Battlefield 2 0", Upkeep("{2}"));
        Assert.StartsWith("Graveyard", Upkeep("{2}"));
    }

    [Theory]
    [InlineData("{3}", "", "Battlefield", "Exile")]
    [InlineData("", "{3}", "Battlefield", "Exile")]
    [InlineData("{2}", "{2}", "Graveyard", "Battlefield")]
    public void Icy_Prison_holds_a_creature_as_long_as_any_player_pays(string mine, string theirs, string zone, string held)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Icy Prison", "{U}{U}");
        Assert.Equal(Zone.Exile, In(game, foe));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Pool(game, mine);
        Pool(game, theirs, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, held), (Zones(game, it), Zones(game, foe)));
        if (held == "Battlefield") Assert.Equal(P1, Whose(game, foe));
    }

    [Theory]
    [InlineData("Vizkopa Confessor")]
    [InlineData("Taster of Wares")]
    public void Vizkopa_Confessor_and_Taster_of_Wares_find_nothing_to_take_in_an_empty_hand(string card)
    {
        var game = Start(new Do(number: 2));
        var it = Put(game, card);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "", ""), (In(game, it), ExileOf(game, P0), ExileOf(game, P1)));
        Assert.DoesNotContain(card, string.Join(",", Offers(game)));
    }

    [Fact]
    public void Bounty_of_the_Hunt_lapses_for_each_creature_by_itself()
    {
        var game = Start(new Do("Mine|Big", number: 1));
        var (mine, big) = (Mine(game), Mine(game, 5, 5, "Big"));
        Cast(game, "Bounty of the Hunt");
        Assert.Equal(("3/3", "7/7"), (PT(game, mine), PT(game, big)));
        Dies(game, mine);
        Begin(game, Step.End);
        Assert.Equal("7/7", PT(game, big));
        Begin(game, Step.Cleanup);
        Settle(game);
        Assert.Equal("5/5", PT(game, big));
    }

    [Fact]
    public void Danitha_Benalias_Hope_is_offered_the_auras_she_can_wear_and_any_equipment()
    {
        var game = Start(new Do("Bonesplitter"));
        ObjectId[] held = [Held(game, "Wild Growth"), Held(game, "Holy Strength"), Grave(game, "Bonesplitter")];
        var it = Put(game, "Danitha, Benalia's Hope");
        Settle(game);
        Assert.Equal(("Hand,Hand,Battlefield", true), (Zones(game, held), Offers(game).Contains("Holy Strength,Bonesplitter") || Offers(game).Contains("Bonesplitter,Holy Strength")));
        Assert.Equal(it, game.State.Object(held[2]).AttachedTo.Value);
    }
}
