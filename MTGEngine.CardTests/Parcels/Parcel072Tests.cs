using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 072: creatures strengthened or weakened for a turn by what enters, attacks, blocks, dies or is cast, and +1/+1 counters put on others.</summary>
public sealed class Parcel072Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>What all its attackers attack, if not the other player.</summary>
        public TargetRef? Against;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAttackers attack && Against is { } aim)
                return new DecisionResponse(Attacks: [.. attack.Candidates.Where(x => rest.Attacking?.Contains(x) != false).Select(x => (x, aim))]);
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

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static string Surveiled(Game game) => Scried(game, surveil: true);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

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
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().OrderByDescending(x => x.Alternative == -1).First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void Land(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == card), by ?? P0);
        Settle(game);
    }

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

    static void Unmask(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Encore" or "Crew" or "Convoke" or "Megamorph" or "Evoke" or "Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    static void Top1(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
    }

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

    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Takes the modes with these words, in turn; else answers as its <see cref="Do"/>.</summary>
    sealed class Modes(Do rest, params string[] words) : IDecisionMaker
    {
        int _at;

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne one && one.Prompt.StartsWith("Choose a mode") && _at < words.Length
            ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(words[_at], StringComparison.OrdinalIgnoreCase)) is var found && _at++ >= 0 ? found : 0) : rest.Decide(state, decision);
    }

    static ObjectId Cycle(Game game, string name, string mana, bool settle = true)
    {
        var id = Held(game, name);
        Pay(game, id, mana, "cycling", settle: settle);
        return id;
    }

    /// <summary>P1's turn, in which these attack; what they trigger has resolved.</summary>
    static void Beset(Game game, params ObjectId[] attackers)
    {
        Turn(game, P1);
        Declare(game, attackers);
        Assert.Equal(attackers.Length, game.State.Battlefield.Count(x => x.Attacking));
    }

    static CardDefinition Gear(string name = "Golem", int power = 2, int toughness = 2, string type = "Golem") => Body(name, power, toughness, type, "{2}") with { Types = ["Artifact", "Creature"] };

    // ---- Until end of turn: one target ----

    [Fact]
    public void Aphetto_Exterminator_weakens_a_creature_when_turned_face_up_only()
    {
        var game = Start(new Do("Big"));
        var (big, small) = (Foe(game, 5, 5, "Big"), Foe(game));
        var it = Way(game, "Aphetto Exterminator", "{3}", "face down");
        Assert.Equal("2/2; 5/5", Is(game, it, big));
        Unmask(game, it, "{3}{B}");
        Assert.Equal("3/1; 2/2; 2/2", Is(game, it, big, small));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, big));
        Turn(game, P0);
        Play(game, "Aphetto Exterminator", "{2}{B}");
        Assert.Equal("5/5", PT(game, big));
    }

    [Fact]
    public void Resounding_Roar_strengthens_a_creature_and_more_when_cycled_before_the_draw()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Resounding Roar", "{1}{G}");
        Assert.Equal(("5/5", 0), (PT(game, mine), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0);
        var it = Cycle(game, "Resounding Roar", "{5}{R}{G}{W}", settle: false);
        Top1(game);
        Assert.Equal(("8/8", 0, Zone.Graveyard), (PT(game, mine), Hand(game), In(game, it)));
        Settle(game);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Resounding_Roar_is_cycled_without_any_creature()
    {
        var game = Start();
        Cycle(game, "Resounding Roar", "{5}{R}{G}{W}");
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("{W}", false, 1, "", 20, "2/2")]
    [InlineData("{U}", false, 0, "2", 20, "2/2")]
    [InlineData("{R}", false, 0, "", 17, "2/2")]
    [InlineData("{G}", false, 0, "", 20, "6/6")]
    [InlineData("{R}{G}", false, 0, "", 17, "6/6")]
    [InlineData("{1}", false, 0, "", 20, "2/2")]
    [InlineData("{R}{G}", true, 0, "", 20, "2/2")]
    public void Aragorn_the_Uniter_answers_each_color_of_your_spells(string cost, bool theirs, int soldiers, string scried, int life, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Aragorn, the Uniter", "{R}{G}{W}{U}");
        Assert.Equal(("5/5", 20, 0), (PT(game, it), Life(game, P1), Tokens(game).Count));
        Spell(game, cost, by: theirs ? P1 : P0);
        Assert.Equal((string.Join(", ", Enumerable.Repeat("1/1 White Creature Human Soldier", soldiers)), scried, $"20:{life}", size), (Made(game), Scried(game), Lives(game), PT(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("", "3/3")]
    [InlineData("Cleric Wizard,Cleric", "5/5")]
    [InlineData("Warrior,Warrior", "3/3")]
    [InlineData("Cleric,Rogue,Wizard,Rogue", "6/6")]
    public void Kabira_Outrider_strengthens_a_creature_by_your_party(string friends, string size)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, type: "Rogue"));
        foreach (var type in friends.Split(',').Where(x => x != "")) Mine(game, name: type, type: type);
        var it = Play(game, "Kabira Outrider", "{3}{W}");
        Assert.Equal($"3/3; {size}; 2/2", Is(game, it, mine, foe));
        Mine(game, type: "Wizard Rogue Cleric", name: "Late");
        Assert.Equal(size, PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true, "1/2")]
    [InlineData(false, "2/2")]
    public void Ant_Mans_Air_Force_weakens_up_to_one_creature_as_it_attacks(bool some, string size)
    {
        var game = Start(new Do(some ? "Foe" : "", few: !some));
        var foe = Foe(game);
        var it = Play(game, "Ant-Man's Air Force", "{1}{U}");
        Assert.Equal("2/1 Flying; 2/2", Is(game, it, foe));
        Declare(game, it);
        Assert.Equal("2/1 Flying; " + size, Is(game, it, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Offender_at_Large_strengthens_as_it_enters_or_is_turned_face_up()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var hidden = Way(game, "Offender at Large", "{3}", "face down");
        Assert.Equal("2/2 Ward; 2/2", Is(game, hidden, mine));
        Unmask(game, hidden, "{4}{R}");
        Assert.Equal("5/4; 4/2", Is(game, hidden, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0);
        Assert.Equal("5/4; 4/2", Is(game, Play(game, "Offender at Large", "{4}{R}"), mine));
    }

    [Fact]
    public void Offender_at_Large_may_strengthen_nobody()
    {
        var game = Start(new Do(few: true));
        var mine = Mine(game);
        Assert.Equal("5/4; 2/2", Is(game, Play(game, "Offender at Large", "{4}{R}"), mine));
    }

    // ---- Until end of turn: all of a kind ----

    [Fact]
    public void Elvish_Dreadlord_weakens_all_but_Elves_as_it_dies()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 4, 4), Foe(game, 4, 4), Foe(game, 4, 4, type: "Elf"), Foe(game, 3, 3)];
        var it = Play(game, "Elvish Dreadlord", "{3}{B}{B}");
        Assert.Equal("3/3 Deathtouch; 4/4", Is(game, it, all[0]));
        Dies(game, it);
        var late = Foe(game);
        Assert.Equal(("1/1 1/1 4/4 2/2", Zone.Graveyard), (PTs(game, all[0], all[1], all[2], late), In(game, all[3])));
        Turn(game, P1);
        Assert.Equal("4/4 4/4", PTs(game, all[0], all[1]));
    }

    [Fact]
    public void Elvish_Dreadlord_has_an_encore()
    {
        var game = Start();
        var foe = Foe(game, 4, 4);
        var it = Grave(game, "Elvish Dreadlord");
        OnlyAsASorcery(game, it, "{5}{B}{B}");
        Pay(game, it, "{5}{B}{B}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((Zone.Exile, "3/3 Black Creature Elf Zombie", "3/3 Deathtouch,Haste"), (In(game, it), Looks(game, token), Is(game, token)));
        Fight(game, []);
        Assert.Equal((17, "4/4"), (Life(game, P1), PT(game, foe)));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal("1/1", PT(game, foe));
    }

    [Fact]
    public void Inner_Demon_makes_a_Demon_and_weakens_the_rest()
    {
        var game = Start(new Do("Mine"));
        var (mine, big, small, demon) = (Mine(game), Foe(game, 3, 3, "Big"), Foe(game), Foe(game, 3, 3, "Fiend", "Demon"));
        var it = Play(game, "Inner Demon", "{2}{B}{B}");
        var late = Foe(game);
        Assert.Equal(("4/4 Green Creature Bear Demon", "4/4 Flying; 1/1; 3/3; 2/2", Zone.Graveyard), (Looks(game, mine), Is(game, mine, big, demon, late), In(game, small)));
        Turn(game, P1);
        Assert.Equal("4/4 Flying; 3/3", Is(game, mine, big));
        Dies(game, it);
        Assert.Equal(("2/2 Green Creature Bear", "2/2"), (Looks(game, mine), Is(game, mine)));
    }

    [Fact]
    public void Noxious_Ghoul_weakens_all_but_Zombies_with_each_Zombie()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 5, 5), Foe(game, 5, 5), Foe(game, 5, 5, type: "Zombie")];
        var it = Play(game, "Noxious Ghoul", "{3}{B}{B}");
        Assert.Equal("3/3 4/4 4/4 5/5", PTs(game, [it, .. all]));
        Come(game, Bear);
        Assert.Equal("3/3 4/4 4/4 5/5", PTs(game, [it, .. all]));
        Come(game, Body("Shambler", type: "Zombie"), P1);
        Assert.Equal("3/3 3/3 3/3 5/5", PTs(game, [it, .. all]));
        Turn(game, P1);
        Assert.Equal("3/3 5/5 5/5 5/5", PTs(game, [it, .. all]));
    }

    [Fact]
    public void Honored_Crop_Captain_strengthens_the_other_attackers()
    {
        var game = Start();
        var it = Play(game, "Honored Crop-Captain", "{R}{W}");
        var (one, two, home) = (Mine(game), Mine(game), Mine(game));
        Declare(game, it, one, two);
        Assert.Equal("3/2 3/2 3/2 2/2", PTs(game, it, one, two, home));
        Turn(game, P1);
        Assert.Equal("3/2 2/2", PTs(game, it, one));
    }

    [Fact]
    public void Phyrexian_Driver_strengthens_the_other_Mercenaries()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, type: "Mercenary"), Foe(game, type: "Mercenary"), Mine(game)];
        var it = Play(game, "Phyrexian Driver", "{2}{B}");
        Assert.Equal("1/1 3/3 3/3 2/2", PTs(game, [it, .. all]));
        Turn(game, P1);
        Assert.Equal("1/1 2/2 2/2 2/2", PTs(game, [it, .. all]));
    }

    [Theory]
    [InlineData(0, "1/1")]
    [InlineData(1, "1/1 3/3")]
    [InlineData(3, "1/1 5/5 5/5 5/5")]
    public void Marton_Stromgald_leads_an_attack_or_a_block(int others, string sizes)
    {
        var game = Start();
        var it = Play(game, "Márton Stromgald", "{2}{R}{R}");
        ObjectId[] team = [it, .. Enumerable.Range(1, others).Select(x => Mine(game, name: $"M{x}"))];
        var home = Mine(game, name: "Home");
        Declare(game, team);
        Assert.Equal(sizes + " 2/2", PTs(game, [.. team, home]));
        ObjectId[] raid = [.. Enumerable.Range(0, others + 1).Select(x => Foe(game, 1, 9, $"F{x}"))];
        Turn(game, P1, Step.Untap);
        Assert.Equal("1/1 2/2", PTs(game, it, home));
        foreach (var id in team) game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(P1));
        Declare(game, raid);
        Blocks(game, [.. team.Zip(raid)]);
        Assert.Equal(sizes + " 2/2 1/9", PTs(game, [.. team, home, raid[0]]));
    }

    [Fact]
    public void Blaring_Captain_fetches_its_partner_and_strengthens_attacking_Warriors()
    {
        var game = Start(new Do("P0|Blaring Recruiter"));
        Top(game, "Blaring Recruiter");
        var it = Play(game, "Blaring Captain", "{3}{B}");
        Assert.Equal(("Blaring Recruiter", 40), (HandOf(game), Library(game)));
        ObjectId[] team = [it, Mine(game, type: "Warrior"), Mine(game)];
        var home = Mine(game, type: "Warrior");
        Declare(game, team);
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, [.. team, home]));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, it, team[1]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goblin_Pyromancer_fires_up_all_Goblins_and_destroys_them_if_it_is_there_at_the_end(bool stays)
    {
        var game = Start();
        ObjectId[] all = [Mine(game, type: "Goblin"), Foe(game, type: "Goblin"), Mine(game)];
        var it = Play(game, "Goblin Pyromancer", "{3}{R}");
        Assert.Equal("5/2 5/2 5/2 2/2", PTs(game, [it, .. all]));
        if (!stays) Dies(game, it);
        Go(game, Step.End);
        Assert.Equal(stays ? "Graveyard,Graveyard,Battlefield" : "Battlefield,Battlefield,Battlefield", Zones(game, all));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Goblin_Pyromancer_destroys_Goblins_at_their_end_step_too()
    {
        var game = Start();
        Put(game, "Goblin Pyromancer");
        Turn(game, P1);
        var goblin = Foe(game, type: "Goblin");
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, 0), (In(game, goblin), On(game, "Goblin Pyromancer")));
    }

    [Fact]
    public void Gempalm_Strider_strengthens_all_Elves_when_cycled()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, type: "Elf"), Foe(game, type: "Elf"), Mine(game)];
        Assert.Equal("2/2", Is(game, Play(game, "Gempalm Strider", "{1}{G}")));
        Assert.Equal("2/2 2/2 2/2", PTs(game, all));
        Cycle(game, "Gempalm Strider", "{2}{G}{G}", settle: false);
        Top1(game);
        Assert.Equal(("4/4 4/4 2/2", 0), (PTs(game, all), Hand(game)));
        Settle(game);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2", PTs(game, all));
    }

    [Fact]
    public void Mantle_of_Leadership_strengthens_its_bearer_with_each_creature_that_enters()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Turn(game, P1);
        Play(game, "Mantle of Leadership", "{1}{W}");
        Assert.Equal("2/2", PT(game, mine));
        Come(game, Bear, P1);
        Assert.Equal("4/4", PT(game, mine));
        Come(game, Thing("Stone", "{1}", "Artifact"));
        Assert.Equal("4/4", PT(game, mine));
        Come(game, Bear);
        Assert.Equal("6/6 2/2", PTs(game, mine, other));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Leering_Emblem_strengthens_its_bearer_with_each_of_your_spells()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Leering Emblem", "{2}");
        Spell(game, "{1}");
        Assert.Equal("2/2 2/2", PTs(game, mine, other));
        Pay(game, it, "{2}", "equip");
        Assert.Equal((mine, "2/2"), (game.State.Object(it).AttachedTo, PT(game, mine)));
        var spell = Spell(game, "{1}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, "4/4"), (In(game, spell), PT(game, mine)));
        Settle(game);
        Spell(game, "{1}", by: P1);
        Assert.Equal("4/4 2/2", PTs(game, mine, other));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("mine", "4/2")]
    [InlineData("theirs", "2/2")]
    [InlineData("", "2/2")]
    public void Living_History_makes_a_Spirit_and_strengthens_an_attacker_if_a_card_left_your_graveyard(string left, string size)
    {
        var game = Start(new Do("Mine"));
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        Play(game, "Living History", "{1}{R}");
        Assert.Equal("2/2 White Red Creature Spirit", Made(game));
        if (left != "") game.MoveToZone(Grave(game, Bear, left == "mine" ? P0 : P1), Zone.Exile);
        Settle(game);
        Declare(game, mine);
        Assert.Equal(size + " 2/2", PTs(game, mine, home));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Nivix_Barrier_weakens_an_attacker_from_ambush()
    {
        var game = Start(new Do("Big"));
        var (big, home) = (Foe(game, 5, 5, "Big"), Foe(game, name: "Home"));
        Beset(game, big);
        var it = Play(game, "Nivix Barrier", "{3}{U}");
        Assert.Equal(("0/4 Defender,Flash; 1/5; 2/2", "Big"), (Is(game, it, big, home), Offer(game)));
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, big));
    }

    [Theory]
    [InlineData("now", "1")]
    [InlineData("later", "")]
    [InlineData("other", "")]
    public void Grim_Javelineer_strengthens_an_attacker_and_surveils_if_it_dies(string death, string surveiled)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Grim Javelineer", "{2}{B}");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Declare(game, mine, other);
        Assert.Equal(("3/2 2/2 3/2", "", 40), (PTs(game, mine, other, it), Surveiled(game), Library(game)));
        if (death == "later") Turn(game, P1);
        Dies(game, death == "other" ? other : mine);
        Assert.Equal(surveiled, Surveiled(game));
        if (death != "other") return;
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Telim_Tor_strengthens_all_attackers_with_flanking()
    {
        var game = Start();
        var it = Play(game, "Telim'Tor", "{4}{R}");
        var (knight, bear, home) = (Mine(game, keywords: "Flanking"), Mine(game), Mine(game, keywords: "Flanking"));
        var wall = Foe(game, 1, 5);
        Declare(game, it, knight, bear);
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, it, knight, bear, home));
        Blocks(game, (wall, it));
        Assert.Equal("0/4", PT(game, wall));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, it, knight));
    }

    [Fact]
    public void Kangee_Sky_Warden_helps_flyers_attack_and_block()
    {
        var game = Start();
        var it = Play(game, "Kangee, Sky Warden", "{3}{W}{U}");
        var (bird, bear, home) = (Mine(game, keywords: "Flying"), Mine(game), Mine(game, keywords: "Flying"));
        Assert.Equal("3/3 Flying,Vigilance", Is(game, it));
        Declare(game, it, bird, bear);
        Assert.Equal("5/3 4/2 2/2 2/2", PTs(game, it, bird, bear, home));
        ObjectId[] raid = [Foe(game), Foe(game), Foe(game)];
        Turn(game, P1);
        foreach (var id in new[] { bird, bear }) game.Emit(new Untapped(id));
        Declare(game, raid);
        Assert.Equal("3/3 2/2", PTs(game, it, bird));
        Blocks(game, (it, raid[0]), (bird, raid[1]), (bear, raid[2]));
        Assert.Equal("3/5 2/4 2/2 2/2 2/2", PTs(game, it, bird, bear, home, raid[0]));
        Turn(game, P0);
        Assert.Equal("3/3 2/2", PTs(game, it, bird));
    }

    [Fact]
    public void Martial_Impetus_sends_a_creature_to_attack_and_strengthens_those_beside_it()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, home) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Home"));
        Play(game, "Martial Impetus", "{2}{W}");
        Assert.Equal("3/3 2/2", PTs(game, mine, other));
        Assert.Equal("Mine,Other", Declare(game, other));
        Assert.Equal("3/3 3/3 2/2", PTs(game, mine, other, home));
        Turn(game, P1);
        Assert.Equal("3/3 2/2", PTs(game, mine, other));
    }

    [Fact]
    public void Martial_Impetus_does_not_help_those_who_attack_you()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "Martial Impetus", "{2}{W}");
        Beset(game, foe, other);
        Assert.Equal("3/3 2/2", PTs(game, foe, other));
    }

    [Fact]
    public void Weed_Pruner_Poplar_must_weaken_another_creature()
    {
        var game = Start();
        var it = Play(game, "Weed-Pruner Poplar", "{4}{B}");
        var mine = Mine(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("3/3 2/2", PTs(game, it, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/3 1/1", "Mine"), (PTs(game, it, mine), Offer(game)));
        var foe = Foe(game);
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/3 2/2 1/1", "Foe,Mine"), (PTs(game, it, mine, foe), Offer(game)));
    }

    [Fact]
    public void Flailing_Drake_strengthens_whatever_it_fights()
    {
        var game = Start();
        var it = Play(game, "Flailing Drake", "{3}{G}");
        ObjectId[] birds = [Foe(game, name: "A", keywords: "Flying"), Foe(game, name: "B", keywords: "Flying"), Foe(game, name: "C", keywords: "Flying")];
        Declare(game, it);
        Blocks(game, (birds[0], it), (birds[1], it));
        Assert.Equal(("2/3 Flying", "3/3 3/3 2/2"), (Is(game, it), PTs(game, birds)));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2", PTs(game, birds));
        game.Emit(new Untapped(it));
        Declare(game, birds);
        Blocks(game, (it, birds[2]));
        Assert.Equal("2/3 2/2 2/2 3/3", PTs(game, [it, .. birds]));
    }

    [Fact]
    public void Wild_Defiance_strengthens_your_creatures_aimed_at_by_spells()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Wild Defiance", "{2}{G}");
        Cast(game, "Shock", P1);
        Assert.Equal(("5/5", 2), (PT(game, mine), Damage(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, mine), PT(game, mine)));
        Turn(game, P0);
        Cast(game, Named("Holy Strength"));
        Assert.Equal("3/4", PT(game, mine));
        var ours = Start(new Do("Foe"));
        foe = Foe(ours);
        Put(ours, "Wild Defiance");
        Cast(ours, "Giant Growth");
        Assert.Equal("5/5", PT(ours, foe));
    }

    [Theory]
    [InlineData("Daru Spiritualist", true, "1/3 2/2 2/2")]
    [InlineData("Friend", true, "1/1 2/4 2/2")]
    [InlineData("Bear", false, "1/1 2/2 2/2")]
    public void Daru_Spiritualist_toughens_Clerics_aimed_at(string aim, bool helped, string sizes)
    {
        var game = Start(second: new Do(aim));
        var it = Play(game, "Daru Spiritualist", "{1}{W}");
        var (friend, bear) = (Mine(game, name: "Friend", type: "Cleric"), Mine(game, name: "Bear"));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal((Zone.Battlefield, sizes), (In(game, game.Find(aim).Id), PTs(game, it, friend, bear)));
        Cast(game, "Shock", P1);
        Assert.Equal((helped ? 0 : 1, helped ? Zone.Battlefield : Zone.Graveyard), (Buried(game), In(game, helped ? game.Find(aim).Id : bear)));
        Turn(game, P1);
        Assert.Equal("1/1 2/2", PTs(game, it, friend));
    }

    // ---- Whenever it or another attacks ----

    [Theory]
    [InlineData(1, "3/3 2/2 2/4")]
    [InlineData(2, "2/2 2/2 2/4")]
    public void Agents_of_SHIELD_strengthen_a_lone_attacker(int attackers, string sizes)
    {
        var game = Start();
        var it = Play(game, "Agents of S.H.I.E.L.D.", "{2}{W}");
        ObjectId[] team = [Mine(game), Mine(game)];
        var foe = Foe(game);
        Declare(game, [.. team.Take(attackers)]);
        Assert.Equal(sizes, PTs(game, [.. team, it]));
        Beset(game, foe);
        Assert.Equal("2/2 2/2", PTs(game, foe, team[0]));
    }

    [Fact]
    public void Stinkdrinker_Bandit_strengthens_unblocked_Rogues()
    {
        var game = Start();
        var it = Play(game, "Stinkdrinker Bandit", "{3}{B}");
        ObjectId[] team = [it, Mine(game, name: "Blocked", type: "Rogue"), Mine(game, name: "Free", type: "Rogue"), Mine(game)];
        var wall = Foe(game, 0, 9);
        Declare(game, team);
        Assert.Equal("2/1 2/2 2/2 2/2", PTs(game, team));
        Blocks(game, (wall, team[1]));
        Assert.Equal("4/2 2/2 4/3 2/2", PTs(game, team));
        Turn(game, P1);
        Assert.Equal("2/1 2/2", PTs(game, it, team[2]));
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Rogue", true)]
    [InlineData("Bear", false)]
    public void Stinkdrinker_Bandit_prowls_after_a_Goblins_or_Rogues_hit(string type, bool prowls)
    {
        var game = Start();
        var mine = Mine(game, type: type);
        var it = Held(game, "Stinkdrinker Bandit");
        Assert.False(For(game, it, "{1}{B}"));
        Fight(game, [mine]);
        Go(game, Step.Main2);
        Assert.Equal(prowls, For(game, it, "{1}{B}"));
        Assert.Equal(prowls, For(game, it, "{1}{B}", "with prowl"));
        if (prowls) Assert.Equal(Zone.Battlefield, In(game, As(game, it, "{1}{B}", "with prowl")));
    }

    [Fact]
    public void Sabotage_Strategist_weakens_those_who_attack_you_and_exhausts()
    {
        var game = Start();
        var it = Play(game, "Sabotage Strategist", "{2}{U}{U}");
        var (mine, foe, other, home) = (Mine(game), Foe(game), Foe(game), Foe(game));
        Pay(game, it, "{5}{U}{U}", "exhaust");
        Assert.Equal(("5/5 Flying,Vigilance", false), (Is(game, it), Offered(game, it, "{5}{U}{U}", "exhaust")));
        Declare(game, mine);
        Assert.Equal("2/2", PT(game, mine));
        Beset(game, foe, other);
        Assert.Equal("1/2 1/2 2/2 5/5", PTs(game, foe, other, home, it));
        Turn(game, P0);
        Assert.Equal(("2/2", false), (PT(game, foe), Offered(game, it, "{5}{U}{U}", "exhaust")));
    }

    [Fact]
    public void Briar_Patch_weakens_each_creature_that_attacks_you()
    {
        var game = Start();
        Play(game, "Briar Patch", "{1}{G}{G}");
        var (mine, foe, other, home) = (Mine(game), Foe(game), Foe(game), Foe(game));
        Declare(game, mine);
        Assert.Equal("2/2", PT(game, mine));
        Beset(game, foe, other);
        Assert.Equal("1/2 1/2 2/2", PTs(game, foe, other, home));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Glory Bearers", "{3}{W}", "3/4 2/3 2/2", "3/4 2/2")]
    [InlineData("Fervent Charge", "{1}{R}{W}{B}", "4/4 2/2", "2/2")]
    public void Glory_Bearers_and_Fervent_Charge_strengthen_your_attackers(string card, string cost, string sizes, string after)
    {
        var game = Start();
        var it = Play(game, card, cost);
        var (mine, home, foe) = (Mine(game), Mine(game), Foe(game));
        ObjectId[] team = card == "Glory Bearers" ? [it, mine] : [mine];
        Declare(game, team);
        Assert.Equal(sizes, PTs(game, [.. team, home]));
        Turn(game, P1);
        Assert.Equal(after, PTs(game, team));
        Declare(game, foe);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Slaughter_Singer_strengthens_the_others_with_toxic()
    {
        var game = Start();
        var it = Play(game, "Slaughter Singer", "{G}{W}");
        var (toxic, bear, home) = (Put(game, "Crawling Chorus"), Mine(game), Put(game, "Crawling Chorus"));
        Declare(game, it, toxic, bear);
        Assert.Equal("2/2 2/2 2/2 1/1", PTs(game, it, toxic, bear, home));
        Go(game, Step.DeclareBlockers);
        Strike(game);
        Assert.Equal((14, 3), (Life(game, P1), game.P1().Poison));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, toxic));
    }

    [Fact]
    public void Stonebrow_strengthens_tramplers()
    {
        var game = Start();
        var it = Play(game, "Stonebrow, Krosan Hero", "{3}{R}{G}");
        var (trampler, bear, home) = (Mine(game, keywords: "Trample"), Mine(game), Mine(game, keywords: "Trample"));
        Declare(game, it, trampler, bear);
        Assert.Equal("6/6 Trample; 4/4 Trample; 2/2; 2/2 Trample", Is(game, it, trampler, bear, home));
        Turn(game, P1);
        Assert.Equal("4/4 2/2", PTs(game, it, trampler));
    }

    [Fact]
    public void Chainflail_Centipede_strengthens_itself_or_its_bearer()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Chainflail Centipede", "{2}{B}");
        Assert.Equal("2/2 Black Artifact Creature Equipment Insect", Looks(game, it));
        Declare(game, it, mine);
        Assert.Equal("4/2 2/2", PTs(game, it, mine));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal("2/2", PT(game, it));
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal((mine, "Black Artifact Equipment", "2/2"), (game.State.Object(it).AttachedTo, Looks(game, it), PT(game, mine)));
        Declare(game, mine);
        Assert.Equal("4/2", PT(game, mine));
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Say(game, "mode", "unattach");
        Pay(game, it, "{2}");
        Assert.Equal((null, "2/2 Black Artifact Creature Equipment Insect"), (game.State.Object(it).AttachedTo, Looks(game, it)));
    }

    [Fact]
    public void Primal_Forcemage_strengthens_your_newcomers()
    {
        var game = Start();
        var it = Play(game, "Primal Forcemage", "{2}{G}");
        var (mine, foe) = (Come(game, Bear), Come(game, Bear, P1));
        Assert.Equal("2/2 5/5 2/2", PTs(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Asari Captain", "7/3")]
    [InlineData("Warrior", "5/2")]
    [InlineData("Both", "5/2")]
    [InlineData("Bear", "2/2")]
    [InlineData("Asari Captain|Bear", "4/3")]
    public void Asari_Captain_strengthens_a_lone_Samurai_or_Warrior(string attackers, string size)
    {
        var game = Start();
        var it = Play(game, "Asari Captain", "{3}{R}{W}");
        Assert.True(Has(game, it, "Haste"));
        Mine(game, name: "Warrior", type: "Warrior");
        Mine(game, name: "Both", type: "Samurai Warrior");
        Mine(game, name: "Bear");
        Foe(game, type: "Warrior");
        ObjectId[] team = [.. attackers.Split('|').Select(x => game.Find(x).Id)];
        Declare(game, team);
        Assert.Equal(size, PT(game, team[0]));
        Turn(game, P1);
        Assert.Equal("4/3", PT(game, it));
    }

    [Theory]
    [InlineData(false, "5/5")]
    [InlineData(true, "2/2")]
    public void Sigil_of_Valor_strengthens_a_lone_bearer_by_your_other_creatures(bool company, string size)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Mine(game, name: "Third");
        Mine(game, name: "Fourth");
        Foe(game);
        var it = Play(game, "Sigil of Valor", "{2}");
        Pay(game, it, "{1}", "equip");
        Assert.Equal((mine, "2/2"), (game.State.Object(it).AttachedTo, PT(game, mine)));
        Declare(game, company ? [mine, other] : [mine]);
        Assert.Equal(size + " 2/2", PTs(game, mine, other));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Shared_Animosity_counts_attackers_of_a_common_type()
    {
        var game = Start();
        Play(game, "Shared Animosity", "{2}{R}");
        ObjectId[] team = [Mine(game, type: "Elf Shaman"), Mine(game, type: "Elf Warrior"), Mine(game, type: "Goblin Shaman"), Mine(game, type: "Elemental"), Mine(game, type: "Shapeshifter", keywords: "Changeling")];
        Mine(game, type: "Elemental");
        Declare(game, team);
        Assert.Equal("5/2 4/2 4/2 3/2 6/2", PTs(game, team));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, team[0]));
    }

    // ---- Whenever it blocks or becomes blocked ----

    [Fact]
    public void General_Marhault_Elsdragon_strengthens_the_blocked_by_their_blockers()
    {
        var game = Start();
        var it = Play(game, "General Marhault Elsdragon", "{2}{R}{G}");
        ObjectId[] team = [it, Mine(game), Mine(game)];
        ObjectId[] walls = [Foe(game, 0, 9), Foe(game, 0, 9), Foe(game, 0, 9)];
        Declare(game, team);
        Blocks(game, (walls[0], it), (walls[1], team[1]), (walls[2], team[1]));
        Assert.Equal("7/7 8/8 2/2 0/9", PTs(game, [.. team, walls[0]]));
        Turn(game, P1);
        Assert.Equal("4/4 2/2", PTs(game, it, team[1]));
    }

    [Fact]
    public void Beastmasters_Magemark_strengthens_your_enchanted_creatures_and_more_when_blocked()
    {
        var game = Start(new Do("Mine"));
        var (mine, also, plain, foe) = (Mine(game), Mine(game, name: "Also"), Mine(game, name: "Plain"), Foe(game));
        Wear(game, "Holy Strength", also);
        Wear(game, "Holy Strength", foe);
        Play(game, "Beastmaster's Magemark", "{2}{G}");
        Assert.Equal("3/3 4/5 2/2 3/4", PTs(game, mine, also, plain, foe));
        ObjectId[] walls = [Foe(game, 0, 9), Foe(game, 0, 9), Foe(game, 0, 9), Foe(game, 0, 9)];
        Declare(game, mine, also, plain);
        Blocks(game, (walls[0], mine), (walls[1], mine), (walls[2], also), (walls[3], plain));
        Assert.Equal("5/5 5/6 2/2", PTs(game, mine, also, plain));
        Turn(game, P1);
        Assert.Equal("3/3 4/5", PTs(game, mine, also));
    }

    [Theory]
    [InlineData("Dwarven Soldier", "{1}{R}", "Orc", "{R}", 2, "2/3", "2/3", false)]
    [InlineData("Dwarven Soldier", "{1}{R}", "Bear", "{R}", 1, "2/1", "2/1", false)]
    [InlineData("Amphibious Kavu", "{2}{G}", "Bear", "{U}", 2, "5/5", "5/5", false)]
    [InlineData("Amphibious Kavu", "{2}{G}", "Bear", "{B}", 1, "5/5", "5/5", false)]
    [InlineData("Amphibious Kavu", "{2}{G}", "Bear", "{R}", 1, "2/2", "2/2", false)]
    [InlineData("Cave Tiger", "{2}{G}", "Bear", "{R}", 1, "3/3", "2/2", false)]
    [InlineData("Cave Tiger", "{2}{G}", "Bear", "{R}", 2, "4/4", "2/2", false)]
    [InlineData("Tel-Jilad Wolf", "{2}{G}", "Golem", "{2}", 1, "5/5", "2/2", true)]
    [InlineData("Tel-Jilad Wolf", "{2}{G}", "Golem", "{2}", 2, "8/8", "2/2", true)]
    [InlineData("Tel-Jilad Wolf", "{2}{G}", "Golem", "{2}", 1, "2/2", "2/2", false)]
    [InlineData("Rashka the Slayer", "{3}{W}{W}", "Bear", "{B}", 1, "3/3", "4/5", false)]
    [InlineData("Rashka the Slayer", "{3}{W}{W}", "Bear", "{R}", 1, "3/3", "3/3", false)]
    [InlineData("Ezuri's Archers", "{G}", "Bird", "{R}", 1, "1/2", "4/2", false)]
    [InlineData("Ezuri's Archers", "{G}", "Bear", "{R}", 1, "1/2", "1/2", false)]
    public void A_fighter_is_strengthened_by_what_it_fights(string card, string cost, string type, string color, int blockers, string blocked, string blocking, bool artifact)
    {
        var game = Start();
        var it = Play(game, card, cost);
        var printed = PT(game, it);
        ObjectId[] foes = [.. Enumerable.Range(1, blockers).Select(x => Put(game, Body($"Foe {x}", 1, 9, type, color, type == "Bird" ? "Flying" : "") with { Types = artifact ? ["Artifact", "Creature"] : ["Creature"] }, P1))];
        Declare(game, it);
        Blocks(game, [.. foes.Select(x => (x, it))]);
        Assert.Equal((blocked, blockers), (PT(game, it), game.State.Battlefield.Count(x => x.Blocking is not null)));
        Turn(game, P1);
        Assert.Equal(printed, PT(game, it));
        game.Emit(new Untapped(it));
        Declare(game, foes);
        Assert.Equal((card, blocking), (Blocks(game, (it, foes[0])), PT(game, it)));
        Assert.Equal(card is "Rashka the Slayer" or "Ezuri's Archers", Has(game, it, "Reach"));
        Turn(game, P0);
        Assert.Equal(printed, PT(game, it));
    }

    /// <summary>These are declared as attackers by P0, and what that triggers is still on the stack.</summary>
    static void Charge(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
    }

    static void Give(Game game, int times, PlayerId? to = null)
    {
        for (var i = 0; i < times; i++) Gain(game, 1, to);
    }

    static void Throw(Game game, CardDefinition card, PlayerId? by = null)
    {
        game.Discard(by ?? P0, Held(game, card, by));
        Settle(game);
    }

    static void Offer(Game game, ObjectId what, PlayerId? by = null)
    {
        game.Sacrifice(by ?? P0, what);
        Settle(game);
    }

    static CardDefinition Kind(string name, string cost, string types, string subtype) => Thing(name, cost, types) with { Subtypes = [subtype] };

    // ---- It grows with what happens ----

    [Fact]
    public void Burlfist_Oak_grows_with_each_card_you_draw()
    {
        var game = Start();
        var it = Play(game, "Burlfist Oak", "{2}{G}{G}");
        Draws(game, 1, P1);
        Assert.Equal("2/3", PT(game, it));
        Draws(game, 2);
        Assert.Equal("6/7", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Captain_Lannery_Storm_finds_Treasure_and_grows_as_it_is_spent()
    {
        var game = Start();
        var it = Play(game, "Captain Lannery Storm", "{2}{R}");
        Assert.Equal("2/2 Haste", Is(game, it));
        Declare(game, it);
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Colorless Artifact Treasure", "2/2"), (Looks(game, token), PT(game, it)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is ActivateAbility use && use.Source == token || x is TapForMana tap && tap.Source == token), P0);
        Settle(game);
        Assert.Equal((0, "3/2", 1), (Tokens(game).Count, PT(game, it), game.P0().Pool.Total));
        Offer(game, Stone(game));
        Offer(game, Put(game, Kind("Loot", "{1}", "Artifact", "Treasure"), P1), P1);
        Assert.Equal("3/2", PT(game, it));
        Offer(game, Put(game, Kind("Loot", "{1}", "Artifact", "Treasure"), P0));
        Assert.Equal("4/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Perimeter_Enforcer_grows_with_Detectives_that_enter_or_are_turned_face_up()
    {
        var game = Start();
        var it = Play(game, "Perimeter Enforcer", "{1}{W}");
        Assert.Equal("1/1 Flying,Lifelink", Is(game, it));
        var hidden = Way(game, "Granite Witness", "{3}", "face down");
        Come(game, Bear);
        Come(game, Body("Theirs", type: "Detective"), P1);
        Assert.Equal("1/1", PT(game, it));
        Come(game, Body("Friend", type: "Detective"));
        Assert.Equal("2/2", PT(game, it));
        Pool(game, "{W}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == hidden), P0);
        Settle(game);
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Angelic_Protector_toughens_when_aimed_at()
    {
        var game = Start(second: new Do("Angelic Protector"));
        var it = Play(game, "Angelic Protector", "{3}{W}");
        Cast(game, "Shock", P1);
        Assert.Equal(("2/5 Flying", 2), (Is(game, it), Damage(game, it)));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal(("2/8", 3), (PT(game, it), Damage(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(true, "3/3 Trample", 3)]
    [InlineData(false, "2/2 Trample", 0)]
    public void Thrashing_Frontliner_grows_as_it_attacks_a_battle(bool battle, string size, int lost)
    {
        var game = Start();
        var it = Play(game, "Thrashing Frontliner", "{1}{R}");
        var siege = Put(game, "Invasion of Ikoria // Zilortha, Apex of Ikoria");
        Count(game, siege, "defense", 9 - Counters(game, siege, "defense"));
        if (battle) Of(game).Against = TargetRef.Of(siege);
        Declare(game, it);
        Assert.Equal(size, Is(game, it));
        Strike(game);
        Assert.Equal((9 - lost, battle ? 20 : 18), (Counters(game, siege, "defense"), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData(true, "6/2 2/2")]
    [InlineData(false, "3/2 2/2")]
    public void Reckless_Ogre_grows_when_it_attacks_alone(bool alone, string sizes)
    {
        var game = Start();
        var it = Play(game, "Reckless Ogre", "{3}{R}");
        var mine = Mine(game);
        Declare(game, alone ? [it] : [it, mine]);
        Assert.Equal(sizes, PTs(game, it, mine));
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, it));
    }

    [Theory]
    [InlineData("Brazen Blademaster", "{2}{R}", 2, "4/4", "2/3")]
    [InlineData("Brazen Blademaster", "{2}{R}", 1, "2/3", "2/3")]
    [InlineData("Moon-Boy, Dino Rider", "{1}{G}", 1, "3/3", "2/2")]
    [InlineData("Moon-Boy, Dino Rider", "{1}{G}", 0, "2/2", "2/2")]
    [InlineData("Ruby, Daring Tracker", "{R}{G}", 1, "3/4", "1/2")]
    [InlineData("Ruby, Daring Tracker", "{R}{G}", 0, "1/2", "1/2")]
    public void Brazen_Blademaster_Moon_Boy_and_Ruby_grow_as_they_attack_in_the_right_company(string card, string cost, int count, string size, string printed)
    {
        foreach (var gone in new[] { false, true })
        {
            var game = Start();
            var it = Play(game, card, cost);
            CardDefinition company = Body("Dino Golem", 4, 1, "Dinosaur") with { Types = ["Artifact", "Creature"] };
            ObjectId[] friends = [.. Enumerable.Range(0, count).Select(_ => Put(game, company, P0))];
            Mine(game, 3, 3);
            Put(game, company, P1);
            Put(game, company, P1);
            Charge(game, it);
            if (gone) foreach (var friend in friends) game.MoveToZone(friend, Zone.Exile);
            Settle(game);
            Assert.Equal(size, PT(game, it));
            Turn(game, P1);
            Assert.Equal(printed, PT(game, it));
        }
    }

    [Fact]
    public void Moon_Boy_makes_your_Dinosaur_spells_cheaper()
    {
        var game = Start();
        Play(game, "Moon-Boy, Dino Rider", "{1}{G}");
        var dino = Body("Rex", type: "Dinosaur", cost: "{2}{G}");
        Assert.Equal((true, false, false), (For(game, Held(game, dino), "{1}{G}"), For(game, Held(game, dino), "{2}"), For(game, Held(game, Body("Ox", cost: "{2}{G}")), "{1}{G}")));
        Turn(game, P1);
        Assert.False(For(game, Held(game, dino, P1), "{1}{G}", by: P1));
    }

    [Fact]
    public void Ruby_Daring_Tracker_has_haste_and_makes_red_or_green_mana()
    {
        var game = Start();
        var it = Cast(game, "Ruby, Daring Tracker");
        Assert.Equal(("1/2 Haste", "GR"), (Is(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("now", "6/6 Vigilance")]
    [InlineData("before", "4/4 Vigilance")]
    [InlineData("", "4/4 Vigilance")]
    public void Alacrian_Jaguar_grows_as_it_attacks_while_saddled(string saddled, string size)
    {
        var game = Start();
        var it = Play(game, "Alacrian Jaguar", "{4}{G}");
        Mine(game, 0, 3);
        Assert.False(Offered(game, it, "", "saddle"));
        var mine = Mine(game, 1, 1);
        if (saddled != "")
        {
            OnlyAsASorcery(game, it, "", "saddle");
            Pay(game, it, "", "saddle");
            Assert.True(Tapped(game, mine));
        }
        if (saddled == "before") Turn(game, P0);
        Declare(game, it);
        Assert.Equal((size, false), (Is(game, it), Tapped(game, it)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Wake_Thrasher_grows_with_each_permanent_of_yours_that_untaps()
    {
        var game = Start();
        var it = Play(game, "Wake Thrasher", "{2}{U}");
        ObjectId[] tired = [Mine(game), Stone(game), Put(game, "Forest"), it];
        Mine(game);
        Tire(game, [.. tired, Foe(game)]);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal("1/1", PT(game, it));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(("5/5", "UUUU"), (PT(game, it), Turned(game, tired)));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Folk_of_An_Havva_grow_as_they_block()
    {
        var game = Start();
        var it = Play(game, "Folk of An-Havva", "{G}");
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal("1/1", PT(game, it));
        game.Emit(new Untapped(it));
        Beset(game, foe);
        Blocks(game, (it, foe));
        Assert.Equal("3/1 2/2", PTs(game, it, foe));
        Turn(game, P0);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Gristle_Grinner_grows_with_each_creature_that_dies()
    {
        var game = Start();
        var it = Play(game, "Gristle Grinner", "{4}{B}");
        Dies(game, Mine(game));
        Dies(game, Stone(game));
        game.MoveToZone(Mine(game), Zone.Exile);
        Settle(game);
        Assert.Equal("5/5", PT(game, it));
        Dies(game, Foe(game));
        Assert.Equal("7/7", PT(game, it));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Battlewand_Oak_grows_with_Forests_and_Treefolk_spells()
    {
        var game = Start();
        var it = Play(game, "Battlewand Oak", "{2}{G}");
        Come(game, Named("Forest"), P1);
        Come(game, Named("Island"));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("1/3", PT(game, it));
        PlayLand(game, "Forest");
        Assert.Equal("3/5", PT(game, it));
        As(game, Body("Ash", type: "Treefolk"), "{1}{G}");
        Assert.Equal("5/7", PT(game, it));
        Turn(game, P1);
        As(game, Body("Ash", type: "Treefolk"), "{1}{G}", by: P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Theory]
    [InlineData("Foundry Street Denizen", "{R}", "{R}", "", "1/1", "2/1", false)]
    [InlineData("Waterkin Shaman", "{1}{U}", "{1}{G}", "Flying", "2/1", "3/2", false)]
    [InlineData("Vermiculos", "{4}{B}", "{2}", "", "1/1", "5/5", true)]
    public void It_grows_as_another_of_the_right_kind_enters(string card, string cost, string color, string keyword, string printed, string size, bool theirs)
    {
        var game = Start();
        var it = Play(game, card, cost);
        var right = card == "Vermiculos" ? Gear() : Body("Right", cost: color, keywords: keyword);
        Assert.Equal(printed, PT(game, it));
        Come(game, Bear);
        Assert.Equal(printed, PT(game, it));
        Come(game, right);
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal(printed, PT(game, it));
        Come(game, right, P1);
        Assert.Equal(theirs ? size : printed, PT(game, it));
    }

    [Fact]
    public void Minotaur_Skullcleaver_is_stronger_the_turn_it_enters()
    {
        var game = Start();
        var it = Play(game, "Minotaur Skullcleaver", "{2}{R}");
        Assert.Equal("4/2 Haste", Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/2 Haste", Is(game, it));
    }

    [Fact]
    public void Akki_Raider_grows_as_lands_go_to_the_graveyard_from_play()
    {
        var game = Start();
        var it = Play(game, "Akki Raider", "{1}{R}");
        Throw(game, Named("Forest"));
        Dies(game, Stone(game));
        game.MoveToZone(Put(game, "Forest"), Zone.Hand);
        Settle(game);
        Assert.Equal("2/1", PT(game, it));
        Dies(game, Put(game, "Forest"));
        Dies(game, Put(game, "Plains", P1));
        Assert.Equal("4/1", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/1", PT(game, it));
    }

    [Fact]
    public void Owlin_Historian_surveils_and_grows_once_for_cards_leaving_your_graveyard_together()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Assert.Equal("", Surveiled(game));
        var it = Play(game, "Owlin Historian", "{2}{W}");
        Assert.Equal(("1", "2/3 Flying"), (Surveiled(game), Is(game, it)));
        foreach (var who in new[] { P0, P1 })
        {
            Grave(game, Bear, who);
            Grave(game, Bear, who);
            Settle(game);
        }
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal(("2/3", 0), (PT(game, it), Buried(game, P1)));
        Use(game, Put(game, "Tormod's Crypt", P1), by: P1);
        Assert.Equal(("3/4", 0), (PT(game, it), Buried(game)));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData(3, "3/3 2/2")]
    [InlineData(2, "1/3 2/2")]
    public void Seasoned_Consultant_grows_as_you_attack_with_three(int attackers, string sizes)
    {
        var game = Start();
        var it = Play(game, "Seasoned Consultant", "{1}{W}");
        ObjectId[] team = [.. Enumerable.Range(0, 3).Select(_ => Mine(game))];
        ObjectId[] raid = [.. Enumerable.Range(0, 3).Select(_ => Foe(game))];
        Declare(game, [.. team.Take(attackers)]);
        Assert.Equal(sizes, PTs(game, it, team[0]));
        Beset(game, raid);
        Assert.Equal("1/3", PT(game, it));
    }

    [Theory]
    [InlineData("Stoic Champion", "{W}{W}", "2/2", "4/4", "6/6")]
    [InlineData("Prickly Marmoset", "{2}{R}", "2/3 FirstStrike", "4/3 FirstStrike", "4/3 FirstStrike")]
    public void Stoic_Champion_and_Prickly_Marmoset_grow_with_each_card_cycled(string card, string cost, string printed, string yours, string theirs)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Throw(game, Bear);
        Assert.Equal(printed, Is(game, it));
        Cycle(game, "Break Asunder", "{2}", settle: false);
        Top1(game);
        Assert.Equal((yours, 0), (Is(game, it), Hand(game)));
        Settle(game);
        Pay(game, Held(game, "Break Asunder", P1), "{2}", "cycling", P1);
        Assert.Equal((theirs, 1, 1), (Is(game, it), Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Assert.Equal(printed, Is(game, it));
    }

    [Fact]
    public void Hobgoblin_Mantled_Marauder_grows_with_each_card_you_discard()
    {
        var game = Start();
        var it = Play(game, "Hobgoblin, Mantled Marauder", "{1}{R}");
        Assert.Equal("1/2 Flying,Haste", Is(game, it));
        Throw(game, Bear, P1);
        Assert.Equal("1/2", PT(game, it));
        Throw(game, Bear);
        Throw(game, Named("Forest"));
        Assert.Equal("5/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Fact]
    public void Steelgaze_Griffin_grows_with_the_second_card_drawn_in_a_turn()
    {
        var game = Start();
        Draws(game, 1);
        var it = Play(game, "Steelgaze Griffin", "{4}{U}");
        Draws(game, 2, P1);
        Assert.Equal("2/4 Flying", Is(game, it));
        Draws(game, 2);
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1);
        Draws(game, 1);
        Assert.Equal("2/4", PT(game, it));
        Draws(game, 1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Malakir_Familiar_grows_as_you_gain_life()
    {
        var game = Start();
        var it = Play(game, "Malakir Familiar", "{2}{B}");
        Assert.Equal("2/1 Deathtouch,Flying", Is(game, it));
        Gain(game, 3, P1);
        Gain(game, -3);
        Assert.Equal("2/1", PT(game, it));
        Gain(game, 3);
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/1", PT(game, it));
        Gain(game, 1);
        Assert.Equal("3/2", PT(game, it));
    }

    [Fact]
    public void Wax_Wane_Witness_grows_as_you_gain_or_lose_life_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Wax-Wane Witness", "{3}{W}");
        Assert.Equal("2/4 Flying,Vigilance", Is(game, it));
        Gain(game, 3, P1);
        Assert.Equal("2/4", PT(game, it));
        Gain(game, 3);
        Assert.Equal("3/4", PT(game, it));
        Gain(game, -3);
        Assert.Equal("4/4", PT(game, it));
        Hit(game, Foe(game), P0, 2, false);
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P1);
        Gain(game, 1);
        Gain(game, -1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Fact]
    public void Giant_Fly_grows_as_you_sacrifice_another_permanent()
    {
        var game = Start();
        var it = Play(game, "Giant Fly", "{2}{B}");
        Offer(game, Foe(game), P1);
        Dies(game, Mine(game));
        Assert.Equal("2/2 Flying", Is(game, it));
        Offer(game, Put(game, "Forest"));
        Offer(game, Mine(game));
        Assert.Equal("4/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("Mogg Sentry", "{R}", "1/1", "{1}", "1/1", "3/3")]
    [InlineData("Blind Creeper", "{1}{B}", "3/3", "{1}", "2/2", "1/1")]
    [InlineData("Bog Gnarr", "{4}{G}", "2/2", "{B}", "4/4", "6/6")]
    [InlineData("Bog Gnarr", "{4}{G}", "2/2", "{G}", "2/2", "2/2")]
    [InlineData("Bog Gnarr", "{4}{G}", "2/2", "{B}{G}", "4/4", "6/6")]
    public void Mogg_Sentry_Blind_Creeper_and_Bog_Gnarr_answer_the_spells_of_players(string card, string cost, string printed, string spell, string yours, string theirs)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.Equal(printed, PT(game, it));
        Spell(game, spell);
        Assert.Equal(yours, PT(game, it));
        var held = Spell(game, spell, by: P1, settle: false);
        game.CheckStateAndTriggers();
        if (yours != theirs) ResolveTop(game);
        Assert.Equal((Zone.Stack, theirs), (In(game, held), PT(game, it)));
        Settle(game);
        Turn(game, P1);
        Assert.Equal(printed, PT(game, it));
    }

    [Fact]
    public void Garenbrig_Squire_grows_with_creature_spells_that_have_an_adventure()
    {
        var game = Start(new Do("Foe"));
        Foe(game);
        var it = Play(game, "Garenbrig Squire", "{1}{G}");
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("2/2", PT(game, it));
        var card = Held(game, "Ardenvale Tactician // Dizzying Swoop");
        Back(game, card, "{1}{W}");
        Assert.Equal((Zone.Exile, "2/2"), (In(game, card), PT(game, it)));
        As(game, card, "{1}{W}{W}");
        Assert.Equal((Zone.Battlefield, "3/3"), (In(game, card), PT(game, it)));
        Turn(game, P1);
        As(game, "Ardenvale Tactician // Dizzying Swoop", "{1}{W}{W}", by: P1);
        Assert.Equal("2/2", PT(game, it));
    }

    static void Back(Game game, ObjectId card, string mana, PlayerId? by = null, bool settle = true)
    {
        foreach (var less in TooLittle(mana).Append(mana))
        {
            Pool(game, less, by);
            game.Emit(new PriorityGiven(by ?? P0));
            Assert.Equal(less == mana, game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == Game.BackFaceCast));
        }
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == Game.BackFaceCast), by ?? P0);
        if (settle) Settle(game);
    }

    [Theory]
    [InlineData("Instant", "3/3")]
    [InlineData("Sorcery", "3/3")]
    [InlineData("Artifact", "1/3")]
    public void Aquatic_Alchemist_grows_with_your_first_instant_or_sorcery_of_a_turn(string type, string size)
    {
        var game = Start();
        var it = Play(game, "Aquatic Alchemist // Bubble Up", "{1}{U}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("1/3", PT(game, it));
        Spell(game, "{1}", type);
        Assert.Equal(size, PT(game, it));
        Spell(game, "{1}");
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/3", PT(game, it));
        Spell(game, "{1}");
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Aquatic_Alchemist_does_not_count_a_spell_as_first_that_came_after_one_before_it_entered()
    {
        var game = Start();
        Spell(game, "{1}");
        var it = Play(game, "Aquatic Alchemist // Bubble Up", "{1}{U}");
        Spell(game, "{1}");
        Assert.Equal("1/3", PT(game, it));
    }

    [Fact]
    public void Bubble_Up_puts_an_instant_or_sorcery_on_top_of_your_library()
    {
        var game = Start(new Do("Old"));
        var old = Grave(game, Trick(name: "Old"));
        Grave(game, Trick("{1}", "Instant", "Other"));
        Grave(game, Bear);
        Grave(game, "Aquatic Alchemist // Bubble Up");
        Grave(game, Trick(name: "Old"), P1);
        var it = Held(game, "Aquatic Alchemist // Bubble Up");
        Back(game, it, "{2}{U}", settle: false);
        Assert.Equal("Old,Other", Offer(game));
        Settle(game);
        Assert.Equal((Zone.Exile, old), (In(game, it), game.P0().Library[0]));
        As(game, it, "{1}{U}");
        Assert.Equal((Zone.Battlefield, "1/3"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Runescale_Stormbrood_grows_with_noncreature_and_Dragon_spells()
    {
        var game = Start();
        var it = Play(game, "Runescale Stormbrood // Chilling Screech", "{3}{R}");
        As(game, Body("Ox"), "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/4 Flying", Is(game, it));
        As(game, Body("Wyrm", type: "Dragon"), "{1}{G}");
        Assert.Equal("4/4", PT(game, it));
        Spell(game, "{1}", "Artifact");
        Assert.Equal("6/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Theory]
    [InlineData("{2}", true)]
    [InlineData("{3}", false)]
    public void Chilling_Screech_counters_a_small_spell_and_is_shuffled_in(string cost, bool counters)
    {
        var game = Start(new Do("Trick"));
        Turn(game, P1);
        var spell = Spell(game, cost, "Creature", P1, settle: false);
        var it = Held(game, "Runescale Stormbrood // Chilling Screech");
        if (counters) Back(game, it, "{1}{U}");
        else
        {
            Pool(game, "{1}{U}");
            game.Emit(new PriorityGiven(P0));
            Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it);
            Settle(game);
        }
        Assert.Equal((counters ? Zone.Library : Zone.Hand, counters ? Zone.Graveyard : Zone.Battlefield), (In(game, it), In(game, spell)));
    }

    // ---- As much as there is of something ----

    [Fact]
    public void Bloodvial_Purveyor_gives_opponents_Blood_and_grows_by_it()
    {
        var game = Start();
        var it = Play(game, "Bloodvial Purveyor", "{2}{B}{B}");
        Assert.Equal("5/6 Flying,Trample", Is(game, it));
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}");
        Assert.Equal(("", "Colorless Artifact Blood, Colorless Artifact Blood"), (Made(game), Made(game, P1)));
        Put(game, Kind("Stone", "{1}", "Artifact", "Blood"), P0);
        Stone(game, P1);
        Declare(game, it);
        Assert.Equal("7/6", PT(game, it));
        Turn(game, P1);
        Assert.Equal("5/6", PT(game, it));
        Held(game, Bear, P1);
        Pay(game, Tokens(game, P1)[0].Id, "{1}{T}", by: P1);
        Assert.Equal((1, 1, 3), (Tokens(game, P1).Count, Hand(game, P1), Buried(game, P1)));
    }

    [Fact]
    public void Spider_Mobile_grows_by_your_Spiders_as_it_attacks_or_blocks()
    {
        var game = Start();
        var it = Play(game, "Spider-Mobile", "{3}");
        ObjectId[] spiders = [Mine(game, 1, 1, type: "Spider"), Mine(game, 1, 1, type: "Spider")];
        var foe = Foe(game, 1, 9, type: "Spider");
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        Pay(game, it, "", "crew");
        Assert.Equal(("3/3 Trample", "TT"), (Is(game, it), Turned(game, spiders)));
        Declare(game, it);
        Assert.Equal("5/5", PT(game, it));
        foreach (var id in spiders.Append(it)) game.Emit(new Untapped(id));
        Turn(game, P1);
        Pay(game, it, "", "crew");
        Assert.Equal("3/3", PT(game, it));
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData(0, "3/4")]
    [InlineData(2, "5/4")]
    public void Lavakin_Brawler_grows_by_your_Elementals(int others, string size)
    {
        var game = Start();
        var it = Play(game, "Lavakin Brawler", "{3}{R}");
        for (var i = 0; i < others; i++) Mine(game, type: "Elemental");
        Mine(game);
        Foe(game, type: "Elemental");
        Declare(game, it);
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Fact]
    public void Elephant_Mandrill_feeds_everyone_and_grows_by_their_artifacts()
    {
        var game = Start();
        var it = Play(game, "Elephant-Mandrill", "{2}{G}");
        Assert.Equal(("3/2 Reach", "Colorless Artifact Food", "Colorless Artifact Food"), (Is(game, it), Made(game), Made(game, P1)));
        Stone(game);
        Stone(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3/2", PT(game, it));
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
    }

    [Fact]
    public void Goblin_Rabblemaster_makes_Goblins_that_must_attack_and_grows_by_them()
    {
        var game = Start();
        var it = Play(game, "Goblin Rabblemaster", "{2}{R}");
        var (goblin, bear) = (Mine(game, name: "Other", type: "Goblin"), Mine(game, name: "Bear"));
        Assert.Equal("Other,Goblin", Declare(game));
        Assert.Equal(("1/1 Red Creature Goblin", "1/1 Haste", "2/2"), (Made(game), Is(game, Tokens(game).Single().Id), PT(game, it)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Single(Tokens(game));
        Foe(game, name: "Theirs", type: "Goblin");
        Assert.Equal("", Declare(game));
        Turn(game, P0, Step.Untap);
        Assert.Equal("Goblin Rabblemaster,Other,Bear,Goblin,Goblin", Declare(game, it, bear));
        Assert.Equal("5/2 2/2", PTs(game, it, goblin));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Guardian_of_the_Gateless_blocks_any_number_and_grows_by_them()
    {
        var game = Start();
        var it = Play(game, "Guardian of the Gateless", "{4}{W}");
        ObjectId[] raid = [Foe(game, 1, 1), Foe(game, 1, 1), Foe(game, 1, 1)];
        Beset(game, raid);
        Blocks(game, [.. raid.Select(x => (it, x))]);
        Assert.Equal("6/6 Flying", Is(game, it));
        Strike(game);
        Assert.Equal((20, Zone.Battlefield, 3), (Life(game), In(game, it), Damage(game, it)));
        Turn(game, P0);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData(0, "1/1")]
    [InlineData(1, "2/2")]
    [InlineData(3, "4/4")]
    public void Elvish_Berserker_grows_by_its_blockers(int blockers, string size)
    {
        var game = Start();
        var it = Play(game, "Elvish Berserker", "{G}");
        ObjectId[] walls = [.. Enumerable.Range(0, 3).Select(_ => Foe(game, 0, 9))];
        Declare(game, it);
        Blocks(game, [.. walls.Take(blockers).Select(x => (x, it))]);
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("", "2/2 Trample")]
    [InlineData("Warrior,Bear", "2/2 Trample")]
    [InlineData("Cleric Wizard,Cleric,Rogue", "5/2 Trample")]
    public void Grotag_Bug_Catcher_grows_by_your_party(string friends, string size)
    {
        var game = Start();
        var it = Play(game, "Grotag Bug-Catcher", "{1}{R}");
        foreach (var type in friends.Split(',').Where(x => x != "")) Mine(game, name: type, type: type);
        Foe(game, type: "Wizard");
        Declare(game, it);
        Assert.Equal(size, Is(game, it));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    // ---- Words of their own ----

    [Fact]
    public void Flockchaser_Phantom_is_convoked_and_has_the_next_spell_convoked()
    {
        var game = Start();
        var it = Held(game, "Flockchaser Phantom");
        Assert.False(For(game, it, "{3}{W}{U}"));
        ObjectId[] helpers = [Mine(game), Mine(game, cost: "{W}")];
        Assert.False(For(game, it, "{2}{W}"));
        As(game, it, "{3}{U}");
        Assert.Equal(("TT", "5/5 Flying,Vigilance"), (Turned(game, helpers), Is(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        foreach (var id in helpers) game.Emit(new Untapped(id));
        ObjectId[] spells = [Held(game, Trick("{3}{W}")), Held(game, Trick("{3}"))];
        Assert.False(For(game, spells[0], "{1}"));
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Assert.True(For(game, spells[0], "{1}"));
        var theirs = Held(game, Trick("{1}", "Instant"), P1);
        Foe(game);
        Assert.False(For(game, theirs, "", by: P1));
        As(game, spells[0], "{1}");
        foreach (var id in helpers.Append(it)) game.Emit(new Untapped(id));
        Assert.False(For(game, spells[1], "{2}"));
    }

    [Fact]
    public void Flockchaser_Phantom_helps_no_spell_of_a_later_turn()
    {
        var game = Start();
        var it = Put(game, "Flockchaser Phantom");
        Declare(game, it);
        Turn(game, P1);
        Assert.False(For(game, Held(game, Trick("{1}", "Instant")), ""));
    }

    [Theory]
    [InlineData("Instant", true, true)]
    [InlineData("Instant", false, true)]
    [InlineData("Sorcery", true, false)]
    public void Ojer_Pakpatiq_gives_instants_from_your_hand_rebound(string type, bool again, bool rebounds)
    {
        var game = Start(new Do(yes: again));
        var it = Play(game, "Ojer Pakpatiq, Deepest Epoch // Temple of Cyclical Time", "{2}{U}{U}");
        Assert.Equal("4/3 Flying", Is(game, it));
        var (mine, theirs) = (Spell(game, "{1}", type), Spell(game, "{1}", by: P1));
        Assert.Equal((rebounds ? Zone.Exile : Zone.Graveyard, Zone.Graveyard), (In(game, mine), In(game, theirs)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, game.Log.OfType<SpellCast>().Count(x => x.Item.Source == mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((rebounds && !again ? Zone.Exile : Zone.Graveyard, rebounds && again ? 2 : 1), (In(game, mine), game.Log.OfType<SpellCast>().Count(x => x.Item.Source == mine)));
    }

    [Fact]
    public void Ojer_Pakpatiq_gives_no_rebound_to_an_instant_cast_from_the_graveyard()
    {
        var game = Start(new Do("P1"));
        Put(game, "Ojer Pakpatiq, Deepest Epoch // Temple of Cyclical Time");
        var it = Grave(game, "Think Twice");
        As(game, it, "{2}{U}", "with flashback");
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Ojer_Pakpatiq_dies_into_a_Temple_that_counts_down_and_turns_back()
    {
        var game = Start();
        var it = Play(game, "Ojer Pakpatiq, Deepest Epoch // Temple of Cyclical Time", "{2}{U}{U}");
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "Colorless Land", true, 3), (In(game, it), Looks(game, it), Tapped(game, it), Counters(game, it, "time")));
        for (var left = 2; left >= 0; left--)
        {
            game.Emit(new Untapped(it));
            Assert.False(Offered(game, it, "{2}{U}", "transform"));
            Pay(game, it, "{T}", "add", settle: false, left: 1);
            Assert.Equal((left, 1, true, 0), (Counters(game, it, "time"), game.P0().Pool.Colored.GetValueOrDefault(Color.Blue), Tapped(game, it), game.State.Stack.Count));
        }
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{2}{U}", "transform");
        Pay(game, it, "{2}{U}{T}", "transform");
        Assert.Equal("4/3 Flying", Is(game, it));
    }

    [Fact]
    public void Elder_Land_Wurm_loses_defender_for_good_as_it_blocks()
    {
        var game = Start();
        var it = Play(game, "Elder Land Wurm", "{4}{W}{W}{W}");
        var foe = Foe(game);
        Assert.Equal(("5/5 Defender,Trample", ""), (Is(game, it), Declare(game, it)));
        Beset(game, foe);
        Assert.Equal("5/5 Defender,Trample", Is(game, it));
        Blocks(game, (it, foe));
        Assert.Equal("5/5 Trample", Is(game, it));
        Turn(game, P0);
        Assert.Equal(("5/5 Trample", "Elder Land Wurm"), (Is(game, it), Declare(game, it)));
    }

    [Fact]
    public void Necrogen_Rotpriest_poisons_more_and_gives_deathtouch()
    {
        var game = Start(new Do("Crawling Chorus"));
        var it = Play(game, "Necrogen Rotpriest", "{2}{B}{G}");
        var (toxic, bear, theirs) = (Put(game, "Crawling Chorus"), Mine(game), Put(game, "Crawling Chorus", P1));
        Fight(game, [it]);
        Assert.Equal(3, game.P1().Poison);
        Fight(game, [toxic, bear]);
        Assert.Equal((5, 0), (game.P1().Poison, game.P0().Poison));
        Hit(game, toxic, P1, 1, false);
        Assert.Equal(5, game.P1().Poison);
        Pay(game, it, "{1}{B}{G}");
        Assert.Equal(("Crawling Chorus,Necrogen Rotpriest", true, false), (Offer(game), Has(game, toxic, "Deathtouch"), Has(game, it, "Deathtouch")));
        Turn(game, P1);
        Assert.False(Has(game, toxic, "Deathtouch"));
        Fight(game, [theirs]);
        Assert.Equal(1, game.P0().Poison);
    }

    // ---- +1/+1 counters ----

    [Fact]
    public void Canopy_Gargantuan_puts_counters_on_your_others_equal_to_their_toughness()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 2, 3), Mine(game, 4, 1), Foe(game)];
        var it = Play(game, "Canopy Gargantuan", "{5}{G}{G}");
        Assert.Equal("7/7 Flying,Ward", Is(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", all));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3,1,0", "5/6 5/2 2/2 7/7"), (Counted(game, "+1/+1", all), PTs(game, [.. all, it])));
    }

    [Fact]
    public void Canopy_Gargantuan_is_warded()
    {
        var game = Start(second: new Do("Canopy Gargantuan"));
        var it = Put(game, "Canopy Gargantuan");
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("{G}{G},{1}{G/W},{W}", 4)]
    public void Reverent_Hunter_enters_and_grows_by_your_devotion_to_green(string costs, int counters)
    {
        var game = Start();
        foreach (var cost in costs.Split(',').Where(x => x != "")) Charm(game, cost: cost);
        Charm(game, P1, cost: "{G}{G}");
        var it = Play(game, "Reverent Hunter", "{2}{G}");
        Assert.Equal((counters, $"{counters + 1}/{counters + 1}"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("Mine|Other", false, "1,1,0,0")]
    [InlineData("Earth Kingdom Soldier|Mine", false, "1,0,1,0")]
    [InlineData("", true, "0,0,0,0")]
    public void Earth_Kingdom_Soldier_strengthens_up_to_two_of_your_creatures(string wants, bool few, string counters)
    {
        var game = Start(new Do(wants, few: few));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Held(game, "Earth Kingdom Soldier");
        Assert.Equal((false, false, true), (For(game, it, "{5}"), For(game, it, "{3}{G}"), For(game, it, "{4}{W}")));
        As(game, it, "{4}{G}");
        Assert.Equal((counters, "Earth Kingdom Soldier,Mine,Other", true), (Counted(game, "+1/+1", mine, other, it, foe), Offer(game), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("Mine|Other", false, "1,1,0,0")]
    [InlineData("Other", false, "0,1,0,0")]
    [InlineData("", true, "0,0,0,0")]
    public void Basris_Acolyte_strengthens_up_to_two_others(string wants, bool few, string counters)
    {
        var game = Start(new Do(wants, few: few));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Basri's Acolyte", "{2}{W}{W}");
        Assert.Equal((counters, "Mine,Other", "2/3 Lifelink"), (Counted(game, "+1/+1", mine, other, it, foe), Offer(game), Is(game, it)));
    }

    [Theory]
    [InlineData(true, "1,1,0")]
    [InlineData(false, "0,0,0")]
    public void Lagorin_strengthens_mounts_and_vehicles_as_it_attacks_saddled(bool saddled, string counters)
    {
        var game = Start(new Do("Lagorin, Soul of Alacria|Spider-Mobile"));
        var it = Play(game, "Lagorin, Soul of Alacria", "{G}{W}");
        var mine = Mine(game);
        var (car, mount) = (Put(game, "Spider-Mobile"), Put(game, Body("Steed", type: "Mount"), P1));
        if (saddled)
        {
            OnlyAsASorcery(game, it, "", "saddle");
            Pay(game, it, "", "saddle");
            Assert.True(Tapped(game, mine));
        }
        Declare(game, it);
        Assert.Equal((counters, saddled ? "Lagorin, Soul of Alacria,Spider-Mobile,Steed" : null), (Counted(game, "+1/+1", it, car, mount), Offer(game)));
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(false, "1,1,0")]
    [InlineData(true, "0,0,0")]
    public void Agent_Bishop_strengthens_up_to_two_creatures_in_your_combat(bool few, string counters)
    {
        var game = Start(new Do(few ? "" : "Mine|Foe", few: few));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Agent Bishop, Man in Black", "{2}{W}");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", mine, foe, it));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(counters, Counted(game, "+1/+1", mine, foe, it));
    }

    [Theory]
    [InlineData(2, "1,1,0,0")]
    [InlineData(1, "0,0,0,0")]
    public void Masters_Guidance_strengthens_two_attackers_when_two_legends_attack(int legends, string counters)
    {
        var game = Start(new Do("Bear|First"));
        Play(game, "Master's Guidance", "{2}{G}");
        var legend = Body("First") with { Supertypes = ["Legendary"] };
        ObjectId[] team = [Mine(game, name: "Bear"), Put(game, legend, P0), Put(game, legend with { Name = "Second", Supertypes = legends == 2 ? ["Legendary"] : [] }, P0)];
        var home = Put(game, legend with { Name = "Home" }, P0);
        Declare(game, team);
        Assert.Equal((counters, legends == 2 ? "Bear,First,Second" : null), (Counted(game, "+1/+1", [.. team, home]), Offer(game)));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 0)]
    public void Masters_Guidance_draws_at_your_end_step_with_power_four(int power, int drawn)
    {
        var game = Start();
        Put(game, "Master's Guidance");
        Mine(game, power);
        Foe(game, 5, 5);
        Go(game, Step.End);
        Assert.Equal(drawn, Hand(game));
        Turn(game, P1, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Hunter_of_Eyeblights_marks_a_creature_of_theirs_and_destroys_marked_ones()
    {
        var game = Start(new Do("Foe|Odd"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Hunter of Eyeblights", "{3}{B}{B}");
        Assert.Equal(("0,1", "Foe"), (Counted(game, "+1/+1", mine, foe), Offer(game)));
        var odd = Mine(game, name: "Odd");
        Count(game, odd, "charge", 1);
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Graveyard, "Foe,Odd"), (In(game, foe), Offer(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal(Zone.Graveyard, In(game, odd));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{2}{B}"));
    }

    [Fact]
    public void Sunset_Saboteur_strengthens_a_creature_of_theirs_as_it_attacks()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Sunset Saboteur", "{1}{B}");
        Assert.Equal("4/1 Menace,Ward", Is(game, it));
        Declare(game, it);
        Assert.Equal(("0,1,0", "Foe"), (Counted(game, "+1/+1", mine, foe, it), Offer(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sunset_Saboteur_is_warded_by_a_discard(bool card)
    {
        var game = Start(second: new Do("Sunset Saboteur"));
        var it = Put(game, "Sunset Saboteur");
        if (card) Held(game, Bear, P1);
        Cast(game, "Shock", P1);
        Assert.Equal((card ? Zone.Graveyard : Zone.Battlefield, 0, card ? 2 : 1), (In(game, it), Hand(game, P1), Buried(game, P1)));
    }

    [Fact]
    public void Aku_Djinn_strengthens_your_opponents_creatures()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game)];
        var it = Play(game, "Aku Djinn", "{3}{B}{B}");
        Assert.Equal("5/6 Trample", Is(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", all));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("0,1,1,0", Counted(game, "+1/+1", [.. all, it]));
    }

    [Theory]
    [InlineData("evoke", "P0", "1,1,0")]
    [InlineData("exile", "P0", "1,1,0")]
    [InlineData("dies", "P1", "0,0,1")]
    public void Meadowboon_strengthens_a_players_creatures_as_it_leaves(string how, string whose, string counters)
    {
        var game = Start(new Do(whose));
        ObjectId[] all = [Mine(game), Mine(game), Foe(game)];
        if (how == "evoke") Assert.Equal(Zone.Graveyard, In(game, Way(game, "Meadowboon", "{3}{W}", "with evoke")));
        else
        {
            var it = Play(game, "Meadowboon", "{2}{W}{W}");
            Assert.Equal(("3/3", "0,0,0"), (PT(game, it), Counted(game, "+1/+1", all)));
            game.MoveToZone(it, how == "dies" ? Zone.Graveyard : Zone.Exile);
            Settle(game);
        }
        Assert.Equal(counters, Counted(game, "+1/+1", all));
    }

    [Fact]
    public void Vodalian_Wave_Knight_strengthens_your_other_Merfolk_and_Knights_as_you_draw()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, type: "Merfolk"), Mine(game, type: "Knight"), Mine(game, type: "Merfolk Knight"), Mine(game), Foe(game, type: "Knight")];
        var it = Play(game, "Vodalian Wave-Knight", "{2}{W}{U}");
        Draws(game, 1, P1);
        Assert.Equal("0,0,0,0,0", Counted(game, "+1/+1", all));
        Draws(game, 1);
        Assert.Equal("1,1,1,0,0,0", Counted(game, "+1/+1", [.. all, it]));
        Draws(game, 2);
        Assert.Equal("3,3,3,0,0,0", Counted(game, "+1/+1", [.. all, it]));
    }

    [Fact]
    public void Generous_Pup_shares_its_counters_once_each_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Generous Pup", "{1}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        Count(game, mine, "+1/+1", 1);
        Count(game, it, "charge", 1);
        Assert.Equal("1,0,0", Counted(game, "+1/+1", mine, foe, it));
        Count(game, it, "+1/+1", 3);
        Assert.Equal("2,0,3", Counted(game, "+1/+1", mine, foe, it));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("2,0,4", Counted(game, "+1/+1", mine, foe, it));
        Turn(game, P1);
        Count(game, it, "+1/+1", 1);
        Assert.Equal("3,0,5", Counted(game, "+1/+1", mine, foe, it));
    }

    [Fact]
    public void Hulk_must_attack_and_strengthens_your_others()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Hulk, Brutal Brawler", "{2}{G}{G}");
        Assert.Equal(("Hulk, Brutal Brawler", "1,0,0"), (Declare(game), Counted(game, "+1/+1", mine, foe, it)));
    }

    [Theory]
    [InlineData(0, "{10}{G}")]
    [InlineData(3, "{7}{G}")]
    [InlineData(12, "{G}")]
    public void Primeval_Protector_costs_less_for_their_creatures_and_strengthens_yours(int foes, string cost)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game)];
        for (var i = 0; i < foes; i++) Foe(game);
        Stone(game, P1);
        var it = Play(game, "Primeval Protector", cost);
        Assert.Equal(("10/10", "1,1,0"), (PT(game, it), Counted(game, "+1/+1", [.. all, it])));
        Assert.Equal(0, game.State.Battlefield.Where(x => x.Controller == P1).Sum(x => x.CountersOf("+1/+1")));
    }

    [Fact]
    public void Victorys_Envoy_strengthens_your_others_each_upkeep()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Victory's Envoy", "{3}{W}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", mine, foe, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("1,0,0", "3/3"), (Counted(game, "+1/+1", mine, foe, it), PT(game, it)));
    }

    [Fact]
    public void Monica_Rambeau_becomes_Photon_who_strengthens_your_others_with_noncreature_spells()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Monica Rambeau // Photon, Living Light", "{2}{W}");
        Spell(game, "{1}");
        Assert.Equal(("4/4 Flying,Prowess", "0,0,0"), (Is(game, it), Counted(game, "+1/+1", mine, foe, it)));
        OnlyAsASorcery(game, it, "{2}{R}{W}{W}");
        Pay(game, it, "{2}{R}{W}{W}");
        Assert.Equal("5/5 Flying,Hexproof,Prowess", Is(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("4/4", PT(game, it));
        As(game, Body("Ox"), "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", mine, foe, it));
        Spell(game, "{1}", "Artifact");
        Assert.Equal(("1,0,0", "5/5"), (Counted(game, "+1/+1", mine, foe, it), PT(game, it)));
    }

    [Fact]
    public void Picard_strengthens_another_creature_as_he_enters_or_attacks()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Picard, Steadfast Captain", "{4}{W}{W}");
        Assert.Equal(("2,0,0", "Mine"), (Counted(game, "+1/+1", mine, foe, it), Offer(game)));
        Declare(game, it);
        Assert.Equal(("4,0,0", "4/4"), (Counted(game, "+1/+1", mine, foe, it), PT(game, it)));
    }

    [Fact]
    public void Ascendant_Dustspeaker_strengthens_another_and_exiles_cards_from_graveyards()
    {
        var game = Start(new Do("Mine|Dead"));
        var (mine, foe) = (Mine(game), Foe(game));
        var (dead, other) = (Grave(game, Creature("Dead"), P1), Grave(game, Bear));
        var it = Play(game, "Ascendant Dustspeaker", "{4}{W}");
        Assert.Equal(("1,0,0", "Mine", "3/4 Flying"), (Counted(game, "+1/+1", mine, foe, it), Offer(game), Is(game, it)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(Zone.Graveyard, In(game, dead));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((Zone.Exile, Zone.Graveyard, "Dead,Test Bear"), (In(game, dead), In(game, other), Offer(game)));
    }

    [Fact]
    public void Ascendant_Dustspeaker_may_exile_nothing()
    {
        var game = Start(new Do(few: true));
        Put(game, "Ascendant Dustspeaker");
        var dead = Grave(game, Bear);
        Go(game, Step.BeginCombat);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Guardian_Shield_Bearer_turned_face_up_strengthens_itself_and_another()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Way(game, "Guardian Shield-Bearer", "{3}", "face down");
        Assert.Equal(("2/2", "0,0,0"), (Is(game, it), Counted(game, "+1/+1", mine, foe, it)));
        Unmask(game, it, "{3}{G}");
        Assert.Equal(("1,0,1", "3/2", "Mine"), (Counted(game, "+1/+1", mine, foe, it), PT(game, it), Offer(game)));
        var open = Play(game, "Guardian Shield-Bearer", "{1}{G}");
        Assert.Equal(("1,0,1,0", "2/1"), (Counted(game, "+1/+1", mine, foe, it, open), PT(game, open)));
    }

    [Fact]
    public void Avabruck_Caretaker_strengthens_another_by_day_and_all_by_night()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe, stone) = (Mine(game), Mine(game, name: "Other"), Foe(game), Stone(game));
        var it = Play(game, "Avabruck Caretaker // Hollowhenge Huntmaster", "{4}{G}{G}");
        Assert.Equal(("Day", "4/4 Green Creature Human Werewolf", true, false), (game.State.DayNight, Looks(game, it), Has(game, it, "Hexproof"), Has(game, mine, "Hexproof")));
        Go(game, Step.BeginCombat);
        Assert.Equal(("2,0,0,0", "Mine,Other"), (Counted(game, "+1/+1", mine, other, foe, it), Offer(game)));
        game.Emit(new CombatEnded());
        game.PlayTurn(P1);
        Assert.Equal("Day", game.State.DayNight);
        game.PlayTurn(P0);
        Assert.Equal(("Night", "Green Creature Werewolf"), (game.State.DayNight, Looks(game, it)[4..]));
        Assert.Equal("4,2,0,2", Counted(game, "+1/+1", mine, other, foe, it));
        Assert.Equal(("8/8", "HHH-"), (PT(game, it), string.Concat(new[] { mine, stone, it, foe }.Select(x => Has(game, x, "Hexproof") ? "H" : "-"))));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("4,2,0,2", Counted(game, "+1/+1", mine, other, foe, it));
    }

    [Theory]
    [InlineData("Sorcery", "Lesson", 1)]
    [InlineData("Enchantment", "Saga", 1)]
    [InlineData("Enchantment", "Shrine", 1)]
    [InlineData("Enchantment", "Aura Curse", 0)]
    [InlineData("Sorcery", "", 0)]
    public void Guru_Pathik_strengthens_another_with_Lessons_Sagas_and_Shrines(string type, string subtype, int counters)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Enter(game, "Guru Pathik");
        var card = Kind("Word", "{1}", type, subtype);
        var spell = As(game, card, "{1}", settle: false);
        game.CheckStateAndTriggers();
        if (counters > 0) ResolveTop(game);
        Assert.Equal((Zone.Stack, $"{counters},0,0"), (In(game, spell), Counted(game, "+1/+1", mine, foe, it)));
        Turn(game, P1);
        As(game, card with { Types = ["Instant"] }, "{1}", by: P1);
        Assert.Equal($"{counters},0,0", Counted(game, "+1/+1", mine, foe, it));
    }

    [Theory]
    [InlineData("Word", "Word")]
    [InlineData("Tale", "Tale")]
    [InlineData("nothing", "")]
    public void Guru_Pathik_looks_at_five_cards_for_a_Lesson_Saga_or_Shrine(string wanted, string found)
    {
        var game = Start(new Do(wanted, yes: found != "", few: found == ""));
        Top(game, Kind("Deep", "{1}", "Sorcery", "Lesson"));
        Deck(game, "Ox:1 Elk:1 Rune:1:Instant");
        Top(game, Kind("Tale", "{1}", "Enchantment", "Saga"));
        Top(game, Kind("Word", "{1}", "Sorcery", "Lesson"));
        var it = Held(game, "Guru Pathik");
        Assert.Equal((false, false, true), (For(game, it, "{4}"), For(game, it, "{1}{G}{U}"), For(game, it, "{2}{U}{U}")));
        As(game, it, "{2}{G}{U}");
        Assert.Equal(("2/4", found, "Deep", found == "" ? 46 : 45), (PT(game, it), HandOf(game), Tops(game, 1), Library(game)));
        Assert.Equal(string.Join(",", new[] { "Elk", "Ox", "Rune", "Tale", "Word" }.Where(x => x != found)), Bottoms(game, found == "" ? 5 : 4));
    }

    [Fact]
    public void Iron_Monger_strengthens_your_Villains_as_a_creature_of_yours_connives()
    {
        var game = Start();
        var it = Play(game, "Iron Monger, Sadistic Tycoon", "{2}{B}");
        ObjectId[] all = [it, Mine(game, type: "Villain"), Mine(game), Foe(game, type: "Villain")];
        Assert.Equal("2/2 Flying", Is(game, it));
        Come(game, Named("Raffine's Informant"), P1);
        Assert.Equal("0,0,0,0", Counted(game, "+1/+1", all));
        Come(game, Named("Raffine's Informant"));
        Assert.Equal("1,1,0,0", Counted(game, "+1/+1", all));
    }

    [Fact]
    public void Nazgul_grow_as_the_Ring_tempts_you()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, type: "Wraith"), Mine(game), Foe(game, type: "Wraith")];
        var it = Play(game, "Nazgûl", "{2}{B}");
        Assert.Equal((1, 0, "1,0,0,1", "2/3 Deathtouch"), (game.P0().RingTempted, game.P1().RingTempted, Counted(game, "+1/+1", [.. all, it]), Is(game, it)));
        Play(game, "Nazgûl", "{2}{B}");
        Assert.Equal((2, "3,0,0,3"), (game.P0().RingTempted, Counted(game, "+1/+1", [.. all, it])));
        Grave(game, Bear, P1);
        Turn(game, P1);
        Cast(game, "Sam's Desperate Rescue", P1);
        Assert.Equal((1, "3,0,0,3"), (game.P1().RingTempted, Counted(game, "+1/+1", [.. all, it])));
    }

    [Theory]
    [InlineData(false, "1,1,0")]
    [InlineData(true, "0,0,0")]
    public void Borborygmos_strengthens_your_creatures_as_it_hits_a_player(bool blocked, string counters)
    {
        var game = Start();
        var it = Play(game, "Borborygmos", "{3}{R}{R}{G}{G}");
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Assert.Equal("6/7 Trample", Is(game, it));
        Hit(game, it, P1, 1, false);
        Fight(game, [mine]);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", it, mine, foe));
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal(counters, Counted(game, "+1/+1", it, mine, foe));
    }

    [Fact]
    public void Fire_Nation_Sentinels_strengthen_all_as_their_nontoken_creatures_die()
    {
        var game = Start();
        var it = Play(game, "Fire Nation Sentinels", "{3}{B}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, Mine(game));
        Come(game, Named("Biogenic Ooze"), P1);
        Dies(game, Tokens(game, P1).Single().Id);
        Dies(game, Stone(game, P1));
        Assert.Equal("0,0,0", Counted(game, "+1/+1", it, mine, foe));
        Dies(game, Foe(game));
        Assert.Equal("1,1,0", Counted(game, "+1/+1", it, mine, foe));
    }

    [Fact]
    public void Hungry_Lynx_gives_them_Rats_and_feeds_your_Cats_with_them()
    {
        var game = Start();
        var it = Play(game, "Hungry Lynx", "{1}{G}");
        var (cat, mine, theirs) = (Mine(game, type: "Cat"), Mine(game), Foe(game, type: "Cat"));
        Go(game, Step.End);
        var rat = Tokens(game, P1).Single().Id;
        Assert.Equal(("1/1 Black Creature Rat", "1/1 Deathtouch"), (Looks(game, rat), Is(game, rat)));
        Hit(game, rat, cat, 1);
        Hit(game, rat, mine, 1);
        Assert.Equal((Zone.Battlefield, 0, Zone.Graveyard), (In(game, cat), Damage(game, cat), In(game, mine)));
        Dies(game, rat);
        Dies(game, Foe(game));
        Assert.Equal("1,1,0", Counted(game, "+1/+1", it, cat, theirs));
        Dies(game, Mine(game, type: "Rat"));
        Assert.Equal("2,2,0", Counted(game, "+1/+1", it, cat, theirs));
        Turn(game, P1, Step.End);
        Assert.Empty(Tokens(game, P1));
    }

    [Theory]
    [InlineData("it", true)]
    [InlineData("cat", true)]
    [InlineData("bear", false)]
    public void Hungry_Lynx_keeps_Rats_from_blocking_Cats(string attacker, bool kept)
    {
        var game = Start();
        var ids = new Dictionary<string, ObjectId> { ["it"] = Put(game, "Hungry Lynx"), ["cat"] = Mine(game, type: "Cat"), ["bear"] = Mine(game) };
        var rat = Foe(game, name: "Rat", type: "Rat");
        Declare(game, ids[attacker]);
        Assert.Equal(kept ? "" : "Rat", Blocks(game, (rat, ids[attacker])));
    }

    [Fact]
    public void Cordial_Vampire_strengthens_your_Vampires_with_each_death()
    {
        var game = Start();
        var it = Play(game, "Cordial Vampire", "{B}{B}");
        ObjectId[] all = [it, Mine(game, type: "Vampire"), Mine(game), Foe(game, type: "Vampire")];
        Dies(game, Foe(game));
        Dies(game, Mine(game));
        Dies(game, Stone(game));
        Assert.Equal("2,2,0,0", Counted(game, "+1/+1", all));
        Dies(game, it);
        Assert.Equal("3,0,0", Counted(game, "+1/+1", all[1..]));
    }

    [Fact]
    public void Cathars_Crusade_strengthens_all_with_each_newcomer()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Cathars' Crusade", "{3}{W}{W}");
        Come(game, Bear, P1);
        Stone(game);
        Settle(game);
        Assert.Equal("0,0", Counted(game, "+1/+1", mine, foe));
        var late = Come(game, Bear);
        Assert.Equal("1,0,1", Counted(game, "+1/+1", mine, foe, late));
    }

    [Fact]
    public void Biogenic_Ooze_makes_Oozes_and_strengthens_them_at_your_end_step()
    {
        var game = Start();
        var it = Play(game, "Biogenic Ooze", "{3}{G}{G}");
        Assert.Equal(("2/2", "2/2 Green Creature Ooze"), (PT(game, it), Made(game)));
        Pay(game, it, "{1}{G}{G}{G}");
        Assert.Equal("2/2 Green Creature Ooze, 2/2 Green Creature Ooze", Made(game));
        var (mine, foe) = (Mine(game), Foe(game, type: "Ooze"));
        Turn(game, P1, Step.End);
        Assert.Equal(0, Counters(game, it));
        Turn(game, P0, Step.End);
        Assert.Equal(("1,0,0", "3/3 Green Creature Ooze, 3/3 Green Creature Ooze"), (Counted(game, "+1/+1", it, mine, foe), Made(game)));
    }

    [Fact]
    public void Archangel_of_Thune_strengthens_your_creatures_as_you_gain_life()
    {
        var game = Start();
        var it = Play(game, "Archangel of Thune", "{3}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("3/4 Flying,Lifelink", Is(game, it));
        Gain(game, 2, P1);
        Gain(game, 5);
        Assert.Equal("1,1,0", Counted(game, "+1/+1", it, mine, foe));
        Fight(game, [it]);
        Assert.Equal((29, "2,2,0"), (Life(game), Counted(game, "+1/+1", it, mine, foe)));
    }

    [Fact]
    public void Mazirek_strengthens_your_creatures_as_anyone_sacrifices_another_permanent()
    {
        var game = Start();
        var it = Play(game, "Mazirek, Kraul Death Priest", "{3}{B}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("2/2 Flying", Is(game, it));
        Dies(game, Mine(game));
        Assert.Equal("0,0,0", Counted(game, "+1/+1", it, mine, foe));
        Offer(game, Put(game, "Forest"));
        Offer(game, Stone(game, P1), P1);
        Assert.Equal("2,2,0", Counted(game, "+1/+1", it, mine, foe));
        Offer(game, it);
        Assert.Equal("2,0", Counted(game, "+1/+1", mine, foe));
    }

    [Theory]
    [InlineData("Foresee", "{3}{U}")]
    [InlineData("Contingency Plan", "{1}{U}")]
    public void Denzilore_Fatehold_strengthens_your_creatures_as_you_scry_or_surveil(string card, string cost)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        var it = Play(game, "Denzilore Fatehold", "{1}{W}{U}{U}");
        Assert.Equal("3/4 Flash,Flying", Is(game, it));
        As(game, card, cost, by: P1);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", it, mine, foe));
        Turn(game, P0);
        As(game, card, cost);
        Assert.Equal("1,1,0", Counted(game, "+1/+1", it, mine, foe));
    }

    [Theory]
    [InlineData("{4}", "Artifact", 1)]
    [InlineData("{3}", "Artifact", 0)]
    [InlineData("{5}", "Sorcery", 0)]
    public void Zuri_strengthens_your_creatures_with_a_great_artifact_spell(string cost, string type, int counters)
    {
        var game = Start();
        var it = Play(game, "Zuri, Warrior of Wakanda", "{1}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("2/2 Trample", Is(game, it));
        Spell(game, cost, type);
        Assert.Equal($"{counters},{counters},0", Counted(game, "+1/+1", it, mine, foe));
        Turn(game, P1);
        Spell(game, cost, type, P1);
        Assert.Equal($"{counters},{counters},0", Counted(game, "+1/+1", it, mine, foe));
    }

    [Fact]
    public void Green_Goblin_strengthens_a_Goblin_for_a_nonland_card_and_finds_Treasure_for_a_land()
    {
        var game = Start(new Do("Imp"));
        var it = Play(game, "Green Goblin, Nemesis", "{2}{B}{R}");
        var (imp, mine, foe) = (Mine(game, name: "Imp", type: "Goblin"), Mine(game), Foe(game, type: "Goblin"));
        Assert.Equal("3/3 Flying", Is(game, it));
        Throw(game, Bear, P1);
        Throw(game, Named("Forest"), P1);
        Assert.Equal(("0,0,0,0", 0), (Counted(game, "+1/+1", it, imp, mine, foe), Tokens(game).Count));
        Throw(game, Bear);
        Assert.Equal(("0,1,0,0", "Green Goblin, Nemesis,Imp", 0), (Counted(game, "+1/+1", it, imp, mine, foe), Offer(game), Tokens(game).Count));
        Throw(game, Named("Forest"));
        Assert.Equal(("0,1,0,0", "Colorless Artifact Treasure", true), (Counted(game, "+1/+1", it, imp, mine, foe), Made(game), Tokens(game).Single().Tapped));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Solitary_Sanctuary_stuns_a_creature_and_strengthens_one_of_yours_if_it_was_untapped(bool tapped, int counters)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe, own) = (Mine(game), Foe(game), Mine(game, name: "Own"));
        if (tapped) Tire(game, foe);
        Play(game, "Solitary Sanctuary", "{2}{W}");
        Assert.Equal((true, 1, $"{counters},0,0"), (Tapped(game, foe), Counters(game, foe, "stun"), Counted(game, "+1/+1", mine, foe, own)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
        Declare(game, foe);
        Assert.Equal((true, $"{counters},0,0"), (Tapped(game, foe), Counted(game, "+1/+1", mine, foe, own)));
    }

    [Theory]
    [InlineData("Foe", 1)]
    [InlineData("Own", 0)]
    public void Solitary_Sanctuary_answers_when_you_tap_their_creature_only(string aim, int counters)
    {
        var game = Start(new Do(aim + "|Mine"));
        Put(game, "Solitary Sanctuary");
        var (mine, foe) = (Mine(game), Foe(game));
        Mine(game, name: "Own");
        As(game, "Dispatch", "{W}");
        Assert.Equal((true, $"{counters},0"), (Tapped(game, game.Find(aim).Id), Counted(game, "+1/+1", mine, foe)));
    }

    [Theory]
    [InlineData(1, "Night", "6/6")]
    [InlineData(2, "Day", "4/4")]
    public void Hollowhenge_Huntmaster_turns_back_after_a_turn_with_two_spells_of_its_player(int spells, string then, string size)
    {
        var game = Start();
        game.SetDayNight("Night");
        var it = Come(game, Named("Avabruck Caretaker // Hollowhenge Huntmaster"));
        Assert.Equal("6/6 Hexproof", Is(game, it).Replace("Nightbound,", "").Replace(",Nightbound", ""));
        for (var i = 0; i < spells; i++) Spell(game, "{1}");
        game.PlayTurn(P1);
        Assert.Equal((then, size), (game.State.DayNight, PT(game, it)));
    }

    // ---- Further corners ----

    [Fact]
    public void Wild_Defiance_answers_once_to_a_spell_that_aims_three_times_at_a_creature()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Put(game, "Wild Defiance");
        As(game, "Seeds of Strength", "{G}{W}");
        Assert.Equal("8/8 2/2", PTs(game, mine, other));
    }

    [Fact]
    public void Cordial_Vampire_that_dies_with_others_counts_them_all()
    {
        var game = Start();
        var it = Put(game, "Cordial Vampire");
        var (stays, foe) = (Mine(game, type: "Vampire", keywords: "Indestructible"), Foe(game));
        Mine(game);
        As(game, "Day of Judgment", "{2}{W}{W}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, 3), (In(game, it), In(game, foe), Counters(game, stays)));
    }

    [Fact]
    public void Hungry_Lynx_that_dies_with_a_Rat_still_feeds_the_other_Cats()
    {
        var game = Start();
        var it = Put(game, "Hungry Lynx");
        var cat = Mine(game, type: "Cat", keywords: "Indestructible");
        Foe(game, type: "Rat");
        As(game, "Day of Judgment", "{2}{W}{W}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Counters(game, cat)));
    }

    [Fact]
    public void Mazirek_sacrificed_with_others_counts_the_others()
    {
        var game = Start(new Do("Mazirek, Kraul Death Priest|Mine"));
        var it = Put(game, "Mazirek, Kraul Death Priest");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Foe(game);
        Foe(game);
        As(game, "Barter in Blood", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, 3), (In(game, it), In(game, mine), Counters(game, other)));
    }

    [Theory]
    [InlineData("Mayhem Devil|Mine")]
    [InlineData("Mine|Mayhem Devil")]
    public void Mayhem_Devil_counts_what_is_sacrificed_with_it_in_either_order(string order)
    {
        var game = Start(new Do(order + "|P1"));
        Put(game, "Mayhem Devil");
        Mine(game);
        As(game, "Barter in Blood", "{2}{B}{B}");
        Assert.Equal((0, 18), (game.State.Battlefield.Count(), Life(game, P1)));
    }

    [Fact]
    public void Mazirek_does_not_count_what_is_sacrificed_later_or_after_it_was_destroyed()
    {
        var game = Start();
        var it = Put(game, "Mazirek, Kraul Death Priest");
        var mine = Mine(game);
        game.Sacrifice(P0, it);
        game.Draw(P0, 1);
        game.Sacrifice(P0, Put(game, "Forest"));
        Settle(game);
        Assert.Equal(0, Counters(game, mine));
        game.MoveToZone(Put(game, "Mazirek, Kraul Death Priest"), Zone.Graveyard);
        game.Sacrifice(P0, Put(game, "Forest"));
        Settle(game);
        Assert.Equal(0, Counters(game, mine));
    }

    [Theory]
    [InlineData("Sabotage Strategist")]
    [InlineData("Briar Patch")]
    public void Those_who_attack_your_planeswalker_are_not_weakened(string card)
    {
        var game = Start();
        Put(game, card);
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker"), P0);
        Count(game, walker, "loyalty", 5);
        var foe = Foe(game);
        Of(game, P1).Against = TargetRef.Of(walker);
        Beset(game, foe);
        Assert.Equal("2/2", PT(game, foe));
        Strike(game);
        Assert.Equal((3, 20), (Counters(game, walker, "loyalty"), Life(game)));
    }

    [Theory]
    [InlineData(true, "Blaring Recruiter")]
    [InlineData(false, "")]
    public void Blaring_Captain_lets_the_player_aimed_at_fetch_its_partner(bool fetches, string hand)
    {
        var game = Start(new Do("P1"), new Do("Blaring Recruiter", yes: fetches));
        Top(game, "Blaring Recruiter", P1);
        Play(game, "Blaring Captain", "{3}{B}");
        Assert.Equal((hand, 0), (HandOf(game, P1), Hand(game)));
    }

    [Fact]
    public void Ojer_Pakpatiq_dies_back_to_its_owner()
    {
        var game = Start(second: new Do("Ojer Pakpatiq, Deepest Epoch // Temple of Cyclical Time|Ojer Pakpatiq, Deepest Epoch"));
        var it = Put(game, "Ojer Pakpatiq, Deepest Epoch // Temple of Cyclical Time");
        Turn(game, P1);
        Cast(game, "Act of Treason", P1);
        Assert.Equal(P1, game.State.Object(it).Controller);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P0, 3), (In(game, it), game.State.Object(it).Controller, Counters(game, it, "time")));
    }
}
