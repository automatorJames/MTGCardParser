using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 137: cards with an ability no other card has, spells of middling length for the most part.</summary>
public sealed class Parcel137Tests : CardPlay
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

    static ObjectId Walker(Game game, int loyalty = 5, PlayerId? owner = null, string name = "Walker", string subtype = "Ajani")
    {
        var id = Put(game, Thing(name, "{3}", "Planeswalker") with { Subtypes = [subtype] }, owner ?? P0);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Counters(game, id, "loyalty")));
        Settle(game);
        return id;
    }

    static TurnFaceUp Turning(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().SingleOrDefault(x => x.Permanent == card);
    }

    /// <summary>Casts a spell at this target, for this mana.</summary>
    static ObjectId Shot(Game game, string spell, string mana, string at, PlayerId? by = null)
    {
        Say(game, "target", at, by);
        return As(game, spell, mana, by: by);
    }

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>Plays the back face of a card in the hand as a land.</summary>
    static ObjectId LandBack(Game game, string card)
    {
        var id = Held(game, card);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == id && x.Back), P0);
        Settle(game);
        return id;
    }

    static ObjectId Exiled(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Exile);

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

    static string Names(Game game, PlayerId? of = null) => string.Join(",", Tokens(game, of).Select(x => x.Card.Name).Order());

    [Theory]
    [InlineData("", true, Zone.Hand)]
    [InlineData("Foe", true, Zone.Battlefield)]
    [InlineData("Foe", false, Zone.Hand)]
    public void Caravan_Vigil_may_put_the_land_onto_the_battlefield_where_a_creature_died(string died, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var foe = Foe(game);
        if (died != "") Dies(game, foe);
        var top = Deck(game, "Ox:3 Wastes")[1];
        Say(game, "search", "Wastes");
        Play(game, "Caravan Vigil", "{G}");
        Assert.DoesNotContain("Ox", Offer(game, "search"));
        Assert.Equal((zone, true), (In(game, top), Shuffled(game)));
        Assert.Equal((zone == Zone.Hand ? 1 : 0, zone == Zone.Hand ? "" : "Wastes"), (Hand(game), Board(game)));
        if (zone == Zone.Battlefield) Assert.False(Tapped(game, top));
    }

    [Theory]
    [InlineData(7, "Foe,Other")]
    [InlineData(6, "Foe")]
    public void Stone_Tongue_Basilisk_is_blocked_by_all_at_threshold_and_destroys_what_it_damages_at_end_of_combat(int grave, string blocks)
    {
        var game = Start();
        for (var i = 0; i < grave; i++) Grave(game, Trick());
        var (foe, other, tired, mine) = (Foe(game, 1, 6), Foe(game, 1, 6, "Other"), Foe(game, 1, 6, "Tired"), Mine(game));
        Tire(game, tired);
        var it = Play(game, "Stone-Tongue Basilisk", "{4}{G}{G}{G}");
        if (grave == 7) Grave(game, Trick(), P1);
        Declare(game, it, mine);
        Assert.Equal(blocks, grave == 7 ? Blocks(game, (other, mine)) : Blocks(game, (foe, it)));
        Assert.All(game.State.Battlefield.Where(x => x.Blocking is not null), x => Assert.Equal(it, x.Blocking));
        Go(game, Step.CombatDamage);
        Assert.Equal((Zone.Battlefield, 4), (In(game, foe), Damage(game, foe) + Damage(game, other)));
        var hurt = Damage(game, foe) > 0 ? foe : other;
        var unhurt = hurt == foe ? other : foe;
        Go(game, Step.EndCombat);
        Assert.Equal((Zone.Graveyard, Damage(game, unhurt) == 0), (In(game, hurt), In(game, unhurt) == Zone.Battlefield));
    }

    [Theory]
    [InlineData("Forest", true, true, Zone.Hand)]
    [InlineData("Plains", true, true, Zone.Battlefield)]
    [InlineData("Plains", false, true, Zone.Hand)]
    [InlineData("Plains", false, false, Zone.Graveyard)]
    [InlineData("Forest", true, false, Zone.Graveyard)]
    public void Emeria_Shepherd_returns_a_permanent_card_to_the_hand_or_for_a_plains_to_the_battlefield(string land, bool battlefield, bool hand, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Emeria Shepherd", "{5}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        var stone = Grave(game, Thing("Stone", "{2}", "Artifact"));
        Grave(game, Trick());
        Grave(game, "Island");
        Grave(game, Body("Theirs"), P1);
        Of(game).Says = (_, x) => x is not YesNo ? null : new DecisionResponse(Yes: x.Prompt.Contains("to the battlefield", StringComparison.OrdinalIgnoreCase) ? battlefield : hand);
        PlayLand(game, land);
        Assert.Equal(zone, In(game, stone));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Trick") || x.Contains("Island") || x.Contains("Theirs"));
    }

    [Theory]
    [InlineData(2, "1 3", false, 3)]
    [InlineData(2, "3 2", false, 2)]
    [InlineData(1, "3 2", false, 2)]
    [InlineData(2, "1 3", true, 2)]
    public void Contortionist_Troupe_enters_with_X_counters_and_grows_one_of_yours_among_three_powers(int x, string powers, bool shrinks, int counters)
    {
        var game = Start(new Do("Contortionist Troupe"));
        var others = powers.Split(' ').Select((p, i) => Mine(game, int.Parse(p), 5, "Mine" + i)).ToArray();
        Foe(game, 7, 7);
        var it = As(game, "Contortionist Troupe", $"{{{x}}}{{G}}");
        Assert.Equal((x, $"{x}/{x}"), (Counters(game, it), PT(game, it)));
        game.Emit(new StepBegan(Step.End, P1));
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Assert.Equal(powers == "3 2" && x == 2 ? 0 : 1, game.State.Stack.Count);
        if (shrinks) game.MoveToZone(others[0], Zone.Exile);
        Settle(game);
        Assert.Equal(counters, Counters(game, it));
        if (powers == "1 3") Assert.DoesNotContain("Foe", Offer(game));
    }

    [Theory]
    [InlineData(4, "3/2", "5/4")]
    [InlineData(3, "2/2", "3/4")]
    public void Targ_Nar_strengthens_attackers_of_total_power_six_and_doubles_itself(int power, string size, string other)
    {
        var game = Start();
        var (mine, home) = (Mine(game, power, 4), Mine(game, 5, 5, "Home"));
        var it = Play(game, "Targ Nar, Demon-Fang Gnoll", "{R}{G}");
        Declare(game, it, mine);
        Assert.Equal((size, other, "5/5"), (PT(game, it), PT(game, mine), PT(game, home)));
        Pay(game, it, "{2}{R}{G}");
        Assert.Equal(power == 4 ? "6/4" : "4/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal(("2/2", $"{power}/4"), (PT(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(true, true, Zone.Graveyard)]
    [InlineData(true, false, Zone.Library)]
    [InlineData(false, true, Zone.Library)]
    public void Cynical_Loner_evades_glimmers_and_buries_a_card_if_it_survived_an_attack(bool tapped, bool yes, Zone zone)
    {
        var game = Start(new Do("Ox", yes: yes));
        var ox = Deck(game, "Forest Ox:3")[1];
        var (glimmer, foe) = (Foe(game, 1, 1, "Glim", "Glimmer"), Foe(game));
        var it = Play(game, "Cynical Loner", "{1}{B}");
        Declare(game, tapped ? [it] : [Mine(game)]);
        if (tapped) Assert.Equal("", Blocks(game, (glimmer, it)));
        if (tapped && !yes) Assert.Equal("Foe", Blocks(game, (foe, it)));
        Go(game, Step.Main2);
        Assert.Equal((zone, tapped && yes), (In(game, ox), Shuffled(game)));
    }

    [Theory]
    [InlineData("Glimmer", true, 1, "")]
    [InlineData("Bear", true, 0, "1/1 White Creature Enchantment Glimmer")]
    [InlineData("Glimmer", false, 0, "")]
    [InlineData("Bear", false, 0, "")]
    public void Glimmer_Seeker_draws_beside_a_glimmer_and_makes_one_otherwise(string type, bool tapped, int drawn, string made)
    {
        var game = Start();
        Mine(game, type: type);
        if (type == "Bear") Foe(game, type: "Glimmer");
        var it = Play(game, "Glimmer Seeker", "{2}{W}");
        Tire(game, it);
        game.Emit(new StepBegan(Step.Main2, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        if (!tapped) game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal((drawn, made), (Hand(game), Made(game)));
        if (!tapped) return;
        game.Emit(new Untapped(it));
        Begin(game, Step.Main2);
        Assert.Equal((drawn, made), (Hand(game), Made(game)));
    }

    [Theory]
    [InlineData("Ox:3", "Ox:3", 2)]
    [InlineData("Forest", "Rune:1:Instant", 1)]
    [InlineData("Forest", "Plains", 0)]
    public void Cutthroat_Negotiator_makes_a_tapped_treasure_for_each_nonland_card_on_top(string mine, string theirs, int treasures)
    {
        var game = Start();
        var tops = new[] { Deck(game, mine)[0], Deck(game, theirs, P1)[0] };
        var it = Play(game, "Cutthroat Negotiator", "{2}{U}{R}");
        Declare(game, it);
        Assert.Equal((treasures, 0, "Hand,Hand", "1-0", "1-0"), (On(game, "Treasure"), On(game, "Treasure", P1), Zones(game, tops), Flow(game), Flow(game, P1)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("Ox:3", "Ox:3", 2)]
    [InlineData("Forest", "Ox:3", 1)]
    [InlineData("Forest", "Plains", 0)]
    public void Woodvine_Elemental_strengthens_your_attackers_for_each_nonland_card_on_top(string mine, string theirs, int bonus)
    {
        var game = Start();
        Deck(game, mine);
        Deck(game, theirs, P1);
        var (with, home) = (Mine(game), Mine(game, name: "Home"));
        var it = Play(game, "Woodvine Elemental", "{4}{G}{W}");
        Declare(game, it, with);
        Assert.Equal(($"{4 + bonus}/{4 + bonus}", $"{2 + bonus}/{2 + bonus}", "2/2", true), (PT(game, it), PT(game, with), PT(game, home), Has(game, it, "Trample")));
        Assert.Equal(("1-0", "1-0"), (Flow(game), Flow(game, P1)));
        Turn(game, P1);
        Assert.Equal(("4/4", "2/2"), (PT(game, it), PT(game, with)));
    }

    [Theory]
    [InlineData("Ox:3", "Ox:3", 2)]
    [InlineData("Ox:3", "Plains", 1)]
    [InlineData("Forest", "Plains", 0)]
    public void Selvalas_Enforcer_grows_for_each_nonland_card_on_top(string mine, string theirs, int counters)
    {
        var game = Start();
        Deck(game, mine);
        Deck(game, theirs, P1);
        var it = Play(game, "Selvala's Enforcer", "{3}{G}");
        Assert.Equal((counters, "1-0", "1-0"), (Counters(game, it), Flow(game), Flow(game, P1)));
    }

    [Theory]
    [InlineData("Artifact+Creature Instant Land", "4/2", true)]
    [InlineData("Artifact+Creature Instant Artifact", "2/2", false)]
    public void Hand_That_Feeds_grows_at_four_types_among_cards_in_your_graveyard(string grave, string size, bool menace)
    {
        var game = Start();
        foreach (var types in grave.Split(' ')) Grave(game, Thing("Card", "{1}", types.Split('+')));
        Grave(game, Thing("Card", "{1}", "Sorcery"), P1);
        var it = Play(game, "Hand That Feeds", "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
        Declare(game, it);
        Assert.Equal((size, menace), (PT(game, it), Has(game, it, "Menace")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData("{R}", "Fire ", 1)]
    [InlineData("{2}{R}", "Fira ", 2)]
    [InlineData("{5}{R}", "Firaga ", 3)]
    public void Fire_Magic_hurts_each_creature_by_the_tier_paid(string mana, string tier, int damage)
    {
        var game = Start(new Do(says: $"{damage} damage"));
        var (mine, foe) = (Mine(game, 1, 5), Foe(game, 1, 5));
        As(game, "Fire Magic", mana);
        Assert.Equal((damage, damage, "20:20"), (Damage(game, mine), Damage(game, foe), Lives(game)));
        var options = Of(game).Asked.OfType<ChooseOne>().SelectMany(x => x.Options).ToList();
        if (damage > 1) Assert.Contains(options, x => x.Contains(tier.Trim(), StringComparison.OrdinalIgnoreCase));
        Assert.Equal(damage < 3, !options.Any(x => x.Contains("3 damage")));
    }

    [Fact]
    public void Kutzils_Flanker_grows_for_each_creature_that_left_under_your_control()
    {
        var game = Start(new Do(says: "counter"));
        Dies(game, Mine(game));
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        game.MoveToZone(Mine(game), Zone.Exile);
        var taken = Foe(game, name: "Taken");
        game.Emit(new ControlChanged(taken, P0));
        game.MoveToZone(taken, Zone.Hand);
        Settle(game);
        Assert.Equal(4, Counters(game, Play(game, "Kutzil's Flanker", "{2}{W}")));
        Turn(game, P1);
        Assert.Equal(0, Counters(game, As(game, "Kutzil's Flanker", "{2}{W}")));
    }

    [Theory]
    [InlineData("life", "22:20", "2", 2, 1)]
    [InlineData("graveyard", "20:20", "", 2, 0)]
    public void Kutzils_Flanker_gains_life_and_scries_or_exiles_a_graveyard(string mode, string lives, string scried, int mine, int theirs)
    {
        var game = Start(new Do("P1", says: mode));
        Grave(game, Trick());
        Grave(game, Trick());
        Grave(game, Trick(), P1);
        Play(game, "Kutzil's Flanker", "{2}{W}");
        Assert.Equal((lives, scried, mine, theirs), (Lives(game), Scried(game), game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("create", 1, "1,1,1,1")]
    [InlineData("counter", 0, "2,2,1,1")]
    public void SOLDIER_Military_Program_makes_a_soldier_or_strengthens_two(string mode, int made, string powers)
    {
        var game = Start(new Do("A|B|Foe", says: mode));
        var all = new[] { Mine(game, 1, 1, "A", "Soldier"), Mine(game, 1, 1, "B", "Soldier"), Mine(game, 1, 1, "C"), Foe(game, 1, 1, type: "Soldier") };
        Play(game, "SOLDIER Military Program", "{2}{W}");
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((made, powers), (Tokens(game).Count, string.Join(",", all.Select(x => Now(game, x).Power))));
        if (made == 1) Assert.Equal("1/1 White Creature Soldier", Made(game));
    }

    [Theory]
    [InlineData("turtle", "2/4 Green Creature Turtle", "Hexproof")]
    [InlineData("spider", "2/6 Green Creature Spider", "Reach")]
    [InlineData("elephant", "4/4 Green Creature Elephant", "Trample")]
    public void Wild_Shape_gives_your_creature_the_form_chosen(string form, string looks, string keyword)
    {
        var game = Start(new Do("Foe|Mine", says: form));
        Foe(game);
        var mine = Mine(game, keywords: "Flying", type: "Bear Druid");
        Count(game, mine, "+1/+1", 1);
        Play(game, "Wild Shape", "{G}");
        Assert.Equal((looks, $"Flying,{keyword}"), (Looks(game, mine), All(game, mine, "Flying", "Hexproof", "Reach", "Trample")));
        Turn(game, P1);
        Assert.Equal(("3/3 Green Creature Bear Druid", "Flying"), (Looks(game, mine), All(game, mine, "Flying", "Hexproof", "Reach", "Trample")));
    }

    [Theory]
    [InlineData("gain", 20, 13, "21:", false, true)]
    [InlineData("gain", 12, 14, "13:15", false, false)]
    [InlineData("gains", 13, 12, ":13", true, false)]
    [InlineData("loses 1", 20, 13, "19:", false, true)]
    [InlineData("loses 1", 14, 15, "13:14", false, false)]
    public void Triskaidekaphobia_kills_at_exactly_13_before_all_gain_or_lose_a_life(string mode, int mine, int theirs, string lives, bool lost, bool won)
    {
        var game = Start(new Do(says: mode == "gain" ? "gains" : mode));
        Play(game, "Triskaidekaphobia", "{3}{B}");
        Gain(game, mine - 20);
        Gain(game, theirs - 20, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal($"{mine}:{theirs}", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lost, won), (game.P0().Lost, game.P1().Lost));
        var (left, right) = (lives.Split(':')[0], lives.Split(':')[1]);
        if (left != "" && !won) Assert.Equal(left, $"{Life(game)}");
        if (right != "" && !lost) Assert.Equal(right, $"{Life(game, P1)}");
    }

    [Theory]
    [InlineData("3/3", "3/3 Colorless Artifact Creature Shapeshifter", "")]
    [InlineData("2/2", "2/2 Colorless Artifact Creature Shapeshifter", "Flying")]
    [InlineData("1/6", "1/6 Colorless Artifact Creature Shapeshifter Wall", "Defender")]
    public void Primal_Clay_enters_in_the_shape_chosen(string shape, string looks, string keyword)
    {
        var game = Start(new Do(says: shape));
        var it = Play(game, "Primal Clay", "{4}");
        Assert.Equal((looks, keyword), (Looks(game, it), All(game, it, "Flying", "Defender")));
        Turn(game, P1);
        Assert.Equal(looks, Looks(game, it));
    }

    [Theory]
    [InlineData("5/1")]
    [InlineData("1/5")]
    public void Aquamorph_Entity_is_5_1_or_1_5_as_it_enters_or_is_turned_up(string size)
    {
        var game = Start(new Do(says: size));
        Assert.Equal(size, PT(game, Play(game, "Aquamorph Entity", "{2}{U}{U}")));
        var down = As(game, "Aquamorph Entity", "{3}", "face down");
        Assert.Equal("2/2", PT(game, down));
        Assert.Null(Turning(game, down, "{2}{R}"));
        game.Take(Turning(game, down, "{2}{U}"), P0);
        Settle(game);
        Assert.Equal((size, 2), (PT(game, down), Of(game).Asked.OfType<ChooseOne>().Count()));
        Turn(game, P1);
        Assert.Equal(size, PT(game, down));
    }

    [Fact]
    public void Null_Chamber_forbids_the_names_you_and_your_opponent_chose_to_both()
    {
        var game = Start();
        game.CardNamed = Named;
        var (shock, opt, theirs, land, other) = (Held(game, "Shock"), Held(game, "Opt"), Held(game, "Shock", P1), Held(game, "Mutavault"), Held(game, "Wasteland"));
        bool Lands(ObjectId card) { game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == card); }
        Of(game).Says = (_, x) => x is ChooseOne { Prompt: var p } && p.Contains("name", StringComparison.OrdinalIgnoreCase) ? new DecisionResponse(Text: "Shock") : null;
        Of(game, P1).Says = (_, x) => x is ChooseOne { Prompt: var p } && p.Contains("name", StringComparison.OrdinalIgnoreCase) ? new DecisionResponse(Text: "Mutavault") : null;
        Assert.True(CanCast(game, shock) && Lands(land));
        var it = Play(game, "Null Chamber", "{3}{W}");
        Assert.Equal((false, true, false, false, true), (CanCast(game, shock), CanCast(game, opt), CanCast(game, theirs, P1), Lands(land), Lands(other)));
        Assert.Contains("World", game.State.Object(it).Card.Supertypes);
        game.MoveToZone(it, Zone.Graveyard);
        Assert.True(CanCast(game, shock) && Lands(land));
    }

    [Theory]
    [InlineData(true, "3/3 Green Creature Beast", "3/3 White Creature Beast Zombie")]
    [InlineData(false, "", "")]
    public void Vizier_of_Many_Faces_copies_a_creature_and_embalmed_is_a_white_zombie_without_mana_cost(bool yes, string first, string token)
    {
        var game = Start(new Do("Beast", yes: yes));
        var beast = Foe(game, 3, 3, "Beast", "Beast", "{4}{G}", "Trample");
        Count(game, beast, "+1/+1", 2);
        var it = Play(game, "Vizier of Many Faces", "{2}{U}{U}");
        if (yes)
        {
            Assert.Equal((first, 5, true), (Looks(game, it), Characteristics.AsCopied(game.State, game.State.Object(it)).ManaValue, Has(game, it, "Trample")));
            Dies(game, it);
        }
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pay(game, it, "{3}{U}{U}");
        Assert.Equal((Zone.Exile, token), (In(game, it), Made(game)));
        if (!yes) return;
        var made = Tokens(game).Single();
        Assert.Equal((0, true), (Characteristics.AsCopied(game.State, made).ManaValue, Has(game, made.Id, "Trample")));
    }

    [Theory]
    [InlineData("hand", true, false)]
    [InlineData("hand", false, true)]
    [InlineData("play", true, false)]
    [InlineData("none", true, true)]
    [InlineData("theirs", true, true)]
    public void Theorists_Sanctum_enters_untapped_if_you_behold_a_Jace_and_empowers_Jace(string jace, bool yes, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        if (jace == "hand") Held(game, "Jace Beleren");
        if (jace is "play" or "theirs") Walker(game, owner: jace == "play" ? P0 : P1, subtype: "Jace");
        if (jace == "none") Held(game, "Gideon Jura");
        var it = PlayLand(game, "Theorist's Sanctum");
        Assert.Equal(tapped, Tapped(game, it));
        Assert.Equal("U", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{U}{T}");
        var token = Tokens(game).Single();
        Assert.Equal(("Blue Planeswalker Jace", 2), (Looks(game, token.Id), Counters(game, token.Id, "loyalty")));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal(4, Counters(game, Tokens(game).Single().Id, "loyalty"));
    }

    [Fact]
    public void Alhammarret_forbids_your_opponent_the_nonland_card_you_name_of_their_hand()
    {
        var game = Start(new Do(says: "Shock"));
        var (shock, opt, late, mine) = (Held(game, "Shock", P1), Held(game, "Opt", P1), Held(game, "Plains", P1), Held(game, "Shock"));
        var it = Play(game, "Alhammarret, High Arbiter", "{5}{U}{U}");
        Assert.Equal(("Opt,Shock", true), (string.Join(",", Of(game).Asked.OfType<ChooseOne>().Single().Options.Order()), Has(game, it, "Flying")));
        Assert.Equal((false, true, true), (CanCast(game, shock, P1), CanCast(game, opt, P1), CanCast(game, mine)));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.True(CanCast(game, shock, P1));
    }

    [Fact]
    public void Thunderous_Velocipede_gives_other_vehicles_and_creatures_one_counter_or_three()
    {
        var game = Start();
        var it = Play(game, "Thunderous Velocipede", "{1}{G}{G}");
        Assert.Equal(0, Counters(game, it));
        var all = new[] { Mine(game, cost: "{4}"), Mine(game, cost: "{5}"), Put(game, Thing("Car", "{6}", "Artifact") with { Subtypes = ["Vehicle"] }, P0), Stone(game), Foe(game, cost: "{5}") };
        Settle(game);
        Assert.Equal("1,3,3,0,0", string.Join(",", all.Select(x => Counters(game, x))));
        Cast(game, "Raise the Alarm");
        Assert.All(Tokens(game), x => Assert.Equal(1, Counters(game, x.Id)));
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        Use(game, it, "crew");
        Assert.Equal(("5/5", true, "Creature"), (PT(game, it), Has(game, it, "Trample"), Now(game, it).Types.Single(x => x == "Creature")));
    }

    [Theory]
    [InlineData("hand", true, 1)]
    [InlineData("hand", false, 0)]
    [InlineData("play", true, 1)]
    [InlineData("gone", true, 1)]
    [InlineData("theirs", true, 0)]
    [InlineData("late", true, 0)]
    public void Scaleguard_Sentinels_enter_with_a_counter_for_a_dragon_revealed_or_controlled_as_cast(string dragon, bool yes, int counters)
    {
        var game = Start(new Do(yes: yes));
        var drake = Body("Drake", type: "Dragon");
        if (dragon == "hand") Held(game, drake);
        ObjectId? held = dragon is "play" or "gone" ? Put(game, drake, P0) : dragon == "theirs" ? Put(game, drake, P1) : null;
        var it = As(game, "Scaleguard Sentinels", "{G}{G}", settle: false);
        if (dragon == "gone") game.MoveToZone(held.Value, Zone.Graveyard);
        if (dragon == "late") Put(game, drake, P0);
        Settle(game);
        Assert.Equal((counters, $"{2 + counters}/{3 + counters}"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("A|B", "5/5")]
    [InlineData("", null)]
    public void Dracoplasm_takes_the_power_and_toughness_of_the_creatures_sacrificed(string sacrificed, string size)
    {
        var game = Start(new Do(sacrificed, few: true));
        var all = new[] { Mine(game, 3, 1, "A"), Mine(game, 1, 3, "B"), Mine(game, 7, 7, "C"), Foe(game) };
        Count(game, all[0], "+1/+1", 1);
        if (sacrificed == "") Say(game, "sacrifice", "");
        var it = Play(game, "Dracoplasm", "{U}{R}");
        Assert.Equal((size is null ? Zone.Graveyard : Zone.Battlefield, size is null ? 4 : 2), (In(game, it), game.State.Battlefield.Count(x => x.Id != it)));
        if (size is null) return;
        Assert.Equal((size, true, "Graveyard,Graveyard"), (PT(game, it), Has(game, it, "Flying"), Zones(game, all[..2])));
        Pay(game, it, "{R}");
        Assert.Equal("6/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData("{G}", 3, true)]
    [InlineData("{2}{G}", 1, true)]
    [InlineData("{3}{G}", 0, false)]
    [InlineData("{5}{G}", 0, false)]
    public void Slumbering_Trudge_sleeps_for_three_turns_less_X(string mana, int stun, bool tapped)
    {
        var game = Start();
        var it = As(game, "Slumbering Trudge", mana);
        Assert.Equal((stun, tapped, "6/6"), (Counters(game, it, "stun"), Tapped(game, it), PT(game, it)));
        if (stun != 1) return;
        Turn(game, P0, Step.Untap);
        Assert.Equal((0, true), (Counters(game, it, "stun"), Tapped(game, it)));
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Bioessence_Hydra_counts_loyalty_and_grows_with_it()
    {
        var game = Start();
        var (one, two, theirs) = (Walker(game, 3), Walker(game, 2, name: "Second", subtype: "Jace"), Walker(game, 7, P1));
        var it = Play(game, "Bioessence Hydra", "{3}{G}{U}");
        Assert.Equal((5, "9/9", true), (Counters(game, it), PT(game, it), Has(game, it, "Trample")));
        Count(game, one, "loyalty", 2);
        Assert.Equal(7, Counters(game, it));
        Count(game, one, "loyalty", -3);
        Count(game, theirs, "loyalty", 1);
        Count(game, two, "charge", 1);
        Assert.Equal(7, Counters(game, it));
        var jace = As(game, "Jace Beleren", "{1}{U}{U}");
        Assert.Equal((3, 10), (Counters(game, jace, "loyalty"), Counters(game, it)));
    }

    [Fact]
    public void Callous_Sell_Sword_counts_your_dead_and_Burn_Together_sacrifices_what_it_uses()
    {
        var game = Start(new Do("Mine|P1"));
        var mine = Mine(game, 3, 3);
        Dies(game, Token(game));
        Dies(game, Foe(game));
        var card = Held(game, "Callous Sell-Sword // Burn Together");
        Pool(game, "{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal(("20:17", "Graveyard,Exile"), (Lives(game), Zones(game, mine, card)));
        As(game, card, "{1}{B}");
        Assert.Equal((2, "4/4"), (Counters(game, card), PT(game, card)));
    }

    [Fact]
    public void Unbreathing_Horde_counts_zombies_and_loses_one_counter_for_damage_however_much()
    {
        var game = Start();
        Mine(game, type: "Zombie");
        Foe(game, type: "Zombie");
        foreach (var x in new[] { 1, 2 }) Grave(game, Body("Dead", type: "Zombie"));
        Grave(game, Body("Bear"));
        Grave(game, Body("Dead", type: "Zombie"), P1);
        var it = Play(game, "Unbreathing Horde", "{2}{B}");
        Assert.Equal((3, "3/3"), (Counters(game, it), PT(game, it)));
        var foes = new[] { Foe(game, 5, 5, "One"), Foe(game, 1, 6, "Two") };
        Hit(game, foes[0], it, 5);
        Assert.Equal((2, 0), (Counters(game, it), Damage(game, it)));
        Fight(game, [it], (foes[0], it), (foes[1], it));
        Assert.Equal((1, 0, Zone.Battlefield), (Counters(game, it), Damage(game, it), In(game, it)));
    }

    [Fact]
    public void Embodiment_of_Agonies_counts_the_different_mana_costs_of_nonland_cards()
    {
        var game = Start();
        foreach (var cost in new[] { "{2}{B}", "{1}{B}{B}", "{2}{B}", "{0}", "{B/R}", "{B}" }) Grave(game, Trick(cost));
        Grave(game, "Ancestral Vision");
        Grave(game, "Forest");
        Grave(game, Trick("{9}"), P1);
        var it = Play(game, "Embodiment of Agonies", "{1}{B}{B}");
        Assert.Equal((5, "5/5", "Flying,Deathtouch"), (Counters(game, it), PT(game, it), All(game, it, "Flying", "Deathtouch")));
    }

    [Theory]
    [InlineData("{0}", 0)]
    [InlineData("{2}", 1)]
    [InlineData("{6}", 3)]
    public void Everflowing_Chalice_has_a_counter_and_makes_a_mana_for_each_kick(string mana, int kicks)
    {
        var game = Start();
        var it = As(game, "Everflowing Chalice", mana);
        Assert.Equal(kicks, Counters(game, it, "charge"));
        if (kicks > 0) Assert.Equal(new string('C', kicks), Makes(game, it));
    }

    [Theory]
    [InlineData("A|B|C", 9)]
    [InlineData("A|B", 4)]
    [InlineData("A", 1)]
    public void Thromok_devours_to_the_square(string devoured, int counters)
    {
        var game = Start();
        Say(game, "Sacrifice", devoured);
        var all = new[] { Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, name: "C"), Foe(game) };
        var it = Play(game, "Thromok the Insatiable", "{3}{R}{G}");
        Assert.Equal((counters, $"{counters}/{counters}", 5 - devoured.Split('|').Length), (Counters(game, it), PT(game, it), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData("{R}", "P0", "20:17", 0)]
    [InlineData("{G}", "P0", "20:20", 0)]
    [InlineData("{R}", "Mine", "20:17", 0)]
    [InlineData("{R}", "P1", "17:20", 0)]
    public void Honorable_Passage_prevents_a_sources_next_damage_to_its_target_and_returns_a_red_ones(string cost, string target, string lives, int damage)
    {
        var game = Start();
        var (foe, mine) = (Foe(game, cost: cost), Mine(game));
        Foe(game, name: "Other", cost: "{R}");
        Say(game, "source", "Foe");
        Shot(game, "Honorable Passage", "{1}{W}", target);
        if (target == "Mine") Hit(game, foe, mine, 3); else Hit(game, foe, P0, 3);
        Assert.Equal((lives, damage), (Lives(game), Damage(game, mine)));
        Hit(game, foe, P0, 1);
        Assert.Equal(int.Parse(lives.Split(':')[0]) - 1, Life(game));
    }

    [Theory]
    [InlineData("{B}", "21:18")]
    [InlineData("{R}", "20:18")]
    public void Shadowbane_prevents_a_sources_next_damage_to_you_or_yours_and_gains_life_for_a_black_one(string cost, string lives)
    {
        var game = Start();
        var mine = Mine(game, 1, 2);
        var foe = Foe(game, cost: cost);
        Foe(game, name: "Other", cost: "{B}");
        Say(game, "source", "Foe");
        As(game, "Shadowbane", "{1}{W}");
        Hit(game, foe, P1, 2);
        Hit(game, foe, mine, 1);
        Assert.Equal((lives, 0), (Lives(game), Damage(game, mine)));
        Hit(game, foe, mine, 1);
        Assert.Equal((lives, 1), (Lives(game), Damage(game, mine)));
    }

    [Fact]
    public void Shadowbane_prevents_one_wave_of_damage_to_you_and_two_creatures()
    {
        var game = Start();
        var all = new[] { Mine(game, 1, 5), Mine(game, 1, 5, "Other"), Foe(game, 1, 5, "Theirs") };
        var foe = Put(game, "Pestilence", P1);
        Say(game, "source", "Pestilence");
        As(game, "Shadowbane", "{1}{W}");
        Pool(game, "{B}", P1);
        game.Take(Abilities(game, foe, P1).First(), P1);
        Settle(game);
        Assert.Equal(("23:19", "0,0,1"), (Lives(game), string.Join(",", all.Select(x => Damage(game, x)))));
    }

    [Fact]
    public void New_Way_Forward_returns_the_damage_and_draws_as_many_cards()
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game, 1, 5));
        Foe(game, name: "Other");
        Say(game, "source", "Foe");
        As(game, "New Way Forward", "{2}{U}{R}{W}");
        Hit(game, foe, mine, 1);
        Assert.Equal(("20:20", 1), (Lives(game), Damage(game, mine)));
        Hit(game, foe, P0, 3);
        Assert.Equal(("20:17", "3-0"), (Lives(game), Flow(game)));
        Hit(game, foe, P0, 2);
        Assert.Equal(("18:17", "3-0"), (Lives(game), Flow(game)));
    }

    [Fact]
    public void Raphael_doubles_the_damage_of_your_creatures_with_counters()
    {
        var game = Start(new Do("Mine"));
        var (mine, plain, foe) = (Mine(game), Mine(game, name: "Plain"), Foe(game, 2, 20));
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Raphael, the Muscle", "{4}{R}");
        var mutagen = Tokens(game).Single();
        Assert.Equal("Mutagen", mutagen.Card.Name);
        Hit(game, mine, P1, 2);
        Assert.Equal(18, Life(game, P1));
        Pay(game, mutagen.Id, "{1}{T}");
        Assert.Equal((1, 1), (Counters(game, mine), On(game, "Mine")));
        Assert.Empty(Tokens(game));
        Hit(game, mine, P1, 2);
        Hit(game, plain, P1, 2);
        Hit(game, it, P1, 1);
        Hit(game, foe, P0, 3);
        Assert.Equal("17:11", Lives(game));
        Count(game, it, "charge", 1);
        Fight(game, [mine, it], (foe, it));
        Assert.Equal((5, 8), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData(1, 4, 6)]
    [InlineData(2, 8, 12)]
    public void Inquisitors_Flail_doubles_combat_damage_by_and_to_the_equipped_creature(int flails, int dealt, int taken)
    {
        var game = Start(new Do("Mine"));
        var (mine, plain, foe, other) = (Mine(game, 2, 20), Mine(game, 2, 20, "Plain"), Foe(game, 3, 20), Foe(game, 3, 20, "Other"));
        for (var i = 0; i < flails; i++) Pay(game, Play(game, "Inquisitor's Flail", "{2}"), "{2}", "equip");
        Fight(game, [mine, plain], (foe, mine), (other, plain));
        Assert.Equal((dealt, taken, 2, 3), (Damage(game, foe), Damage(game, mine), Damage(game, other), Damage(game, plain)));
        Hit(game, mine, P1, 2, combat: false);
        Hit(game, foe, mine, 1);
        Assert.Equal((18, taken + 1), (Life(game, P1), Damage(game, mine)));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine]);
        Assert.Equal(18 - dealt, Life(game, P1));
    }

    [Theory]
    [InlineData(true, "Foe,Foe", "Foe,Foe,Soldier,Soldier")]
    [InlineData(false, "Soldier,Soldier", "Soldier,Soldier,Soldier,Soldier")]
    public void Esix_may_make_the_first_tokens_of_your_turn_copies_of_another_creature(bool yes, string first, string both)
    {
        var game = Start(new Do("Foe", yes: yes));
        Foe(game, 3, 3);
        Mine(game);
        var it = Play(game, "Esix, Fractal Bloom", "{4}{G}{U}");
        Cast(game, "Raise the Alarm");
        Assert.Equal((first, true), (Names(game), Has(game, it, "Flying")));
        if (yes) Assert.Equal(("Foe,Mine", "3/3"), (Offer(game, "copies"), PT(game, Tokens(game)[0].Id)));
        Say(game, "instead", "yes");
        Cast(game, "Raise the Alarm");
        Assert.Equal(both, Names(game));
        Turn(game, P1);
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((6, "Soldier,Soldier"), (Tokens(game).Count, Names(game, P1)));
        Turn(game, P0);
        Cast(game, "Raise the Alarm");
        Assert.Equal(yes ? 4 : 2, On(game, "Foe"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mirrormind_Crown_may_make_the_first_tokens_of_each_turn_copies_of_its_bearer(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game, 3, 3);
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Mirrormind Crown", "{4}");
        Cast(game, "Raise the Alarm");
        Assert.Equal((2, 1), (On(game, "Soldier"), On(game, "Mine")));
        Turn(game, P1);
        Turn(game, P0);
        Pay(game, it, "{2}", "equip");
        Cast(game, "Raise the Alarm");
        Assert.Equal(yes ? (2, 3) : (4, 1), (On(game, "Soldier"), On(game, "Mine")));
        if (yes) Assert.Equal("3/3", PT(game, Tokens(game).First(x => x.Card.Name == "Mine").Id));
        Cast(game, "Raise the Alarm");
        Assert.Equal(yes ? (4, 3) : (6, 1), (On(game, "Soldier"), On(game, "Mine")));
        Turn(game, P1);
        Cast(game, "Raise the Alarm");
        Assert.Equal(yes ? (4, 5) : (8, 1), (On(game, "Soldier"), On(game, "Mine")));
    }

    [Theory]
    [InlineData(true, 20, "0-0", "20:16", 2)]
    [InlineData(false, 20, "2-0", "20:20", 0)]
    [InlineData(true, 3, "1-0", "20:1", 1)]
    public void Zurs_Weirding_lets_the_other_player_pay_2_life_to_bury_each_card_drawn(bool pays, int life, string flow, string lives, int buried)
    {
        var game = Start(new Do(), new Do(yes: pays));
        Play(game, "Zur's Weirding", "{3}{U}");
        Gain(game, life - 20, P1);
        Deck(game, "Ox:3 Rat:2");
        Draws(game, 2);
        Assert.Equal((flow, lives, buried, 38 + 2), (Flow(game), Lives(game), game.P0().Graveyard.Count, Library(game)));
        Assert.Equal(2 - buried, Hand(game));
        Say(game, "life", "no");
        Draws(game, 1, P1);
        Assert.Equal((1, 20), (Hand(game, P1), Life(game)));
        Of(game).Picks.Clear();
        Draws(game, 1, P1);
        Assert.Equal((1, 18, 1), (Hand(game, P1), Life(game), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Zurs_Weirding_has_all_play_with_their_hands_revealed()
    {
        var game = Start();
        var (mine, theirs) = (Held(game, "Shock"), Held(game, "Opt", P1));
        bool Seen(ObjectId card, PlayerId by) => !HiddenInformation.Hidden(game.State, by).Contains(card);
        Assert.False(Seen(mine, P1) || Seen(theirs, P0));
        Play(game, "Zur's Weirding", "{3}{U}");
        Assert.True(Seen(mine, P1) && Seen(theirs, P0));
    }

    [Fact]
    public void Doc_Samson_adds_one_to_each_kind_of_counter_you_put_on_your_permanents()
    {
        var game = Start(new Do("Mine", says: "Red"), new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Doc Samson, Super Psychiatrist", "{4}{G}");
        Cast(game, "Battlegrowth");
        Assert.Equal(2, Counters(game, mine));
        Cast(game, "Unexpected Fangs");
        Assert.Equal((4, 2), (Counters(game, mine), Counters(game, mine, "lifelink")));
        Say(game, "target", "Foe");
        Cast(game, "Battlegrowth");
        Cast(game, "Battlegrowth", P1);
        Assert.Equal((1, 5), (Counters(game, foe), Counters(game, mine)));
        Of(game).Picks.Clear();
        Assert.Equal("RRR", Makes(game, it));
        Say(game, "target", "Doc Samson, Super Psychiatrist");
        Cast(game, "Battlegrowth");
        game.Emit(new Untapped(it));
        Assert.Equal("RRRRR", Makes(game, it));
    }

    [Fact]
    public void Stridehangar_Automaton_adds_a_thopter_to_artifact_tokens_made_under_your_control()
    {
        var game = Start();
        Play(game, "Stridehangar Automaton", "{3}");
        Cast(game, "Raise the Alarm");
        Assert.DoesNotContain("Thopter", Made(game));
        Cast(game, "Servo Exhibition");
        Assert.Equal((2, 1), (On(game, "Servo"), On(game, "Thopter")));
        var thopter = Tokens(game).Single(x => x.Card.Name == "Thopter").Id;
        Assert.Equal(("2/2 Colorless Artifact Creature Thopter", true), (Looks(game, thopter), Has(game, thopter, "Flying")));
        Cast(game, "Deduce");
        Assert.Equal((1, 2), (On(game, "Clue"), On(game, "Thopter")));
        Turn(game, P1);
        Cast(game, "Servo Exhibition", P1);
        Assert.Equal((2, 2, 0), (On(game, "Servo", P1), On(game, "Thopter"), On(game, "Thopter", P1)));
    }

    [Fact]
    public void Queen_Allenal_adds_a_soldier_to_creature_tokens_made_under_your_control()
    {
        var game = Start();
        var it = Play(game, "Queen Allenal of Ruadach", "{G}{W}{W}");
        Mine(game);
        Foe(game);
        Assert.Equal("2/2", PT(game, it));
        Cast(game, "Dragon Fodder");
        Assert.Equal("1/1 Red Creature Goblin, 1/1 Red Creature Goblin, 1/1 White Creature Soldier", Made(game));
        Assert.Equal("5/5", PT(game, it));
        Cast(game, "Deduce");
        Assert.Equal((1, 1), (On(game, "Clue"), On(game, "Soldier")));
        Turn(game, P1);
        Cast(game, "Dragon Fodder", P1);
        Assert.Equal((4, 2), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(true, true, Zone.Battlefield)]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, true, Zone.Graveyard)]
    public void Mox_Diamond_needs_a_land_card_discarded(bool land, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var (forest, trick) = (Held(game, land ? "Forest" : "Opt"), Held(game, Trick()));
        var it = As(game, "Mox Diamond", "{0}");
        Assert.Equal((zone, zone == Zone.Battlefield ? Zone.Graveyard : Zone.Hand, Zone.Hand), (In(game, it), In(game, forest), In(game, trick)));
        Assert.Equal(zone == Zone.Battlefield, game.Log.OfType<Discarded>().Any());
        if (zone == Zone.Battlefield) Assert.Equal("BGRUW", TapsFor(game, it));
    }

    [Fact]
    public void Kalitas_exiles_an_opponents_dying_nontoken_creatures_for_zombies_and_feeds_on_them()
    {
        var game = Start();
        var it = Play(game, "Kalitas, Traitor of Ghet", "{2}{B}{B}");
        var (foe, mine) = (Foe(game), Mine(game));
        Dies(game, Token(game, P1));
        Dies(game, mine);
        Assert.Equal(("", Zone.Graveyard), (Made(game), In(game, mine)));
        Dies(game, foe);
        Assert.Equal((Zone.Exile, "2/2 Black Creature Zombie", true), (In(game, foe), Made(game), Has(game, it, "Lifelink")));
        Mine(game, name: "Vamp", type: "Vampire");
        Say(game, "sacrifice", "Zombie");
        Pay(game, it, "{2}{B}");
        Assert.Equal((2, 0), (Counters(game, it), Tokens(game).Count));
        Of(game).Picks.Clear();
        Pay(game, it, "{2}{B}");
        Assert.Equal((4, 0), (Counters(game, it), On(game, "Vamp")));
        Mine(game);
        Assert.False(Offered(game, it, "{2}{B}"));
    }

    [Fact]
    public void Ravenous_Slime_eats_an_opponents_dying_creatures_and_the_weak_cant_block_it()
    {
        var game = Start();
        var it = Play(game, "Ravenous Slime", "{2}{G}");
        var (foe, weak, mine) = (Foe(game, 3, 3), Foe(game, 2, 2, "Weak"), Mine(game));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (weak, it)));
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        game.Emit(new CombatEnded());
        Count(game, foe, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal((Zone.Exile, 4), (In(game, foe), Counters(game, it)));
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, 4), (In(game, mine), Counters(game, it)));
        Dies(game, Token(game, P1));
        Dies(game, Stone(game, P1));
        Assert.Equal((5, 1), (Counters(game, it), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Purity_turns_noncombat_damage_to_you_into_life_and_goes_back_to_the_library()
    {
        var game = Start();
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 1, 5));
        var it = Play(game, "Purity", "{3}{W}{W}{W}");
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal((23, true), (Life(game), Has(game, it, "Flying")));
        Hit(game, foe, mine, 1);
        Hit(game, foe, P1, 1, combat: false);
        Hit(game, foe, P0, 2);
        Assert.Equal(("21:19", 1), (Lives(game), Damage(game, mine)));
        var held = Held(game, "Purity");
        game.MoveToZone(held, Zone.Graveyard);
        Dies(game, it);
        Assert.Equal(("Library,Library", true), (Zones(game, it, held), Shuffled(game)));
    }

    [Fact]
    public void Underrealm_Lich_replaces_each_draw_by_the_best_of_three_and_pays_life_to_live()
    {
        var game = Start();
        Deck(game, "A:1 B:2 C:3 D:4 E:5 F:6");
        var it = Play(game, "Underrealm Lich", "{3}{B}{G}");
        Of(game).Says = (state, x) => x is ChooseTargets t && t.Candidates.FirstOrDefault(y => Name(state, y) is "B" or "F") is { Object: not null } best ? DecisionResponse.Of([best]) : null;
        Draws(game, 2);
        Assert.Equal(("B,F", "A,C,D,E", "0-0"), (HandOf(game), GraveOf(game), Flow(game)));
        Draws(game, 1, P1);
        Assert.Equal("1-0", Flow(game, P1));
        Pay(game, it);
        Assert.Equal((16, true, true), (Life(game), Has(game, it, "Indestructible"), Tapped(game, it)));
        Pay(game, it);
        Assert.Equal(12, Life(game));
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Take(2).ToImmutableList()));
        Draws(game, 3);
        Assert.False(game.P0().Lost);
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Theory]
    [InlineData(8, "8/8")]
    [InlineData(7, "3/3")]
    public void Augmenter_Pugilist_is_larger_with_eight_lands(int lands, string size)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, "Forest");
        Put(game, "Forest", P1);
        Tire(game, [.. game.State.Battlefield.Select(x => x.Id)]);
        var it = Play(game, "Augmenter Pugilist // Echoing Equation", "{1}{G}{G}");
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Echoing_Equation_makes_your_other_creatures_nonlegendary_copies_until_end_of_turn()
    {
        var game = Start(new Do("Foe|Chief"));
        var chief = Put(game, Legend("Chief", "{4}{R}", 5, 4, "Giant") with { Keywords = ["Trample"] }, P0);
        Count(game, chief, "+1/+1", 1);
        var (one, two, foe) = (Mine(game), Mine(game, name: "Two"), Foe(game));
        Back(game, "Augmenter Pugilist // Echoing Equation", "{3}{U}{U}");
        Assert.Equal("6/5 Red Creature Giant; 5/4 Red Creature Giant; 5/4 Red Creature Giant; 2/2 Green Creature Bear", string.Join("; ", new[] { chief, one, two, foe }.Select(x => Looks(game, x))));
        Assert.Equal((true, 3), (Has(game, one, "Trample"), game.State.Battlefield.Count(x => x.Controller == P0)));
        var late = Mine(game, name: "Late");
        Settle(game);
        Assert.Equal("2/2", PT(game, late));
        Turn(game, P1);
        Assert.Equal(("2/2", "2/2", "6/5"), (PT(game, one), PT(game, two), PT(game, chief)));
    }

    [Fact]
    public void Flames_of_the_Blood_Hand_cant_be_prevented_and_stops_life_gain_this_turn()
    {
        var game = Start();
        Put(game, "Purity", P1);
        Gain(game, 2, P1);
        Shot(game, "Flames of the Blood Hand", "{2}{R}", "P1");
        Assert.Equal(18, Life(game, P1));
        Gain(game, 3, P1);
        Gain(game, 3);
        Assert.Equal("23:18", Lives(game));
        Turn(game, P1);
        Gain(game, 3, P1);
        Assert.Equal(21, Life(game, P1));
    }

    [Fact]
    public void Flames_of_the_Blood_Hand_stops_the_life_gain_of_a_planeswalkers_controller()
    {
        var game = Start();
        var walker = Walker(game, 6, P1);
        Shot(game, "Flames of the Blood Hand", "{2}{R}", "Walker");
        Gain(game, 3, P1);
        Assert.Equal((2, 20), (Counters(game, walker, "loyalty"), Life(game, P1)));
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Bog Wraith")]
    [InlineData("Boil")]
    public void Magical_Hack_changes_a_basic_land_type_in_a_permanent_or_a_spell(string card)
    {
        var game = Start(new Do(says: card == "Forest" ? "Island" : "Plains"));
        if (card == "Boil")
        {
            var (island, plains) = (Put(game, "Island", P1), Put(game, "Plains", P1));
            As(game, card, "{3}{R}", settle: false);
            Shot(game, "Magical Hack", "{U}", card);
            Assert.Equal("Battlefield,Graveyard", Zones(game, island, plains));
            return;
        }
        var it = Put(game, card);
        Put(game, "Swamp", P1);
        var foe = Foe(game);
        Shot(game, "Magical Hack", "{U}", card);
        Turn(game, P1);
        Turn(game, P0);
        if (card == "Forest")
            Assert.Equal(("U", "Forest", "Island"), (TapsFor(game, it), game.State.Object(it).Card.Name, Now(game, it).Subtypes.Single()));
        else
        {
            Declare(game, it);
            Assert.Equal("Foe", Blocks(game, (foe, it)));
            game.Emit(new CombatEnded());
            Put(game, "Plains", P1);
            Turn(game, P0);
            Declare(game, it);
            Assert.Equal("", Blocks(game, (foe, it)));
        }
    }

    [Fact]
    public void Agadeems_Awakening_returns_one_creature_of_each_mana_value_up_to_X()
    {
        var game = Start();
        var all = new[] { "One:1", "Two:2", "Deux:2", "Three:3", "Four:4" }.Select(x => Grave(game, Creature(x.Split(':')[0], cost: $"{{{x.Split(':')[1]}}}"))).ToList();
        all.Add(Grave(game, Trick("{1}")));
        all.Add(Grave(game, Creature("Theirs", cost: "{1}"), P1));
        Say(game, "target", "Two|Deux|One|Three|Four|Trick|Theirs");
        As(game, "Agadeem's Awakening // Agadeem, the Undercrypt", "{3}{B}{B}{B}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, [.. all]));
    }

    [Theory]
    [InlineData("Agadeem's Awakening // Agadeem, the Undercrypt", "B", true, 17, false)]
    [InlineData("Agadeem's Awakening // Agadeem, the Undercrypt", "B", false, 20, true)]
    [InlineData("Sea Gate Restoration // Sea Gate, Reborn", "U", true, 17, false)]
    [InlineData("Sea Gate Restoration // Sea Gate, Reborn", "U", false, 20, true)]
    [InlineData("Malakir Rebirth // Malakir Mire", "B", true, 20, true)]
    public void Agadeem_the_Undercrypt_and_Sea_Gate_Reborn_enter_tapped_unless_3_life_is_paid_and_Malakir_Mire_always(string card, string color, bool yes, int life, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        var it = LandBack(game, card);
        Assert.Equal((life, tapped), (Life(game), Tapped(game, it)));
        Assert.Equal(color, TapsFor(game, it));
    }

    [Theory]
    [InlineData("{2}{W}{U}", "Stone,Charm", "")]
    [InlineData("{6}{W}{U}", "Big,Charm,Golem,Stone", "4/4")]
    public void Dance_of_the_Manse_returns_artifacts_and_enchantments_as_creatures_from_six(string mana, string back, string size)
    {
        var game = Start(new Do("Stone|Charm|Big|Golem|Aura|Bear"));
        Grave(game, Thing("Stone", "{2}", "Artifact"));
        Grave(game, Thing("Charm", "{1}{W}", "Enchantment"));
        Grave(game, Thing("Big", "{6}", "Artifact"));
        Grave(game, Golem());
        Grave(game, Thing("Aura", "{1}", "Enchantment") with { Subtypes = ["Aura"] });
        Grave(game, Creature("Bear"));
        As(game, "Dance of the Manse", mana);
        Assert.Equal(string.Join(",", back.Split(',').Order()), Board(game));
        foreach (var x in game.State.Battlefield)
            Assert.Equal((size != "", true), (Now(game, x.Id).Types.Contains("Creature"), x.Card.Name is "Charm" ? Now(game, x.Id).Types.Contains("Enchantment") : Now(game, x.Id).Types.Contains("Artifact")));
        if (size == "") return;
        Assert.All(game.State.Battlefield, x => Assert.Equal(size, PT(game, x.Id)));
        Turn(game, P1);
        Assert.All(game.State.Battlefield, x => Assert.Equal(size, PT(game, x.Id)));
    }

    [Theory]
    [InlineData("{5}{W}", "3/3", 2)]
    [InlineData("{3}{W}", "1/1", 0)]
    public void Abuelos_Awakening_returns_an_artifact_as_a_flying_spirit_with_X_counters(string mana, string size, int counters)
    {
        var game = Start(new Do("Aura|Big|Bear"));
        var big = Grave(game, Thing("Big", "{6}", "Artifact"));
        Grave(game, Thing("Aura", "{1}", "Enchantment") with { Subtypes = ["Aura"] });
        Grave(game, Creature("Bear"));
        As(game, "Abuelo's Awakening", mana);
        Assert.Equal(("Big", $"{size} Colorless Artifact Creature Spirit", true, counters), (Board(game), Looks(game, big), Has(game, big, "Flying"), Counters(game, big)));
        Turn(game, P1);
        Assert.Equal(size, PT(game, big));
    }

    [Theory]
    [InlineData("artifact", "Golem,Stone")]
    [InlineData("land", "Forest")]
    [InlineData("enchantment", "Charm")]
    public void Creeping_Renaissance_returns_all_cards_of_a_permanent_type(string type, string back)
    {
        var game = Start(new Do(says: type));
        foreach (var x in new[] { Thing("Stone", "{2}", "Artifact"), Golem(), Creature("Bear"), Thing("Charm", "{1}", "Enchantment"), Trick(), Named("Forest") }) Grave(game, x);
        Grave(game, Thing("Theirs", "{2}", "Artifact"), P1);
        var it = Play(game, "Creeping Renaissance", "{3}{G}{G}");
        Assert.Equal(back, HandOf(game));
        Assert.DoesNotContain(Of(game).Asked.OfType<ChooseOne>().Single().Options, x => x.Contains("instant", StringComparison.OrdinalIgnoreCase) || x.Contains("sorcery", StringComparison.OrdinalIgnoreCase));
        Assert.False(For(game, it, "{5}{G}{R}", "with flashback"));
        As(game, it, "{5}{G}{G}", "with flashback");
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Relive_the_Past_returns_an_artifact_a_land_and_an_enchantment_as_5_5_elementals()
    {
        var game = Start(new Do("Stone|Rock|Forest|Charm|Aura|Bear"));
        var all = new[] { Thing("Stone", "{2}", "Artifact"), Thing("Rock", "{2}", "Artifact"), Named("Forest"), Thing("Charm", "{1}", "Enchantment"), Thing("Aura", "{1}", "Enchantment") with { Subtypes = ["Aura"] }, Creature("Bear") }.Select(x => Grave(game, x)).ToArray();
        Play(game, "Relive the Past", "{5}{G}{W}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, all));
        Assert.Equal("5/5 Colorless Artifact Creature Elemental; 5/5 Colorless Creature Land Elemental Forest; 5/5 Colorless Creature Enchantment Elemental", string.Join("; ", new[] { all[0], all[2], all[3] }.Select(x => Looks(game, x))));
        Assert.Equal("G", TapsFor(game, all[2]));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, all[2]));
    }

    [Fact]
    public void Relive_the_Past_may_return_a_land_alone()
    {
        var game = Start(new Do("Forest", few: true));
        var (stone, forest) = (Grave(game, Thing("Stone", "{2}", "Artifact")), Grave(game, "Forest"));
        Play(game, "Relive the Past", "{5}{G}{W}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, stone, forest));
    }

    [Theory]
    [InlineData("Opt")]
    [InlineData("Think Twice")]
    public void Sorceresss_Schemes_returns_a_spell_from_the_graveyard_or_one_with_flashback_from_exile(string wanted)
    {
        var game = Start(new Do(wanted));
        var (opt, think) = (Grave(game, "Opt"), Exiled(game, "Think Twice"));
        Exiled(game, "Shock");
        Exiled(game, "Firebolt", P1);
        Grave(game, "Shock", P1);
        Grave(game, Creature("Bear"));
        var it = Play(game, "Sorceress's Schemes", "{3}{R}");
        Assert.Equal((wanted, "R", "Opt,Think Twice"), (HandOf(game), Pooled(game), Offer(game)));
        Assert.Equal(Zone.Hand, In(game, wanted == "Opt" ? opt : think));
        As(game, it, "{4}{R}", "with flashback", settle: false);
        Settle(game);
        Assert.Equal(("Opt,Think Twice", "R", Zone.Exile), (HandOf(game), Pooled(game), In(game, it)));
    }

    [Fact]
    public void Command_the_Dreadhorde_takes_creatures_and_planeswalkers_of_all_graveyards_for_their_mana_value()
    {
        var game = Start(new Do("Ox|Jace Beleren|Theirs|Trick"));
        var all = new[] { Grave(game, Creature("Ox", cost: "{4}")), Grave(game, "Jace Beleren", P1), Grave(game, Creature("Theirs", cost: "{2}"), P1), Grave(game, Trick()), Grave(game, Creature("Left", cost: "{9}")) };
        Play(game, "Command the Dreadhorde", "{4}{B}{B}");
        Assert.Equal(("11:20", "Battlefield,Battlefield,Battlefield,Graveyard,Graveyard", "Jace Beleren,Ox,Theirs"), (Lives(game), Zones(game, all), Board(game)));
    }

    [Fact]
    public void Radiate_copies_a_spell_with_one_target_for_every_other_it_could_have()
    {
        var game = Start();
        var all = new[] { Foe(game, 1, 9), Foe(game, 1, 9, "Other"), Mine(game, 1, 9), Foe(game, 1, 9, "Warded", keywords: "Hexproof") };
        Stone(game);
        Say(game, "target", "Foe");
        As(game, "Shock", "{R}", settle: false);
        Say(game, "target", "Shock");
        As(game, "Radiate", "{3}{R}{R}");
        Assert.Equal(("2,2,2,0", "18:18"), (string.Join(",", all.Select(x => Damage(game, x))), Lives(game)));
    }

    [Fact]
    public void Radiate_cant_target_a_spell_with_two_targets_or_none()
    {
        var game = Start();
        Foe(game);
        Mine(game);
        As(game, "Prey Upon", "{G}", settle: false);
        Assert.False(For(game, Held(game, "Radiate"), "{3}{R}{R}"));
        Settle(game);
        As(game, "Divination", "{2}{U}", settle: false);
        Assert.False(For(game, Held(game, "Radiate"), "{3}{R}{R}"));
        Settle(game);
        Foe(game);
        As(game, "Shock", "{R}", settle: false);
        Assert.True(For(game, Held(game, "Radiate"), "{3}{R}{R}"));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public void Gideons_Triumph_has_an_opponent_sacrifice_what_fought_this_turn(bool gideon, int left)
    {
        var game = Start();
        if (gideon) Walker(game, subtype: "Gideon");
        var (one, two, home, mine) = (Foe(game, 1, 9, "One"), Foe(game, 1, 9, "Two"), Foe(game, 1, 9, "Home"), Mine(game, 1, 9));
        var (fighter, _) = (Foe(game, 1, 9, "Three"), 0);
        Turn(game, P1);
        Fight(game, [one, two, fighter], (mine, one));
        Say(game, "sacrifice", "Home|One|Two", P1);
        As(game, "Gideon's Triumph", "{1}{W}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, left, Zone.Battlefield), (In(game, home), In(game, one), game.State.Battlefield.Count(x => x.Controller == P1), In(game, mine)));
    }

    [Theory]
    [InlineData("hand", "hand", true)]
    [InlineData("countered", "hand", true)]
    [InlineData("hand", "graveyard", false)]
    public void Approach_of_the_Second_Sun_wins_when_cast_again_from_the_hand(string first, string second, bool wins)
    {
        var game = Start();
        const string Name = "Approach of the Second Sun";
        if (first == "hand")
        {
            var it = Play(game, Name, "{6}{W}");
            Assert.Equal((27, 6), (Life(game), game.P0().Library.IndexOf(it)));
        }
        if (first == "countered")
        {
            var it = As(game, Name, "{6}{W}", settle: false);
            As(game, "Counterspell", "{U}{U}", by: P1);
            Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, it)));
        }
        if (second == "graveyard") Grave(game, Name);
        var life = Life(game);
        if (second == "hand") Play(game, Name, "{6}{W}");
        else
        {
            var card = game.P0().Graveyard.Last();
            Put(game, "Yawgmoth's Will");
            Cast(game, "Yawgmoth's Will");
            As(game, card, "{6}{W}");
        }
        Assert.Equal((wins, wins ? life : life + 7), (game.P1().Lost || game.State.Over && game.State.Winner == P0, Life(game)));
    }

    [Theory]
    [InlineData("Artifact Enchantment", "Exile,Hand")]
    [InlineData("Artifact+Enchantment", "Exile,Hand")]
    [InlineData("Artifact", "Exile,Graveyard")]
    public void Soul_Transfer_does_both_with_an_artifact_and_an_enchantment(string types, string zones)
    {
        var game = Start(new Do("Foe|Dead", says: "exile"));
        var mine = types.Split(' ').Select(x => Put(game, Thing("Thing", "{1}", x.Split('+')), P0)).ToArray();
        Put(game, Thing("Thing", "{1}", "Enchantment"), P1);
        var (foe, dead) = (Foe(game), Grave(game, Creature("Dead")));
        var it = Held(game, "Soul Transfer");
        As(game, it, "{1}{B}{B}", settle: false);
        game.MoveToZone(mine[0], Zone.Exile);
        Settle(game);
        Assert.Equal(zones, Zones(game, foe, dead));
    }

    [Fact]
    public void Soul_Transfer_may_return_a_planeswalker_card_to_the_hand()
    {
        var game = Start(new Do("Jace Beleren", says: "return"));
        var (foe, jace) = (Foe(game), Grave(game, "Jace Beleren"));
        Play(game, "Soul Transfer", "{1}{B}{B}");
        Assert.Equal("Battlefield,Hand", Zones(game, foe, jace));
    }

    [Theory]
    [InlineData(2, 1, true, 2)]
    [InlineData(1, 1, true, 1)]
    [InlineData(2, 1, false, 1)]
    public void Tithe_finds_a_second_plains_card_when_the_opponent_has_more_lands(int theirs, int mine, bool yes, int found)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < theirs; i++) Put(game, "Forest", P1);
        for (var i = 0; i < mine; i++) Put(game, "Forest");
        Deck(game, "Ox:3 Plains Savannah Plains");
        Play(game, "Tithe", "{W}");
        Assert.Equal((found, true), (Hand(game), Shuffled(game)));
        Assert.All(game.P0().Hand, x => Assert.Contains("Plains", game.State.Object(x).Card.Subtypes));
    }

    [Theory]
    [InlineData("{2}{R}{R}", 2, 0)]
    [InlineData("{5}{R}{R}", 3, 2)]
    public void Red_Suns_Twilight_destroys_X_artifacts_and_from_five_copies_those_destroyed(string mana, int chosen, int copies)
    {
        var game = Start(new Do("A|B|Solid"));
        var all = new[] { Stone(game, P1, "A"), Stone(game, P1, "B"), Put(game, Thing("Solid", "{2}", "Artifact") with { Keywords = ["Indestructible"] }, P1), Foe(game) };
        As(game, "Red Sun's Twilight", mana);
        Assert.Equal((chosen, "Graveyard,Graveyard,Battlefield,Battlefield", copies), (Math.Min(3, int.Parse(mana[1..2])), Zones(game, all), Tokens(game).Count));
        if (copies == 0) return;
        Assert.Equal("A,B", Names(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("none", "Forest,Forest")]
    [InlineData("Nissa", "Forest,Forest,Mutavault")]
    [InlineData("theirs", "Forest,Forest")]
    public void Nissas_Triumph_finds_two_basic_forests_or_with_Nissa_three_lands(string nissa, string found)
    {
        var game = Start(new Do("Mutavault|Forest"));
        if (nissa != "none") Walker(game, owner: nissa == "Nissa" ? P0 : P1, subtype: "Nissa");
        Deck(game, "Ox:3 Mutavault Forest");
        Play(game, "Nissa's Triumph", "{G}{G}");
        Assert.Equal((found, true), (HandOf(game), Shuffled(game)));
    }

    [Theory]
    [InlineData("counter", 4)]
    [InlineData("their aura", 2)]
    [InlineData("their equipment", 4)]
    [InlineData("none", 2)]
    [InlineData("theirs", 2)]
    public void Flame_Discharge_deals_two_more_if_you_controlled_a_modified_creature(string how, int damage)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        if (how == "counter") Count(game, mine, "charge", 1);
        if (how == "theirs") Count(game, Foe(game, name: "Other"), "charge", 1);
        if (how == "their aura") Wear(game, "Pacifism", mine, P1);
        if (how == "their equipment") Wear(game, "Bonesplitter", mine, P1);
        As(game, "Flame Discharge", "{2}{R}", settle: false);
        game.MoveToZone(mine, Zone.Exile);
        Settle(game);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData(7, "Battlefield,Battlefield,Graveyard,Battlefield")]
    [InlineData(6, "Graveyard,Graveyard,Graveyard,Battlefield")]
    public void Cleansing_Meditation_returns_your_enchantments_at_threshold(int grave, string zones)
    {
        var game = Start();
        for (var i = 0; i < grave; i++) Grave(game, i == 0 ? Thing("Old", "{1}", "Enchantment") : Trick());
        var all = new[] { Charm(game), Charm(game, name: "Second"), Charm(game, P1, "Theirs"), Stone(game) };
        Play(game, "Cleansing Meditation", "{1}{W}{W}");
        Assert.Equal(zones, Zones(game, all));
        Assert.DoesNotContain("Old", Board(game));
    }

    [Theory]
    [InlineData(5, 1, Zone.Hand)]
    [InlineData(5, 4, Zone.Graveyard)]
    [InlineData(2, 0, Zone.Hand)]
    public void Pulse_of_the_Dross_takes_a_card_of_three_and_comes_back_to_the_smaller_hand(int theirs, int mine, Zone zone)
    {
        var game = Start();
        foreach (var x in "ABCDE"[..theirs]) Held(game, Trick(name: x.ToString()), P1);
        for (var i = 0; i < mine; i++) Junk(game);
        Say(game, "", "P1|C");
        Say(game, "Choose", "C|D|E", P1);
        var it = Play(game, "Pulse of the Dross", "{1}{B}{B}");
        Assert.Equal((zone, theirs - 1, theirs == 2 ? null : "C"), (In(game, it), Hand(game, P1), theirs == 2 ? null : GraveOf(game, P1)));
        if (theirs == 5) Assert.Equal("C,D,E", Offers(game).Last());
    }

    [Theory]
    [InlineData("Stone", "theirs", true)]
    [InlineData("Mine", "theirs", false)]
    [InlineData("Stone", "mine", false)]
    [InlineData("none", "", false)]
    public void Cobra_Trap_costs_G_when_an_opponent_destroyed_a_noncreature_permanent_of_yours(string what, string whose, bool cheap)
    {
        var game = Start(new Do("Stone"), new Do(what));
        Mine(game);
        Stone(game);
        if (what == "Stone" && whose == "mine") Cast(game, "Disenchant");
        else if (what == "Stone") Cast(game, "Disenchant", P1);
        else if (what == "Mine") Cast(game, "Murder", P1);
        var it = Held(game, "Cobra Trap");
        Assert.Equal((cheap, true), (For(game, it, "{G}"), For(game, it, "{4}{G}{G}")));
        As(game, it, cheap ? "{G}" : "{4}{G}{G}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Green Creature Snake", 4)), Made(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Chain_Assassination_draws_if_another_creature_died_and_is_cheaper_after_an_assassins_hit(bool died, int drawn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        if (died) Dies(game, Mine(game));
        var it = Held(game, "Chain Assassination");
        Hit(game, Mine(game, name: "Plain"), P1, 1);
        Assert.False(For(game, it, "{1}{B}", "with freerunning"));
        Assert.True(For(game, it, "{2}{B}{B}"));
        Hit(game, Mine(game, name: "Killer", type: "Assassin"), P1, 1);
        As(game, it, "{1}{B}", "with freerunning");
        Assert.Equal((Zone.Graveyard, drawn), (In(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData("Trample", 2, 17)]
    [InlineData("", 5, 20)]
    [InlineData("Trample Deathtouch", 1, 16)]
    public void Ram_Through_passes_on_excess_damage_of_a_trampler(string keywords, int damage, int life)
    {
        var game = Start(new Do("Mine|Foe"));
        var (_, foe) = (Mine(game, 5, 5, keywords: keywords), Foe(game, 2, 3));
        Hit(game, Mine(game, name: "Other"), foe, 1);
        Play(game, "Ram Through", "{1}{G}");
        var dealt = game.Log.OfType<DamageDealt>().Where(x => x.Target.Object == foe).Last().Amount;
        Assert.Equal((damage, life, Zone.Graveyard), (dealt, Life(game, P1), In(game, foe)));
    }

    [Theory]
    [InlineData("Ox:3", 1)]
    [InlineData("Forest", 1)]
    [InlineData("Rune:1:Instant", 0)]
    public void Track_Down_scries_three_and_draws_a_creature_or_land(string top, int drawn)
    {
        var game = Start();
        var card = Deck(game, top)[0];
        Say(game, "scry", "");
        Play(game, "Track Down", "{1}{G}");
        Assert.Equal((drawn, "3", drawn == 1 ? Zone.Hand : Zone.Library), (Hand(game), Scried(game), In(game, card)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deicide_hunts_the_namesakes_of_a_god(bool god)
    {
        var game = Start(new Do("Heliod, God of the Sun|Charm"));
        var name = god ? "Heliod, God of the Sun" : "Charm";
        CardDefinition Card() => god ? Named(name) : Thing("Charm", "{1}{W}", "Enchantment");
        var all = new[] { Put(game, Card(), P1), Grave(game, Card(), P1), Held(game, Card(), P1), Top(game, Card(), P1), Grave(game, Card()) };
        Held(game, Trick(), P1);
        Play(game, "Deicide", "{1}{W}");
        Assert.Equal(god ? "Exile,Exile,Exile,Exile,Graveyard" : "Exile,Graveyard,Hand,Library,Graveyard", Zones(game, all));
        Assert.Equal((god, god ? 1 : 2), (Shuffled(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{R}{R}{R}{R}{R}{R}{R}", 7)]
    [InlineData("{6}{R}", 0)]
    [InlineData("{1}{R}{R}{R}{R}{R}{R}", 0)]
    public void Sundering_Stroke_divides_seven_damage_or_for_seven_red_mana_deals_it_to_each(string mana, int each)
    {
        var game = Start(new Do("P1|Foe|Other"));
        var all = new[] { Foe(game, 1, 20), Foe(game, 1, 20, "Other"), Foe(game, 1, 20, "Third") };
        As(game, "Sundering Stroke", mana);
        var dealt = new[] { 20 - Life(game, P1), Damage(game, all[0]), Damage(game, all[1]) };
        Assert.Equal((0, each == 7 ? 21 : 7, true), (Damage(game, all[2]), dealt.Sum(), dealt.All(x => x > 0)));
    }

    [Theory]
    [InlineData("{2}{R}", 3, 0)]
    [InlineData("{2}{G}", 0, 3)]
    [InlineData("{1}{R}{G}", 3, 3)]
    public void Firespout_burns_the_ground_for_red_and_the_air_for_green(string mana, int ground, int air)
    {
        var game = Start();
        var (walker, flyer) = (Mine(game, 1, 9), Foe(game, 1, 9, keywords: "Flying"));
        As(game, "Firespout", mana);
        Assert.Equal((ground, air, "20:20"), (Damage(game, walker), Damage(game, flyer), Lives(game)));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void Stonesplitter_Bolt_deals_twice_X_if_bargained(bool bargain, int damage)
    {
        var game = Start(new Do("Foe|Stone", yes: bargain));
        var (stone, foe) = (Stone(game), Foe(game, 1, 9));
        As(game, "Stonesplitter Bolt", "{2}{R}");
        Assert.Equal((damage, bargain ? Zone.Graveyard : Zone.Battlefield), (Damage(game, foe), In(game, stone)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spark_of_Creativity_deals_the_mana_value_of_the_top_card_or_lets_you_play_it(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, ox) = (Foe(game, 1, 9), Deck(game, "Ox:3")[0]);
        Play(game, "Spark of Creativity", "{R}");
        Assert.Equal((yes ? 3 : 0, Zone.Exile, !yes), (Damage(game, foe), In(game, ox), Playable(game, ox, "{3}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, ox, "{3}"));
    }

    [Theory]
    [InlineData("Goblin", 2)]
    [InlineData("Bear", 0)]
    public void Warren_Weirding_gives_hasty_rogues_for_a_sacrificed_goblin(string type, int made)
    {
        var game = Start(new Do("P1"), new Do("First"));
        var (one, _) = (Foe(game, name: "First", type: type), Foe(game, name: "Second", type: "Goblin"));
        Play(game, "Warren Weirding", "{1}{B}");
        Assert.Equal((Zone.Graveyard, 1, made), (In(game, one), On(game, "Second", P1), Tokens(game, P1).Count));
        if (made == 0) return;
        Assert.Equal("1/1 Black Creature Goblin Rogue, 1/1 Black Creature Goblin Rogue", Made(game, P1));
        var token = Tokens(game, P1)[0].Id;
        Assert.True(Has(game, token, "Haste"));
        Turn(game, P1);
        Assert.False(Has(game, token, "Haste"));
    }

    [Fact]
    public void Increasing_Confusion_mills_X_and_twice_that_from_the_graveyard()
    {
        var game = Start(new Do("P1"));
        var it = As(game, "Increasing Confusion", "{3}{U}");
        Assert.Equal((3, 0), (game.P1().Graveyard.Count, game.P0().Graveyard.Count - 1));
        As(game, it, "{2}{U}", "with flashback");
        Assert.Equal((7, Zone.Exile), (game.P1().Graveyard.Count, In(game, it)));
    }

    [Theory]
    [InlineData("{2}{W}", 0)]
    [InlineData("{2}{W}{R}", 4)]
    public void Orims_Thunder_deals_the_mana_value_of_what_it_destroyed_if_kicked(string mana, int damage)
    {
        var game = Start(new Do("Big|Foe"));
        var (big, foe) = (Put(game, Thing("Big", "{4}", "Artifact"), P1), Foe(game, 1, 9));
        As(game, "Orim's Thunder", mana);
        Assert.Equal((Zone.Graveyard, damage), (In(game, big), Damage(game, foe)));
    }

    [Theory]
    [InlineData("{B}", Zone.Hand)]
    [InlineData("{4}{B}", Zone.Battlefield)]
    public void Zukos_Conviction_returns_a_creature_card_to_the_hand_or_kicked_to_the_battlefield_tapped(string mana, Zone zone)
    {
        var game = Start(new Do("Dead|Theirs"));
        var dead = Grave(game, Creature("Dead"));
        Grave(game, Creature("Theirs"), P1);
        As(game, "Zuko's Conviction", mana);
        Assert.Equal((zone, zone == Zone.Battlefield), (In(game, dead), Tapped(game, dead)));
    }

    [Theory]
    [InlineData("{1}{U}", 2, true)]
    [InlineData("{1}{U}", 3, false)]
    [InlineData("{3}{U}", 4, true)]
    [InlineData("{3}{U}", 5, false)]
    public void Prohibit_counters_a_spell_of_mana_value_2_or_kicked_4(string mana, int value, bool countered)
    {
        var game = Start();
        var spell = As(game, Creature("Ox", cost: $"{{{value}}}"), $"{{{value}}}", by: P0, settle: false);
        As(game, "Prohibit", mana, by: P1);
        Assert.Equal(countered ? Zone.Graveyard : Zone.Battlefield, In(game, spell));
    }

    [Theory]
    [InlineData("{R}", 2, true)]
    [InlineData("{R}", 3, false)]
    [InlineData("{2}{R}", 5, true)]
    [InlineData("{2}{R}", 6, false)]
    public void Overload_destroys_an_artifact_of_mana_value_2_or_kicked_5(string mana, int value, bool destroyed)
    {
        var game = Start();
        var stone = Put(game, Thing("Stone", $"{{{value}}}", "Artifact"), P1);
        As(game, "Overload", mana);
        Assert.Equal(destroyed ? Zone.Graveyard : Zone.Battlefield, In(game, stone));
    }

    [Theory]
    [InlineData("{2}{W}", "3/3", false)]
    [InlineData("{5}{W}{W}", "4/4", true)]
    public void Bold_Defense_strengthens_yours_or_kicked_more_with_first_strike(string mana, string size, bool strikes)
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        As(game, "Bold Defense", mana);
        Assert.Equal((size, size, "2/2", strikes, false), (PT(game, mine), PT(game, other), PT(game, foe), Has(game, mine, "FirstStrike"), Has(game, foe, "FirstStrike")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "FirstStrike")));
    }

    [Theory]
    [InlineData("{2}{W}{W}", "Hand,Hand,Graveyard,Graveyard,Battlefield")]
    [InlineData("{2}{W}{W}{W}{W}", "Graveyard,Graveyard,Graveyard,Graveyard,Battlefield")]
    public void Devastating_Mastery_for_the_lesser_cost_lets_an_opponent_save_two(string mana, string zones)
    {
        var game = Start(new Do(), new Do("A|B|Mine|Forest"));
        var all = new[] { Foe(game, name: "A"), Stone(game, P1, "B"), Foe(game, name: "C"), Mine(game), Put(game, "Forest", P1) };
        As(game, "Devastating Mastery", mana);
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData(true, "Ox")]
    [InlineData(false, "Junk")]
    public void Devour_Intellect_chooses_for_the_opponent_when_a_treasure_paid(bool treasure, string discarded)
    {
        var game = Start(new Do("P1|Ox"), new Do("Junk"));
        foreach (var x in new[] { Trick(name: "Junk"), Creature("Ox"), Named("Forest") }) Held(game, x, P1);
        if (treasure) Cast(game, "Strike It Rich");
        As(game, "Devour Intellect", treasure ? "" : "{B}");
        Assert.Equal((discarded, 2, 0), (GraveOf(game, P1), Hand(game, P1), Tokens(game).Count));
        if (treasure) Assert.Equal("Junk,Ox", Offers(game).Last());
    }

    [Fact]
    public void Rebuild_the_City_makes_three_copies_of_a_land_that_are_3_3_creatures()
    {
        var game = Start(new Do("Tundra"));
        Put(game, "Tundra", P1);
        Play(game, "Rebuild the City", "{3}{B}{R}{G}");
        Assert.Equal("3/3 Colorless Creature Land Island Plains, 3/3 Colorless Creature Land Island Plains, 3/3 Colorless Creature Land Island Plains", Made(game));
        Assert.All(Tokens(game), x => Assert.Equal(("Vigilance,Menace", "UW"), (All(game, x.Id, "Vigilance", "Menace"), TapsFor(game, x.Id))));
    }

    [Theory]
    [InlineData(5, 5, 0)]
    [InlineData(2, 2, 3)]
    [InlineData(0, 0, 5)]
    public void Liquid_Fire_divides_five_damage_between_a_creature_and_its_controller(int number, int creature, int player)
    {
        var game = Start(new Do("Foe", number: number));
        var foe = Foe(game, 1, 9);
        Play(game, "Liquid Fire", "{4}{R}{R}");
        Assert.Equal((creature, $"20:{20 - player}"), (Damage(game, foe), Lives(game)));
        Assert.Equal((0, 5), (Of(game).Asked.OfType<ChooseNumber>().Single().Min, Of(game).Asked.OfType<ChooseNumber>().Single().Max));
    }

    [Fact]
    public void Nissas_Judgment_supports_two_and_all_of_yours_with_counters_strike_one_creature()
    {
        var game = Start();
        var (a, b, c, plain, foe) = (Mine(game, 2, 2, "A"), Mine(game, 1, 1, "B"), Mine(game, 3, 3, "C"), Mine(game, 4, 4, "Plain"), Foe(game, 9, 20));
        Count(game, c, "+1/+1", 1);
        Of(game).Says = (state, x) => x is ChooseTargets t ? DecisionResponse.Of(t.Candidates.Where(y => Name(state, y) is "A" or "B" && t.Max == 2 || t.Max == 1 && (!t.Candidates.Any(z => Name(state, z) == "A") ? Name(state, y) == "Foe" : Name(state, y) is "A" or "B")).Take(t.Max)) : null;
        Play(game, "Nissa's Judgment", "{4}{G}");
        Assert.Equal((1, 1, 1, 0), (Counters(game, a), Counters(game, b), Counters(game, c), Counters(game, plain)));
        Assert.Equal((3 + 2 + 4, 0), (Damage(game, foe), Damage(game, a)));
    }

    [Theory]
    [InlineData("{3}{R}{R}", 0)]
    [InlineData("{4}{R}{R}", 1)]
    public void Comet_Storm_deals_X_to_a_target_more_for_each_kick(string mana, int kicks)
    {
        var game = Start(new Do("Foe|P1|Other", number: 3));
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 1, 9, "Other"));
        As(game, "Comet Storm", mana);
        Assert.Equal((3, kicks == 1 ? 17 : 20, 0), (Damage(game, foe), Life(game, P1), Damage(game, other)));
    }

    [Fact]
    public void Ride_the_Avalanche_gives_the_next_spell_flash_and_counters_for_its_mana_value()
    {
        var game = Start(new Do("Mine"));
        Turn(game, P1);
        var ox = Held(game, Creature("Ox", cost: "{3}"));
        Assert.False(Playable(game, ox, "{3}"));
        As(game, "Ride the Avalanche", "{G}{U}");
        var mine = Mine(game);
        As(game, ox, "{3}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((3, Zone.Stack), (Counters(game, mine), In(game, ox)));
        Settle(game);
        var next = Held(game, Creature("Next", cost: "{2}"));
        Assert.False(Playable(game, next, "{2}"));
        Spell(game, "{1}");
        Assert.Equal(3, Counters(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Force_of_Rage_is_free_for_a_red_card_on_their_turn_and_lasts_until_your_upkeep(bool theirs)
    {
        var game = Start(new Do("Red"));
        var it = Held(game, "Force of Rage");
        Held(game, Trick("{G}", name: "Green"));
        if (theirs) Turn(game, P1);
        Assert.False(Playable(game, it));
        var red = Held(game, Trick("{R}", name: "Red"));
        Assert.Equal(theirs, Playable(game, it));
        As(game, it, theirs ? "" : "{1}{R}{R}");
        Assert.Equal((theirs ? Zone.Exile : Zone.Hand, "3/1 Red Creature Elemental, 3/1 Red Creature Elemental"), (In(game, red), Made(game)));
        Assert.All(Tokens(game), x => Assert.Equal("Trample,Haste", All(game, x.Id, "Trample", "Haste")));
        if (!theirs) Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P0, Step.Upkeep);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void VATS_destroys_creatures_of_equal_toughness_and_cant_be_answered()
    {
        var game = Start(new Do("A|B|C|D", few: true));
        var all = new[] { Foe(game, 1, 3, "A"), Foe(game, 2, 3, "B"), Foe(game, 1, 4, "C"), Mine(game, 5, 3, "D"), Foe(game, 1, 3, "E") };
        var opt = Held(game, "Opt", P1);
        Assert.True(Playable(game, opt, "{U}", P1));
        As(game, "V.A.T.S.", "{2}{B}{B}", settle: false);
        Assert.False(Playable(game, opt, "{U}", P1));
        Settle(game);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Graveyard,Battlefield", Zones(game, all));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Valiant_Endeavor_destroys_by_one_die_and_makes_knights_by_the_other(bool high)
    {
        var game = Start();
        while (game.Rng.Copy() is var rng && (rng.Next(1, 7), rng.Next(1, 7)) != (2, 5)) game.Rng.Next(1, 7);
        var all = new[] { 1, 2, 4, 5, 6 }.Select(x => x % 2 == 0 ? Mine(game, x, 9) : Foe(game, x, 9)).ToArray();
        Of(game).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(y => y.Contains(high ? "5" : "2")))) : x is ChooseNumber ? new DecisionResponse(Number: high ? 5 : 2) : null;
        Play(game, "Valiant Endeavor", "{4}{W}{W}");
        Assert.Equal(high ? "Battlefield,Battlefield,Battlefield,Graveyard,Graveyard" : "Battlefield,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, all));
        Assert.Equal(high ? 2 : 5, Tokens(game).Count);
        Assert.Equal(("2/2 White Creature Knight", true), (Looks(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Vigilance")));
    }

    [Theory]
    [InlineData("used", Zone.Graveyard)]
    [InlineData("tapped", Zone.Graveyard)]
    public void Cut_Short_destroys_a_used_planeswalker_or_a_tapped_creature(string what, Zone zone)
    {
        var game = Start(new Do("Jace Beleren|Foe"));
        var (jace, foe, helper) = (Put(game, "Jace Beleren", P1), Foe(game), Mine(game, cost: "{W}"));
        Settle(game);
        var it = Held(game, "Cut Short");
        Assert.False(For(game, it, "{2}{W}"));
        if (what == "tapped") Tire(game, foe);
        else
        {
            Turn(game, P1);
            Pool(game, "", P1);
            game.Take(Abilities(game, jace, P1).First(), P1);
            Settle(game);
        }
        As(game, it, "{2}");
        Assert.Equal((zone, true), (In(game, what == "tapped" ? foe : jace), Tapped(game, helper)));
        Assert.Equal(Zone.Battlefield, In(game, what == "tapped" ? jace : foe));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(0)]
    public void Sea_Gate_Restoration_draws_one_more_than_your_hand_and_lifts_its_limit(int held)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Junk(game);
        Play(game, "Sea Gate Restoration // Sea Gate, Reborn", "{4}{U}{U}{U}");
        Assert.Equal(held * 2 + 1, Hand(game));
        Draws(game, 10);
        Turn(game, P1);
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal(held * 2 + 11, Hand(game));
    }

    [Fact]
    public void Decree_of_Annihilation_exiles_everything_but_enchantments_and_planeswalkers()
    {
        var game = Start();
        var all = new[] { Mine(game), Stone(game, P1), Put(game, "Forest", P1), Grave(game, Trick()), Grave(game, Trick(), P1), Junk(game), Junk(game, P1), Charm(game), Walker(game) };
        Play(game, "Decree of Annihilation", "{8}{R}{R}");
        Assert.Equal("Exile,Exile,Exile,Exile,Exile,Exile,Exile,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Decree_of_Annihilation_cycled_destroys_all_lands()
    {
        var game = Start();
        var all = new[] { Put(game, "Forest"), Put(game, "Forest", P1), Mine(game) };
        Tire(game, all[0]);
        var it = Held(game, "Decree of Annihilation");
        Pay(game, it, "{5}{R}{R}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Graveyard", "1-1"), (Zones(game, [.. all, it]), Flow(game)));
    }

    [Fact]
    public void Parallel_Evolution_copies_each_creature_token_for_its_controller()
    {
        var game = Start();
        Token(game, name: "A");
        Token(game, name: "B");
        Token(game, P1, "C");
        Mine(game);
        Cast(game, "Deduce");
        var it = Play(game, "Parallel Evolution", "{3}{G}{G}");
        Assert.Equal(("A,A,B,B,Clue", "C,C"), (Names(game), Names(game, P1)));
        Assert.False(For(game, it, "{5}{G}{G}", "with flashback"));
        As(game, it, "{4}{G}{G}{G}", "with flashback");
        Assert.Equal((9, 4, Zone.Exile), (Tokens(game).Count, Tokens(game, P1).Count, In(game, it)));
    }

    [Fact]
    public void Haunting_Echoes_exiles_a_graveyard_but_basic_lands_and_the_namesakes_in_the_library()
    {
        var game = Start(new Do("P1|Opt|Shock|Mutavault"));
        var all = new[] { Grave(game, "Opt", P1), Grave(game, "Mutavault", P1), Grave(game, "Plains", P1), Top(game, "Opt", P1), Top(game, "Opt", P1), Top(game, "Mutavault", P1), Top(game, "Shock", P1), Held(game, "Opt", P1), Grave(game, "Opt") };
        Play(game, "Haunting Echoes", "{3}{B}{B}");
        Assert.Equal("Exile,Exile,Graveyard,Exile,Exile,Exile,Library,Hand,Graveyard", Zones(game, all));
        Assert.Equal((true, 41, false), (Shuffled(game, P1), Library(game, P1), Shuffled(game)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 0)]
    public void Consuming_Tide_leaves_each_player_one_nonland_permanent(int held, int drawn)
    {
        var game = Start(new Do("A"), new Do("X"));
        for (var i = 0; i < held; i++) Junk(game);
        var all = new[] { Mine(game, name: "A"), Stone(game), Put(game, "Forest"), Foe(game, name: "X"), Foe(game, name: "Y"), Charm(game, P1) };
        Tire(game, all[2]);
        Play(game, "Consuming Tide", "{2}{U}{U}");
        Assert.Equal(("Battlefield,Hand,Battlefield,Battlefield,Hand,Hand", held + 1 + drawn), (Zones(game, all), Hand(game)));
    }

    [Theory]
    [InlineData("A|B", "A,B")]
    [InlineData("B", "B")]
    public void Hate_Mirage_makes_hasty_copies_of_their_creatures_until_the_end_step(string chosen, string made)
    {
        var game = Start(new Do(chosen + "|Mine", few: true));
        Foe(game, 3, 3, "A");
        Count(game, Foe(game, 1, 4, "B"), "+1/+1", 1);
        Mine(game);
        Play(game, "Hate Mirage", "{3}{R}");
        Assert.Equal((made, "1/4"), (Names(game), PT(game, Tokens(game).Single(x => x.Card.Name == "B").Id)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Clarion_Ultimatum_fetches_a_namesake_for_each_of_five_permanents()
    {
        var game = Start();
        foreach (var x in new[] { "Ox", "Ox", "Elk", "Yak" }) Mine(game, name: x);
        foreach (var x in new[] { "Forest", "Wastes" }) Tire(game, Put(game, x));
        Mine(game, name: "Bull");
        var all = new[] { "Ox", "Ox", "Ox", "Elk", "Bull", "Hog" }.Select(x => Top(game, Creature(x))).ToArray();
        var wastes = Top(game, "Wastes");
        Of(game).Says = (state, x) => x is not ChooseTargets t ? null : t.Candidates.Any(y => y.IsObject && state.Object(y.Object.Value).Zone == Zone.Battlefield) ? DecisionResponse.Of(t.Candidates.Where(y => Name(state, y) is not "Bull" and not "Forest").Take(t.Max)) : DecisionResponse.Of(t.Candidates.Take(t.Max));
        Play(game, "Clarion Ultimatum", "{G}{G}{W}{W}{W}{U}{U}");
        Assert.Equal((2, 1, 0, 0, Zone.Battlefield, true), (all.Take(3).Count(x => In(game, x) == Zone.Battlefield), all.Count(x => In(game, x) == Zone.Battlefield) - 2, all.Skip(4).Count(x => In(game, x) == Zone.Battlefield), Tokens(game).Count, In(game, wastes), Shuffled(game)));
        Assert.All(all.Append(wastes).Where(x => In(game, x) == Zone.Battlefield), x => Assert.True(Tapped(game, x)));
    }

    [Fact]
    public void Attempted_Murder_rolls_X_dice_for_counters_or_storm_crows()
    {
        var game = Start(new Do("Foe", number: 4));
        var foe = Foe(game, 9, 20);
        var dice = game.Rng.Copy();
        var even = Enumerable.Range(0, 4).Count(_ => dice.Next(1, 7) % 2 == 0);
        As(game, "Attempted Murder", "{4}{B}{B}");
        Assert.InRange(even, 1, 3);
        Assert.Equal((2 * even, 4 - even), (Counters(game, foe, "-1/-1"), On(game, "Storm Crow")));
        var crow = Tokens(game)[0].Id;
        Assert.Equal(("1/2 Blue Creature Bird", true), (Looks(game, crow), Has(game, crow, "Flying")));
    }

    [Theory]
    [InlineData("{4}{W}", Zone.Graveyard)]
    [InlineData("{6}{W}{W}{W}", Zone.Hand)]
    public void Evangelize_takes_the_creature_an_opponent_chooses(string mana, Zone zone)
    {
        var game = Start(new Do("Strong"), new Do("Weak|Mine"));
        var (strong, weak, mine) = (Foe(game, 9, 9, "Strong"), Foe(game, 1, 1, "Weak"), Mine(game));
        var it = As(game, "Evangelize", mana);
        Assert.Equal((P1, P0, P0, zone), (Whose(game, strong), Whose(game, weak), Whose(game, mine), In(game, it)));
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, weak));
    }

    [Fact]
    public void Manifest_Dread_puts_one_of_two_face_down_and_the_other_into_the_graveyard()
    {
        var game = Start(new Do("Ox"));
        var all = Deck(game, "Rune:1:Instant Ox:3 Elk:2");
        Play(game, "Manifest Dread", "{1}{G}");
        Assert.Equal(("Graveyard,Battlefield,Library", "2/2 Colorless Creature"), (Zones(game, all), Looks(game, all[1])));
        Assert.Null(Turning(game, all[1], "{2}"));
        game.Take(Turning(game, all[1], "{3}"), P0);
        Settle(game);
        Assert.Equal(("Ox", false), (game.State.Object(all[1]).Card.Name, game.State.Object(all[1]).FaceDown));
    }

    [Fact]
    public void Harsh_Justice_returns_combat_damage_of_attackers_to_their_controller()
    {
        var game = Start();
        var (foe, other, wall) = (Foe(game, 3, 3), Foe(game, 2, 9, "Other"), Mine(game, 1, 9));
        var it = Held(game, "Harsh Justice");
        Assert.False(For(game, it, "{2}{W}"));
        Turn(game, P1);
        Assert.False(For(game, it, "{2}{W}"));
        Combat(game, Step.BeginCombat, [foe, other]);
        Assert.False(For(game, it, "{2}{W}"));
        Combat(game, Step.DeclareAttackers, [foe, other]);
        As(game, it, "{2}{W}");
        Combat(game, Step.DeclareBlockers, [], (wall, other));
        Strike(game);
        Assert.Equal("17:17", Lives(game));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal("16:17", Lives(game));
    }

    [Theory]
    [InlineData(true, 3, 18)]
    [InlineData(false, 0, 15)]
    public void Gaze_of_Pain_lets_an_unblocked_attacker_strike_a_creature_instead(bool yes, int damage, int life)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (mine, other, second) = (Mine(game, 3, 3), Mine(game, 1, 9, "Blocked"), Mine(game, 2, 2, "Second"));
        var (foe, wall) = (Foe(game, 1, 9), Foe(game, 1, 9, "Wall"));
        Play(game, "Gaze of Pain", "{1}{B}");
        var asked = 0;
        if (yes) Of(game).Says = (_, x) => x is YesNo ? new DecisionResponse(Yes: asked++ == 0) : null;
        Declare(game, mine, other, second);
        Blocks(game, (wall, other));
        Assert.Equal(yes, Damage(game, foe) is 3 or 2);
        var dealt = Damage(game, foe);
        Strike(game);
        Assert.Equal((yes ? dealt : damage, yes ? 15 + dealt : life, 1), (Damage(game, foe), Life(game, P1), Damage(game, wall)));
    }

    [Fact]
    public void Waltz_of_Rage_strikes_every_other_creature_and_exiles_a_card_for_each_of_yours_that_dies()
    {
        var game = Start(new Do("Mine"));
        var (mine, weak, foe, big) = (Mine(game, 3, 3), Mine(game, 2, 2, "Weak"), Foe(game, 3, 3), Foe(game, 3, 9, "Big"));
        var all = Deck(game, "Ox:3 Elk:2 Yak:1");
        Play(game, "Waltz of Rage", "{3}{R}{R}");
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield", 0, 3), (Zones(game, mine, weak, foe, big), Damage(game, mine), Damage(game, big)));
        Assert.Equal("Exile,Library,Library", Zones(game, all));
        Dies(game, mine);
        Assert.Equal(("Exile,Exile,Library", true), (Zones(game, all), Playable(game, all[0], "{3}")));
        Turn(game, P1);
        Dies(game, Mine(game));
        Assert.Equal(Zone.Library, In(game, all[2]));
        Turn(game, P0);
        Assert.True(Playable(game, all[1], "{2}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, all[1], "{2}"));
    }

    [Fact]
    public void Martyrdom_lets_you_alone_turn_damage_to_the_creature()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 1, 5), Foe(game));
        Play(game, "Martyrdom", "{1}{W}{W}");
        Say(game, "target", "P0");
        Pay(game, mine);
        Pay(game, mine);
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal((19, 2), (Life(game), Damage(game, mine)));
        Say(game, "target", "Foe");
        Pay(game, mine);
        Hit(game, mine, foe, 1);
        Assert.Equal((0, 3), (Damage(game, foe), Damage(game, mine)));
        game.Emit(new ControlChanged(mine, P1));
        Assert.Empty(Abilities(game, mine, P1));
        game.Emit(new ControlChanged(mine, P0));
        Assert.NotEmpty(Abilities(game, mine));
        Turn(game, P1);
        Assert.Empty(Abilities(game, mine));
    }

    [Fact]
    public void Malakir_Rebirth_returns_the_creature_tapped_to_its_owner_once()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        As(game, "Malakir Rebirth // Malakir Mire", "{B}");
        Assert.Equal((18, 20), (Life(game), Life(game, P1)));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, true, P1), (In(game, foe), Tapped(game, foe), Whose(game, foe)));
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        var other = Foe(game, name: "Foe");
        As(game, "Malakir Rebirth // Malakir Mire", "{B}");
        Turn(game, P1);
        Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Fact]
    public void Dream_Harvest_exiles_five_mana_value_to_cast_freely_this_turn()
    {
        var game = Start();
        var all = Deck(game, "Plains Ox:3 Rune:1:Instant Elk:4 Yak:1", P1);
        var mine = Deck(game, "Ox:3")[0];
        As(game, "Dream Harvest", "{5}{U}{B}");
        Assert.Equal(("Exile,Exile,Exile,Exile,Library", Zone.Library), (Zones(game, all), In(game, mine)));
        Assert.False(Playable(game, all[0]));
        As(game, all[1], "");
        Assert.Equal((Zone.Battlefield, P0), (In(game, all[1]), Whose(game, all[1])));
        Assert.True(Playable(game, all[2]));
        Turn(game, P0);
        Assert.False(Playable(game, all[3]));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Minds_Desire_exiles_a_card_to_play_freely_for_each_spell_cast(int before)
    {
        var game = Start();
        for (var i = 0; i < before; i++) Spell(game, "{1}", by: i == 0 ? P0 : P1);
        foreach (var x in game.P0().Library) game.Emit(new ZoneMoved(x, Zone.Library, Zone.Exile, P0));
        Deck(game, "Ox:3 Ox:3 Ox:3 Ox:3");
        Play(game, "Mind's Desire", "{4}{U}{U}");
        var free = game.P0().Exile.Where(x => game.State.Object(x).Card.Name == "Ox").ToList();
        Assert.Equal((before + 1, true), (free.Count, Shuffled(game)));
        Assert.True(Playable(game, free[0]));
        As(game, free[0], "");
        Assert.Equal(Zone.Battlefield, In(game, free[0]));
        if (before == 0) return;
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, free[1]));
    }

    [Fact]
    public void Act_on_Impulse_lets_you_play_three_cards_this_turn()
    {
        var game = Start();
        var all = Deck(game, "Ox:3 Mutavault Rune:1:Instant Elk:1");
        Play(game, "Act on Impulse", "{2}{R}");
        Assert.Equal("Exile,Exile,Exile,Library", Zones(game, all));
        Assert.Equal((false, true, true), (Playable(game, all[0], "{2}"), Playable(game, all[0], "{3}"), Playable(game, all[1])));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == all[1]), P0);
        As(game, all[2], "{1}");
        Assert.Equal("Exile,Battlefield,Graveyard", Zones(game, all[..3]));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, all[0], "{3}"));
    }

    [Theory]
    [InlineData("frog", "1/1 Blue Creature Frog")]
    [InlineData("octopus", "4/4 Blue Creature Octopus")]
    public void Mercurial_Transformation_makes_a_nonland_permanent_a_frog_or_an_octopus(string form, string looks)
    {
        var game = Start(new Do("Forest|Foe", says: form));
        Put(game, "Forest", P1);
        var foe = Foe(game, 7, 7, keywords: "Flying");
        Count(game, foe, "+1/+1", 1);
        Count(game, foe, "+1/+1", -1);
        Play(game, "Mercurial Transformation", "{1}{U}");
        Assert.Equal((looks, false), (Looks(game, foe), Has(game, foe, "Flying")));
        Turn(game, P1);
        Assert.Equal(("7/7 Green Creature Bear", true), (Looks(game, foe), Has(game, foe, "Flying")));
    }

    [Fact]
    public void Mercurial_Transformation_makes_a_creature_of_an_artifact()
    {
        var game = Start(new Do("Stone", says: "octopus"));
        var stone = Stone(game, P1);
        Play(game, "Mercurial Transformation", "{1}{U}");
        Assert.Equal("4/4 Blue Creature Octopus", Looks(game, stone));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Reckless_Crew_makes_a_dwarf_for_each_vehicle_and_equipment_and_arms_them(bool yes, int worn)
    {
        var game = Start(new Do(yes ? "Bonesplitter" : "", few: true));
        var split = Put(game, "Bonesplitter");
        Put(game, Thing("Car", "{2}", "Artifact") with { Subtypes = ["Vehicle"] }, P0);
        Put(game, "Bonesplitter", P1);
        Stone(game);
        Play(game, "Reckless Crew", "{3}{R}");
        Assert.Equal(2, On(game, "Dwarf Berserker"));
        Assert.Equal((worn, yes), (Tokens(game).Count(x => Looks(game, x.Id) == "4/1 Red Creature Berserker Dwarf"), game.State.Object(split).AttachedTo is not null));
        Assert.Equal(2 - worn, Tokens(game).Count(x => Looks(game, x.Id) == "2/1 Red Creature Berserker Dwarf"));
    }

    [Fact]
    public void Tend_the_Pests_makes_a_pest_for_each_power_of_the_sacrificed_creature()
    {
        var game = Start(new Do("Mine"));
        var it = Held(game, "Tend the Pests");
        Assert.False(For(game, it, "{B}{G}"));
        var mine = Mine(game, 2, 2);
        Mine(game, 9, 9, "Other");
        Count(game, mine, "+1/+1", 1);
        As(game, it, "{B}{G}");
        Assert.Equal((Zone.Graveyard, string.Join(", ", Enumerable.Repeat("1/1 Black Green Creature Pest", 3))), (In(game, mine), Made(game)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal("21:20", Lives(game));
    }

    [Fact]
    public void Call_the_Coppercoats_makes_a_soldier_for_each_creature_of_the_opponent()
    {
        var game = Start(new Do("P1|P0"));
        Foe(game);
        Foe(game);
        Mine(game);
        Play(game, "Call the Coppercoats", "{2}{W}");
        Assert.Equal(("1/1 White Creature Human Soldier, 1/1 White Creature Human Soldier", "P1"), (Made(game), Offer(game)));
    }

    [Fact]
    public void Glistening_Dawn_incubates_twice_for_your_lands()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Tire(game, Put(game, "Forest"));
        Put(game, "Forest", P1);
        Play(game, "Glistening Dawn", "{2}{G}{G}");
        Assert.Equal((2, "3,3"), (On(game, "Incubator"), Counted(game, "+1/+1", [.. Tokens(game).Select(x => x.Id)])));
        var it = Tokens(game)[0].Id;
        Pay(game, it, "{2}");
        Assert.Equal("3/3 Colorless Artifact Creature Phyrexian", Looks(game, it));
    }

    [Fact]
    public void Candlekeep_Inspiration_sizes_your_creatures_by_your_spells_in_exile_and_graveyard()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Grave(game, Trick());
        Grave(game, Trick(type: "Instant"));
        Grave(game, "Callous Sell-Sword // Burn Together");
        Grave(game, Creature("Bear"));
        Exiled(game, Trick());
        Exiled(game, Trick(), P1);
        Grave(game, Trick(), P1);
        Play(game, "Candlekeep Inspiration", "{4}{U}");
        Assert.Equal(("5/5", "2/2"), (PT(game, mine), PT(game, foe)));
        Grave(game, Trick());
        Mine(game, name: "Late");
        Assert.Equal(("5/5", "2/2"), (PT(game, mine), PT(game, game.State.Battlefield.Single(x => x.Card.Name == "Late").Id)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, mine));
    }

    [Theory]
    [InlineData(null, "{2}{U}", 4)]
    [InlineData("with cleave", "{3}{U}{U}", 7)]
    public void Inspired_Idea_draws_three_and_shrinks_your_hand_unless_cleaved(string way, string mana, int kept)
    {
        var game = Start();
        As(game, "Inspired Idea", mana, way);
        Assert.Equal(3, Hand(game));
        Draws(game, 6);
        Turn(game, P1);
        Assert.Equal(kept, Hand(game));
        Draws(game, 9, P1);
        Turn(game, P0);
        Assert.Equal((kept, 7), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Make_Your_Own_Luck_plots_a_nonland_card_of_three_and_gives_the_rest(bool yes)
    {
        var game = Start(new Do("Ox", yes: yes));
        var all = Deck(game, "Forest Ox:3 Elk:2 Yak:1");
        if (!yes) Say(game, "exile", "no");
        Play(game, "Make Your Own Luck", "{3}{G}{U}");
        Assert.Equal(yes ? "Hand,Exile,Hand,Library" : "Hand,Hand,Hand,Library", Zones(game, all));
        if (!yes) return;
        Assert.DoesNotContain("Forest", Offer(game));
        Assert.False(Playable(game, all[1]));
        Turn(game, P1);
        Assert.False(Playable(game, all[1]));
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.False(Playable(game, all[1]));
        Begin(game, Step.Main1);
        As(game, all[1], "");
        Assert.Equal(Zone.Battlefield, In(game, all[1]));
    }

    [Theory]
    [InlineData("A|C", "A,C")]
    [InlineData("A", "A")]
    public void Uncovered_Clues_takes_up_to_two_spells_of_four(string chosen, string hand)
    {
        var game = Start(new Do(chosen, few: true));
        Deck(game, "A:1:Instant B:3 C:2:Sorcery D:1:Instant E:1:Instant");
        Play(game, "Uncovered Clues", "{2}{U}");
        Assert.Equal((hand, hand == "A" ? "B,C,D" : "B,D"), (HandOf(game), Bottoms(game, hand == "A" ? 3 : 2)));
        Assert.Equal(("A,C,D", "E"), (Offers(game)[0], Topmost(game)));
    }

    [Fact]
    public void Panther_Pounce_investigates_for_a_player_and_readies_a_flying_creature()
    {
        var game = Start(new Do("P1|Mine"));
        var mine = Mine(game);
        Tire(game, mine);
        Play(game, "Panther Pounce", "{W}");
        Assert.Equal((1, 0, "3/2", true, false), (On(game, "Clue", P1), On(game, "Clue"), PT(game, mine), Has(game, mine, "Flying"), Tapped(game, mine)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("{2}{G}{G}", true, Zone.Battlefield, 0)]
    [InlineData("{2}{G}{G}", false, Zone.Graveyard, 4)]
    [InlineData("{2}{G}{R}", true, Zone.Graveyard, 4)]
    public void Tariff_taxes_each_players_dearest_creature_its_mana_cost(string pool, bool yes, Zone zone, int left)
    {
        var game = Start(new Do("Tie"), new Do(yes: yes));
        var (dear, cheap, tie, other) = (Foe(game, name: "Dear", cost: "{2}{G}{G}"), Foe(game, name: "Cheap", cost: "{1}"), Mine(game, name: "Tie", cost: "{3}"), Mine(game, name: "Other", cost: "{2}{R}"));
        Pool(game, "{1}{W}");
        Pool(game, pool, P1);
        var it = Held(game, "Tariff");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((zone, "Battlefield,Graveyard,Battlefield", left), (In(game, dear), Zones(game, cheap, tie, other), game.P1().Pool.Total));
    }

    [Fact]
    public void Judgment_of_Alexander_prevents_your_opponents_damage_and_a_commander_strikes_back()
    {
        var game = Start();
        var (foe, mine) = (Foe(game, 3, 20), Mine(game, 1, 9));
        Play(game, "Judgment of Alexander", "{2}{W}");
        Hit(game, foe, P0, 3, combat: false);
        Shot(game, "Shock", "{R}", "P0", P1);
        Assert.Equal((20, 0), (Life(game), Damage(game, foe)));
        Hit(game, foe, mine, 1);
        Hit(game, mine, P0, 1);
        Assert.Equal((19, 1), (Life(game), Damage(game, mine)));
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void Prismatic_Strands_prevents_all_damage_by_sources_of_a_color()
    {
        var game = Start(new Do("White", says: "Red"));
        var (red, green, mine) = (Foe(game, name: "Red", cost: "{R}"), Foe(game), Mine(game, 1, 9));
        var it = Play(game, "Prismatic Strands", "{2}{W}");
        Hit(game, red, P0, 3);
        Hit(game, red, mine, 3);
        Hit(game, red, P1, 3);
        Hit(game, green, P0, 2);
        Assert.Equal(("18:20", 0), (Lives(game), Damage(game, mine)));
        Assert.False(For(game, it, "", "with flashback"));
        var white = Mine(game, name: "White", cost: "{W}");
        As(game, it, "", "with flashback");
        Assert.Equal((true, Zone.Exile), (Tapped(game, white), In(game, it)));
        Turn(game, P1);
        Hit(game, red, P0, 3);
        Assert.Equal(15, Life(game));
    }

    [Fact]
    public void Flashback_gives_a_spell_in_your_graveyard_flashback_for_its_mana_cost()
    {
        var game = Start(new Do("Divination"));
        var (card, other, theirs) = (Grave(game, "Divination"), Grave(game, "Opt"), Grave(game, "Divination", P1));
        Grave(game, Creature("Bear"));
        Play(game, "Flashback", "{R}");
        Assert.Equal("Divination,Opt", Offer(game));
        Assert.Equal((false, false, false), (For(game, card, "{1}{U}"), For(game, other, "{U}"), For(game, theirs, "{2}{U}")));
        As(game, card, "{2}{U}", "with flashback");
        Assert.Equal((2, Zone.Exile), (Hand(game), In(game, card)));
        var late = Grave(game, "Divination");
        Play(game, "Flashback", "{R}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, late, "{2}{U}"));
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(0, 2)]
    public void Spoils_of_the_Hunt_strengthens_by_the_treasure_mana_spent(int treasures, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        for (var i = 0; i < treasures; i++) Cast(game, "Strike It Rich");
        As(game, "Spoils of the Hunt", treasures == 0 ? "{2}{G}" : "{G}");
        Assert.Equal((damage, $"{2 + treasures}/2", 0), (Damage(game, foe), PT(game, mine), Damage(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Swarmyard_Massacre_shrinks_the_others_for_each_of_your_vermin()
    {
        var game = Start();
        var (rat, both, bear, foe, spider) = (Mine(game, 2, 9, "Rat", "Rat"), Mine(game, 2, 9, "Both", "Rat Squirrel"), Mine(game, 2, 9), Foe(game, 2, 9), Foe(game, 2, 9, "Spider", "Spider"));
        Play(game, "Swarmyard Massacre", "{3}{B}{B}");
        Assert.Equal("1/1 Green Creature Squirrel, 1/1 Green Creature Squirrel", Made(game));
        Assert.Equal("2/9 2/9 -2/5 -2/5 2/9", string.Join(" ", new[] { rat, both, bear, foe, spider }.Select(x => PT(game, x))));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, bear));
    }

    [Theory]
    [InlineData("{2}{G}{G}", "2,0,0")]
    [InlineData("{4}{G}{G}", "2,2,2")]
    public void Strength_of_the_Tajuru_puts_X_counters_on_a_creature_more_for_each_kick(string mana, string counters)
    {
        var game = Start(new Do("A|B|C", number: 2));
        var all = new[] { Mine(game, name: "A"), Mine(game, name: "B"), Foe(game, name: "C") };
        As(game, "Strength of the Tajuru", mana);
        Assert.Equal(counters, Counted(game, "+1/+1", all));
    }

    [Fact]
    public void Gideons_Sacrifice_has_one_permanent_take_all_damage_to_you_and_yours()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, walker, foe) = (Mine(game, 1, 9), Mine(game, 1, 9, "Other"), Walker(game), Foe(game));
        Play(game, "Gideon's Sacrifice", "{W}");
        Hit(game, foe, P0, 2);
        Hit(game, foe, other, 1);
        Hit(game, foe, walker, 1);
        Hit(game, foe, mine, 1);
        Hit(game, mine, P1, 1);
        Assert.Equal(("20:19", 5, 0, 5), (Lives(game), Damage(game, mine), Damage(game, other), Counters(game, walker, "loyalty")));
        game.MoveToZone(mine, Zone.Hand);
        Hit(game, foe, P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Dont_Blink_shuffles_creatures_entering_from_exile_into_their_library()
    {
        var game = Start(new Do("Mine"));
        var (mine, exiled) = (Mine(game), Exiled(game, Creature("Ox", cost: "{3}"), P1));
        Play(game, "Don't Blink", "{1}{U}");
        Cast(game, "Cloudshift");
        Assert.Equal((Zone.Library, true), (In(game, mine), game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P0)));
        game.MoveToZone(exiled, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal((Zone.Library, true), (In(game, exiled), game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P1)));
        var plain = Cast(game, Creature("Yak"));
        var stone = Exiled(game, Thing("Stone", "{2}", "Artifact"));
        game.MoveToZone(stone, Zone.Battlefield, P0);
        Assert.Equal("Battlefield,Battlefield", Zones(game, plain, stone));
        Turn(game, P1);
        var late = Exiled(game, Creature("Late"));
        game.MoveToZone(late, Zone.Battlefield, P0);
        Assert.Equal(Zone.Battlefield, In(game, late));
    }

    [Fact]
    public void Dont_Blink_shuffles_a_creature_cast_from_exile_and_cycles()
    {
        var game = Start();
        var ox = Deck(game, "Ox:3")[0];
        Cast(game, "Act on Impulse");
        Play(game, "Don't Blink", "{1}{U}");
        As(game, ox, "{3}");
        Assert.Equal(Zone.Library, In(game, ox));
        var it = Held(game, "Don't Blink");
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, "1-1"), (In(game, it), Flow(game)));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(2, 0)]
    public void Noggin_Whack_takes_two_of_three_revealed(int held, int left)
    {
        var game = Start(new Do("P1|C|D"));
        foreach (var x in "ABCDE"[..held]) Held(game, Trick(name: x.ToString()), P1);
        Say(game, "Choose", "C|D|E", P1);
        var it = Held(game, "Noggin Whack");
        Hit(game, Mine(game, name: "Plain"), P1, 1);
        Assert.False(For(game, it, "{1}{B}", "with prowl"));
        Hit(game, Mine(game, type: "Rogue"), P1, 1);
        As(game, it, "{1}{B}", "with prowl");
        Assert.Equal((left, held == 5 ? "C,D" : "A,B"), (Hand(game, P1), GraveOf(game, P1)));
        if (held == 5) Assert.Equal("C,D,E", Offers(game).Last());
    }

    [Fact]
    public void Gifts_Ungiven_finds_four_of_different_names_and_the_opponent_buries_two()
    {
        var game = Start(new Do("A|B|C|D"), new Do("B|C"));
        var all = Deck(game, "A:1 B:1 C:1 D:1 A:1");
        Play(game, "Gifts Ungiven", "{3}{U}");
        Assert.Equal(("Hand,Graveyard,Graveyard,Hand", Zone.Library, true), (Zones(game, all[..4]), In(game, all[4]), Shuffled(game)));
    }

    [Fact]
    public void Gifts_Ungiven_with_two_cards_found_buries_both()
    {
        var game = Start(new Do("P1|A|B", few: true));
        var all = Deck(game, "A:1 B:1 C:1");
        Of(game).Says = (state, x) => x is ChooseTargets t && t.Candidates.Any(y => y.IsObject && state.Object(y.Object.Value).Zone == Zone.Library) ? DecisionResponse.Of(t.Candidates.Where(y => Name(state, y) is "A" or "B").Take(t.Max)) : null;
        Play(game, "Gifts Ungiven", "{3}{U}");
        Assert.Equal(("Graveyard,Graveyard,Library", 0), (Zones(game, all), Hand(game)));
    }

    [Theory]
    [InlineData("A:1 B:1 C:1", 1)]
    [InlineData("A:1 B:1 B:1", 0)]
    public void Signal_the_Clans_keeps_one_of_three_different_creature_cards_at_random(string library, int kept)
    {
        var game = Start();
        game.Emit(new LibraryShuffled(P0, []));
        var all = Deck(game, library);
        Play(game, "Signal the Clans", "{R}{G}");
        Assert.Equal((kept, 3 - kept, true), (Hand(game), all.Count(x => In(game, x) == Zone.Library), Shuffled(game)));
    }

    [Fact]
    public void Blaze_of_Glory_has_a_creature_block_every_attacker()
    {
        var game = Start(new Do("Foe"));
        var (a, b, c) = (Mine(game, 1, 1, "A"), Mine(game, 1, 1, "B"), Mine(game, 1, 1, "C", keywords: "Flying"));
        var foe = Foe(game, 3, 9);
        var it = Held(game, "Blaze of Glory");
        Assert.False(For(game, it, "{W}"));
        Declare(game, a, b, c);
        As(game, it, "{W}");
        Blocks(game);
        Assert.False(For(game, Held(game, "Blaze of Glory"), "{W}"));
        Go(game, Step.CombatDamage);
        Assert.Equal((19, 2), (Life(game, P1), Damage(game, foe)));
        Assert.Equal(Zone.Battlefield, In(game, c));
    }

    [Fact]
    public void Savage_Summoning_gives_the_next_creature_spell_flash_a_counter_and_safety()
    {
        var game = Start();
        Turn(game, P1);
        var (ox, trick, next) = (Held(game, Creature("Ox", cost: "{3}")), Held(game, Trick()), Held(game, Creature("Next", cost: "{2}")));
        var it = As(game, "Savage Summoning", "{G}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((false, true), (Playable(game, trick, "{1}"), Playable(game, ox, "{3}")));
        As(game, ox, "{3}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((Zone.Battlefield, 1, false), (In(game, ox), Counters(game, ox), Playable(game, next, "{2}")));
        Turn(game, P0);
        Assert.Equal(0, Counters(game, As(game, next, "{2}")));
    }

    [Fact]
    public void New_Blood_takes_a_creature_and_rewrites_a_creature_type_as_vampire()
    {
        var game = Start(new Do("Goblin King"));
        Of(game).Says = (_, x) => x is ChooseOne one && one.Options.Contains("Goblin") ? DecisionResponse.Choose(one.Options.IndexOf("Goblin")) : null;
        var it = Held(game, "New Blood");
        var king = Put(game, "Goblin King", P1);
        Assert.False(For(game, it, "{2}{B}{B}"));
        var (vampire, goblin) = (Mine(game, type: "Vampire"), Mine(game, name: "Gob", type: "Goblin"));
        As(game, it, "{2}{B}{B}");
        Assert.Equal((P0, true, "Vampire"), (Whose(game, king), Tapped(game, vampire), string.Join(",", Now(game, king).Subtypes)));
        Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, vampire), PT(game, goblin), PT(game, king)));
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, king));
    }

    [Theory]
    [InlineData(false, "Battlefield,Battlefield")]
    [InlineData(true, "Graveyard,Battlefield")]
    public void VATS_destroys_nothing_once_toughness_differs_but_a_single_target_it_does(bool alone, string zones)
    {
        var game = Start(new Do(alone ? "A" : "A|B", few: true));
        var (a, b) = (Foe(game, 1, 3, "A"), Foe(game, 2, 3, "B"));
        As(game, "V.A.T.S.", "{2}{B}{B}", settle: false);
        game.Emit(new CountersChanged(a, "+1/+1", 1));
        Settle(game);
        Assert.Equal(zones, Zones(game, a, b));
    }

    [Fact]
    public void Cleansing_Meditation_returns_an_aura_onto_something()
    {
        var game = Start(new Do("Foe"));
        for (var i = 0; i < 7; i++) Grave(game, Trick());
        var foe = Foe(game);
        var aura = Wear(game, "Pacifism", foe);
        Play(game, "Cleansing Meditation", "{1}{W}{W}");
        Assert.Equal((Zone.Battlefield, foe), (In(game, aura), game.State.Object(aura).AttachedTo));
    }

    [Theory]
    [InlineData("{R}", "20:18")]
    [InlineData("{1}", "20:20")]
    public void Honorable_Passage_answers_a_spell_on_the_stack(string mana, string lives)
    {
        var game = Start();
        if (mana == "{R}") { Say(game, "target", "P0", P1); As(game, "Shock", "{R}", by: P1, settle: false); }
        else { Say(game, "target", "P0", P1); Pool(game, "{1}", P1); Put(game, "Aeolipile", P1); var it = game.State.Battlefield.Single().Id; game.Take(Abilities(game, it, P1).First(), P1); }
        Say(game, "source", "Shock|Aeolipile");
        Shot(game, "Honorable Passage", "{1}{W}", "P0");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Doc_Samson_adds_to_the_loyalty_a_planeswalker_enters_with()
    {
        var game = Start();
        Put(game, "Doc Samson, Super Psychiatrist");
        Assert.Equal(4, Counters(game, As(game, "Jace Beleren", "{1}{U}{U}"), "loyalty"));
    }

    [Fact]
    public void Aquamorph_Entity_copied_as_a_creature_enters_is_chosen_anew_and_otherwise_keeps_its_size()
    {
        var game = Start(new Do("Aquamorph Entity", says: "5/1"));
        var it = Play(game, "Aquamorph Entity", "{2}{U}{U}");
        Of(game).Says = (_, x) => x is ChooseOne one && one.Options.Any(y => y.Contains("1/5")) ? DecisionResponse.Choose(one.Options.FindIndex(y => y.Contains("1/5"))) : null;
        Assert.Equal(("5/1", "1/5"), (PT(game, it), PT(game, Play(game, "Clone", "{3}{U}"))));
    }

    [Fact]
    public void Aquamorph_Entity_copied_by_a_creature_already_there_gives_its_size()
    {
        var game = Start(new Do("Aquamorph Entity", says: "1/5"));
        Play(game, "Aquamorph Entity", "{2}{U}{U}");
        var mine = Mine(game);
        Back(game, "Augmenter Pugilist // Echoing Equation", "{3}{U}{U}");
        Assert.Equal("1/5", PT(game, mine));
    }

    [Fact]
    public void Primal_Clay_copied_by_a_creature_already_there_gives_its_shape()
    {
        var game = Start(new Do("Primal Clay", says: "2/2"));
        Play(game, "Primal Clay", "{4}");
        var mine = Mine(game, 5, 5);
        Back(game, "Augmenter Pugilist // Echoing Equation", "{3}{U}{U}");
        Assert.Equal(("2/2", true), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Fact]
    public void Slumbering_Trudge_put_onto_the_battlefield_has_an_X_of_0()
    {
        var game = Start();
        var it = Enter(game, "Slumbering Trudge");
        Assert.Equal((3, true), (Counters(game, it, "stun"), Tapped(game, it)));
    }

    [Fact]
    public void Alhammarret_names_nothing_where_only_lands_are_held()
    {
        var game = Start();
        var land = Held(game, "Forest", P1);
        Play(game, "Alhammarret, High Arbiter", "{5}{U}{U}");
        Assert.Empty(Of(game).Asked.OfType<ChooseOne>());
        var late = Held(game, "Shock", P1);
        Assert.Equal((true, Zone.Hand), (CanCast(game, late, P1), In(game, land)));
    }

    [Fact]
    public void Approach_of_the_Second_Sun_goes_to_the_bottom_of_a_small_library()
    {
        var game = Start();
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Take(3).ToImmutableList()));
        var it = Play(game, "Approach of the Second Sun", "{6}{W}");
        Assert.Equal((3, 4, false), (game.P0().Library.IndexOf(it), Library(game), game.State.Over));
    }

    [Fact]
    public void Chain_Assassination_draws_though_its_target_survives()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, keywords: "Indestructible");
        Dies(game, Token(game, P1));
        Play(game, "Chain Assassination", "{2}{B}{B}");
        Assert.Equal((Zone.Battlefield, 1), (In(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData("Big", 0, Zone.Exile)]
    [InlineData("Foe", 0, Zone.Graveyard)]
    public void Orims_Thunder_deals_no_damage_where_either_target_is_gone(string gone, int damage, Zone zone)
    {
        var game = Start(new Do("Big|Foe"));
        var (big, foe) = (Put(game, Thing("Big", "{4}", "Artifact"), P1), Foe(game, 1, 9));
        As(game, "Orim's Thunder", "{2}{W}{R}", settle: false);
        game.MoveToZone(gone == "Big" ? big : foe, Zone.Exile);
        Settle(game);
        Assert.Equal((zone, damage), (In(game, big), Damage(game, foe)));
    }

    [Fact]
    public void Nissas_Judgment_may_support_without_striking()
    {
        var game = Start(new Do("Mine", few: true));
        var mine = Mine(game);
        Play(game, "Nissa's Judgment", "{4}{G}");
        Assert.Equal(1, Counters(game, mine));
    }

    [Fact]
    public void Emeria_Shepherd_asks_of_the_hand_and_for_a_plains_of_the_battlefield()
    {
        var game = Start();
        Put(game, "Emeria Shepherd");
        Grave(game, Thing("Stone", "{2}", "Artifact"));
        PlayLand(game, "Forest");
        Assert.DoesNotContain("battlefield", Of(game).Asked.OfType<YesNo>().Single().Prompt);
        Grave(game, Thing("Stone", "{2}", "Artifact"));
        Turn(game, P0);
        PlayLand(game, "Plains");
        Assert.Equal((3, true), (Of(game).Asked.OfType<YesNo>().Count(), Of(game).Asked.OfType<YesNo>().Last().Prompt.Contains("to the battlefield")));
    }

    [Theory]
    [InlineData("Mystic Retrieval", "{2}{R}")]
    [InlineData("Dryad's Revival", "{4}{G}")]
    public void Sorceresss_Schemes_and_its_like_cant_target_themselves_from_the_graveyard(string card, string flashback)
    {
        var game = Start(new Do($"{card}|Opt"));
        var it = Grave(game, card);
        Assert.False(For(game, it, flashback, "with flashback"));
        var opt = Grave(game, "Opt");
        As(game, it, flashback, "with flashback");
        Assert.Equal((Zone.Hand, Zone.Exile), (In(game, opt), In(game, it)));
    }

    [Fact]
    public void Honorable_Passages_like_Circle_of_Protection_Red_may_choose_a_source_sacrificed_for_its_ability()
    {
        var game = Start();
        var it = Put(game, "Mogg Fanatic", P1);
        var circle = Put(game, "Circle of Protection: Red");
        Say(game, "target", "P0", P1);
        Pool(game, "", P1);
        game.Take(Abilities(game, it, P1).Single(), P1);
        Say(game, "source", "Mogg Fanatic");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pay(game, circle, "{1}");
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Glimmer_Seekers_like_Vraska_the_Cutting_Glare_does_nothing_at_all_once_its_condition_fails(bool loses, int treasures)
    {
        var game = Start(new Do("Foe"));
        var lands = Enumerable.Range(0, 6).Select(_ => Put(game, "Forest")).ToList();
        var foe = Foe(game);
        Put(game, "Vraska, the Cutting Glare");
        Before(game, () => { if (loses) game.MoveToZone(lands[0], Zone.Graveyard); });
        Assert.Equal((loses ? Zone.Battlefield : Zone.Graveyard, treasures), (In(game, foe), On(game, "Treasure", P1)));
    }
}
