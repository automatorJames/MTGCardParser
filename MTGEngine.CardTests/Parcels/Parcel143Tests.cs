using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 143: a hundred and forty cards, each with an ability that no other card has.</summary>
public sealed class Parcel143Tests : CardPlay
{
    /// <summary>
    /// Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); the
    /// modes are those of <see cref="Modes"/> in turn, once there are any; keeps what was asked.
    /// </summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        public Queue<string> Modes;

        /// <summary>Asked first, for an answer that none of the others can give.</summary>
        public Func<GameState, Decision, DecisionResponse> Says;

        /// <summary>The cards of the first pile, and which pile is picked.</summary>
        public (string Cards, int Pick)? Pile;

        /// <summary>Cards put back "in any order" go in this one.</summary>
        public string[] Order;

        /// <summary>Once this is so, the answer to every yes or no is no.</summary>
        public Func<bool> Until = () => false;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => Name(state, x)).Order())));
            if (Modes is not null && decision is YesNo { Prompt: "Choose another mode?" }) return new DecisionResponse(Yes: Modes.Count > 0);
            if (Says?.Invoke(state, decision) is { } said) return said;
            if (Pile is { } piles)
                switch (decision)
                {
                    case ChooseTargets piled when piled.Prompt.Contains("first pile"): return DecisionResponse.Of(piled.Candidates.Where(x => piles.Cards.Split('|').Contains(Name(state, x))));
                    case ChooseOne { Prompt: "Choose a pile" }: return DecisionResponse.Choose(piles.Pick);
                }
            if (Order is not null && decision is ChooseOne going && going.Prompt.StartsWith("Choose the card to put")) return DecisionResponse.Choose(Math.Max(0, going.Options.IndexOf(Order.First(going.Options.Contains))));
            if (Modes is { Count: > 0 } && decision is ChooseOne { Modes: not null } modal)
            {
                var wanted = Modes.Dequeue();
                var at = modal.Options.FindIndex(x => x.Contains(wanted, StringComparison.OrdinalIgnoreCase));
                return DecisionResponse.Choose(at >= 0 ? at : throw new InvalidOperationException($"no mode {wanted} among {string.Join("/", modal.Options)}"));
            }
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no" && !Until());
                        case ChooseNumber when int.TryParse(pick, out var number): return new DecisionResponse(Number: number);
                        case ChooseOne { AnyName: not null }: return new DecisionResponse(Text: pick);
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
        Of(game, who).Offers.LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)).Names;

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

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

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

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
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

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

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
        foreach (var id in game.State.Player(of ?? P0).Library) game.Emit(new ObjectCeased(id));
        game.Emit(new LibraryShuffled(of ?? P0, []));
        return Deck(game, cards, of);
    }

    static string Attacking(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static ObjectId Walker(Game game, string name, int loyalty, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Loyalty(game, id)));
        Settle(game);
        return id;
    }

    /// <summary>What is offered of a planeswalker's loyalty abilities, for no mana, by label ("[-2]") and words.</summary>
    static List<ActivateAbility> Ways(Game game, ObjectId walker, string label = "[", string text = "", PlayerId? by = null)
    {
        Pool(game, "", by);
        return [.. Abilities(game, walker, by).Where(x => x.Text.Replace('−', '-').StartsWith(label, StringComparison.OrdinalIgnoreCase) && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>Activates a loyalty ability once its loyalty is <paramref name="with"/>, in a new turn of its player if one was used, and sees that the cost is paid at once.</summary>
    static void Loyal(Game game, ObjectId walker, string label, int with = 0, string text = "", bool settle = true, int x = 0)
    {
        if (with > 0) game.Emit(new CountersChanged(walker, "loyalty", with - Loyalty(game, walker)));
        if (Ways(game, walker).Count == 0) Turn(game, P0);
        var before = Loyalty(game, walker);
        if (x > 0) Say(game, "Choose X", x.ToString());
        game.Take(Ways(game, walker, label, text).First(), P0);
        Of(game).Picks.Remove("Choose X");
        Assert.Equal(before + (x > 0 ? -x : int.Parse(label.Trim('[', ']', '+'))), Loyalty(game, walker));
        if (settle) Settle(game);
    }

    static string TopOf(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    /// <summary>Everything asked so far, for whoever mends a play.</summary>
    static string Told(Game game, PlayerId? who = null) => string.Join("\n", Of(game, who).Asked.Select(x => $"{x.GetType().Name}: {x.Prompt} {(x is ChooseOne one ? string.Join("/", one.Options) : x is ChooseTargets t ? string.Join("/", t.Candidates.Select(c => Name(game.State, c))) : "")}"));

    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static void Modes(Game game, params string[] modes) => Of(game).Modes = new(modes);

    /// <summary>Four card types among the cards in the graveyard.</summary>
    static void Delirium(Game game)
    {
        foreach (var type in new[] { "Artifact", "Enchantment", "Instant", "Sorcery" }) Grave(game, Thing("Old" + type, "{1}", type));
    }

    static ObjectId Id(Game game, string name, PlayerId? of = null) => game.State.Battlefield.First(x => x.Card.Name == name && x.Controller == (of ?? P0)).Id;

    static ObjectId Cast(Game game, ObjectId card, string mana, string way = null) => As(game, card, mana, way, settle: false);

    /// <summary>The lands and other cards this player may play now, of those given.</summary>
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

    /// <summary>The next coins come up so: 'W' is heads, or won.</summary>
    static void Toss(Game game, string coins)
    {
        bool Ready()
        {
            var next = game.Rng.Copy();
            return coins.All(x => next.Next(2) == 0 == (x == 'W'));
        }
        while (!Ready()) game.Rng.Next();
    }

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Energy;

    static void Give(Game game, ObjectId id, PlayerId to)
    {
        game.Emit(new ControlChanged(id, to));
        Settle(game);
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? 'T' : 'U'));

    static string Hurt(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => Damage(game, x)));

    /// <summary>Casts it for no mana at all.</summary>
    static ObjectId Free(Game game, string card, bool settle = true)
    {
        var id = Held(game, card);
        Assert.True(For(game, id, ""), "not offered for nothing");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        if (settle) Settle(game);
        return id;
    }

    static ObjectId FaceDown(Game game, string name, PlayerId whose)
    {
        var id = Put(game, name, whose);
        game.Emit(new TurnedFace(id, true, whose));
        return id;
    }

    /// <summary>The names of these cards that a player has seen.</summary>
    static string Knows(Game game, PlayerId who, params ObjectId[] cards) => string.Join(",", cards.Where(x => game.State.Object(x).IsKnownTo(who)).Select(x => game.State.Object(x).Card.Name));

    [Theory]
    [InlineData(0, "One|Three", "One,Three", "Epiphany at the Drownyard,Two")]
    [InlineData(1, "One|Three", "Two", "Epiphany at the Drownyard,One,Three")]
    [InlineData(1, "One|Two|Three", "", "Epiphany at the Drownyard,One,Three,Two")]
    public void Epiphany_at_the_Drownyard_reveals_X_plus_one_cards_and_the_opponent_picks_your_pile(int picked, string first, string hand, string grave)
    {
        var game = Start();
        Deck(game, "One:1 Two:1 Three:1 Four:1");
        Of(game).Pile = (first, 1 - picked);
        Of(game, P1).Pile = ("", picked);
        As(game, "Epiphany at the Drownyard", "{2}{U}");
        Assert.Equal((hand, grave, "Four"), (HandOf(game), GraveOf(game), Topmost(game)));
    }

    [Theory]
    [InlineData("Ox|Elk", "Cat", 2, 1)]
    [InlineData("", "Cat|Dog", 0, 2)]
    public void Kamahls_Summons_makes_each_player_a_Bear_for_each_creature_card_they_reveal(string mine, string theirs, int bears, int others)
    {
        var game = Start();
        foreach (var name in new[] { "Ox", "Elk", "Emu" }) Held(game, Creature(name));
        Held(game, Trick());
        foreach (var name in new[] { "Cat", "Dog" }) Held(game, Creature(name), P1);
        Say(game, "Choose", mine);
        Say(game, "Choose", theirs, P1);
        As(game, "Kamahl's Summons", "{3}{G}");
        Assert.Equal((bears, others), (On(game, "Bear"), On(game, "Bear", P1)));
        Assert.All(Tokens(game).Concat(Tokens(game, P1)), x => Assert.Equal("2/2 Green Creature Bear", Looks(game, x.Id)));
        Assert.Equal(("Elk,Emu,Ox,Trick", "Cat,Dog", "Elk,Emu,Ox"), (HandOf(game), HandOf(game, P1), Offer(game, "Choose")));
    }

    [Theory]
    [InlineData(true, "Five")]
    [InlineData(false, "Five,Four,One,Three,Two")]
    public void Cathartic_Parting_has_the_owner_shuffle_it_away_and_up_to_four_cards_of_yours(bool yes, string left)
    {
        var game = Start(new Do("Relic|One|Two|Three|Four|Five", yes: yes));
        var relic = Stone(game, P0, "Relic");
        Give(game, relic, P1);
        foreach (var name in new[] { "One", "Two", "Three", "Four", "Five" }) Grave(game, Trick(name: name));
        Grave(game, Trick(name: "Alien"), P1);
        Stone(game);
        var (mine, theirs) = (Library(game), Library(game, P1));
        As(game, "Cathartic Parting", "{1}{G}");
        Assert.Equal((Zone.Library, mine + (yes ? 5 : 1), theirs, "Alien"), (In(game, relic), Library(game), Library(game, P1), GraveOf(game, P1)));
        Assert.Equal(string.Join(",", left.Split(',').Append("Cathartic Parting").Order()), GraveOf(game));
        Assert.Contains(Of(game).Offers, x => x.Names == "Relic");
        Assert.Contains(Of(game).Offers, x => x.Names == "Five,Four,One,Three,Two");
    }

    [Theory]
    [InlineData("{1}{B}", "24:20")]
    [InlineData("{1}{R}", "24:20")]
    [InlineData("{1}{G}", "20:20")]
    public void Samite_Ministration_prevents_all_that_source_deals_you_and_gains_it_for_black_or_red(string cost, string lives)
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game, cost: cost), Foe(game, name: "Other", cost: cost), Mine(game, 2, 9));
        As(game, "Samite Ministration", "{1}{W}");
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 1, false);
        Assert.Equal(lives, Lives(game));
        Hit(game, foe, mine, 2);
        Assert.Equal((2, lives), (Damage(game, mine), Lives(game)));
        Hit(game, other, P0, 4);
        Assert.Equal(Life(game), int.Parse(lives[..2]) - 4);
        Turn(game, P1);
        var before = Life(game);
        Hit(game, foe, P0, 1);
        Assert.Equal(before - 1, Life(game));
    }

    [Fact]
    public void Divine_Deflection_prevents_the_next_X_to_you_and_yours_and_deals_as_much()
    {
        var game = Start(new Do("P1"));
        var (foe, mine, other) = (Foe(game), Mine(game, 2, 9), Foe(game, 2, 9, "Other"));
        As(game, "Divine Deflection", "{5}{W}");
        Hit(game, foe, other, 1);
        Assert.Equal(("20:20", 1), (Lives(game), Damage(game, other)));
        Hit(game, foe, P0, 2);
        Assert.Equal("20:18", Lives(game));
        Hit(game, foe, mine, 4);
        Assert.Equal(("20:15", 1), (Lives(game), Damage(game, mine)));
        Hit(game, foe, P0, 2);
        Assert.Equal("18:15", Lives(game));
    }

    [Theory]
    [InlineData("{1}{W}")]
    [InlineData("{1}{B}")]
    public void Afterlife_Insurance_gives_the_creatures_you_have_afterlife_1_this_turn(string mana)
    {
        var game = Start();
        var (one, two, foe) = (Mine(game), Mine(game, name: "Two"), Foe(game));
        As(game, "Afterlife Insurance", mana);
        var late = Mine(game, name: "Late");
        Assert.Equal(1, Hand(game));
        Dies(game, late);
        Dies(game, foe);
        Assert.Empty(Tokens(game).Concat(Tokens(game, P1)));
        Dies(game, one);
        Assert.Equal("1/1 White Black Creature Spirit", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Turn(game, P1);
        Dies(game, two);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("{2}{G}", "One", "UTT")]
    [InlineData("{3}{G}{G}", "One|Two", "UUT")]
    [InlineData("{4}{G}{G}{G}", "One|Two|Foe", "UUU")]
    public void Colossal_Heroics_strengthens_and_untaps_each_target_and_costs_more_for_each(string mana, string targets, string turned)
    {
        var game = Start(new Do(targets));
        ObjectId[] all = [Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game)];
        Tire(game, all);
        As(game, "Colossal Heroics", mana);
        Assert.Equal((turned, string.Join(" ", turned.Select(x => x == 'U' ? "4/4" : "2/2"))), (Turned(game, all), PTs(game, all)));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData(0, 2, "3/7", 0)]
    [InlineData(2, 3, "2/6", 1)]
    [InlineData(1, 0, "5/9", 3)]
    public void Die_Young_gives_two_energy_and_shrinks_by_the_energy_you_pay(int had, int paid, string size, int left)
    {
        var game = Start(new Do("Foe", number: paid));
        var foe = Foe(game, 5, 9);
        game.Emit(new EnergyChanged(P0, had));
        As(game, "Die Young", "{1}{B}");
        Assert.Equal((size, left), (PT(game, foe), Energy(game)));
        Turn(game, P1);
        Assert.Equal("5/9", PT(game, foe));
    }

    [Theory]
    [InlineData("One", 1, 0)]
    [InlineData("One|Two|Three", 1, 1)]
    public void Predictive_Preparations_strengthens_one_or_two_and_flashes_back(string targets, int one, int two)
    {
        var game = Start(new Do(targets));
        ObjectId[] all = [Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game, name: "Three")];
        var it = Play(game, "Predictive Preparations", "{1}{W}");
        Assert.Equal(($"{one},{two},0", Zone.Graveyard), (string.Join(",", all.Select(x => Counters(game, x))), In(game, it)));
        Assert.False(For(game, it, "{2}{W}"));
        As(game, it, "{3}{W}", "with flashback");
        Assert.Equal(($"{2 * one},{2 * two},0", Zone.Exile), (string.Join(",", all.Select(x => Counters(game, x))), In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sivvis_Valor_takes_all_damage_to_a_creature_on_you_and_may_cost_a_tapped_creature(bool plains)
    {
        var game = Start(new Do("Ward|Helper"));
        var (foe, helper, ward) = (Foe(game), Mine(game, name: "Helper"), Mine(game, name: "Ward"));
        Tire(game, ward, Put(game, plains ? "Plains" : "Forest"));
        if (plains) Free(game, "Sivvi's Valor");
        else
        {
            Assert.False(For(game, Held(game, "Sivvi's Valor"), ""));
            Play(game, "Sivvi's Valor", "{2}{W}");
        }
        Assert.Equal(plains, Tapped(game, helper));
        Hit(game, foe, ward, 3);
        Hit(game, foe, ward, 4);
        Hit(game, foe, helper, 1);
        Assert.Equal(("13:20", "0,1"), (Lives(game), Hurt(game, ward, helper)));
        Turn(game, P1);
        Hit(game, foe, ward, 1);
        Assert.Equal(("13:20", 1), (Lives(game), Damage(game, ward)));
    }

    [Theory]
    [InlineData("Mine|Foe", "2,3", "20:20")]
    [InlineData("Mine|P1", "2,0", "20:17")]
    [InlineData("P0|Foe", "0,3", "18:20")]
    public void Captains_Maneuver_moves_the_next_X_damage_to_the_other_target(string targets, string hurt, string lives)
    {
        var game = Start(new Do(targets));
        var (mine, foe, source) = (Mine(game, 2, 9), Foe(game, 2, 9), Foe(game, name: "Source"));
        As(game, "Captain's Maneuver", "{3}{R}{W}");
        foreach (var amount in new[] { 1, 4 })
            if (targets[0] == 'P') Hit(game, source, P0, amount);
            else Hit(game, source, mine, amount);
        Assert.Equal((hurt, lives), (Hurt(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData("Plains", 21)]
    [InlineData("Ox:2", 20)]
    public void Prophecy_reveals_the_top_card_gains_a_life_for_a_land_and_draws_next_upkeep(string top, int life)
    {
        var game = Start(new Do("P1"));
        var id = Deck(game, top, P1)[0];
        As(game, "Prophecy", "{W}");
        Assert.Equal((life, 0, true, false), (Life(game), Hand(game), Shuffled(game, P1) || game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P1 && x.EffectOf is not null), Shuffled(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(id));
        Begin(game, Step.End);
        Assert.Equal(0, Hand(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("P1|Stone", 2, 0, 1)]
    [InlineData("P0|Foe", 0, 2, 0)]
    public void Fertilids_Favor_finds_the_target_player_a_tapped_land_and_puts_two_counters_on_an_artifact_or_creature(string targets, int stoned, int foed, int theirs)
    {
        var game = Start(new Do(targets));
        var (stone, foe) = (Stone(game), Foe(game));
        As(game, "Fertilid's Favor", "{3}{G}");
        Assert.Equal((stoned, foed, theirs, 1 - theirs), (Counters(game, stone), Counters(game, foe), On(game, "Plains", P1), On(game, "Forest")));
        Assert.True(game.State.Battlefield.Single(x => x.Card.Types.Contains("Land")).Tapped);
        Assert.True(Shuffled(game, theirs == 1 ? P1 : P0));
    }

    [Theory]
    [InlineData("Plains Island Swamp Mountain Forest Wastes", "Forest,Island,Mountain,Plains,Swamp")]
    [InlineData("Plains Island Swamp Mountain Mountain Wastes", "Island,Mountain,Plains,Swamp")]
    public void Gaeas_Balance_trades_five_lands_for_one_of_each_basic_type(string deck, string found)
    {
        var game = Start();
        ObjectId[] lands = [.. Enumerable.Range(0, 4).Select(_ => Put(game, "Wastes"))];
        Tire(game, lands);
        var it = Held(game, "Gaea's Balance");
        Assert.False(For(game, it, "{3}{G}"));
        var fifth = Put(game, "Wastes");
        Tire(game, fifth);
        Only(game, deck);
        As(game, it, "{3}{G}", settle: false);
        Assert.Equal("", Board(game));
        Settle(game);
        Assert.Equal((found, 5), (Board(game), lands.Append(fifth).Count(x => In(game, x) == Zone.Graveyard)));
        Assert.All(game.State.Battlefield, x => Assert.False(x.Tapped));
        Assert.True(Shuffled(game));
    }

    [Fact]
    public void Gaeas_Balance_takes_a_nonbasic_land_for_one_of_its_types()
    {
        var game = Start(new Do("Stomping Ground"));
        Tire(game, Lands(game, 5, "Wastes"));
        Only(game, "Wastes");
        var ground = Top(game, "Stomping Ground");
        As(game, "Gaea's Balance", "{3}{G}");
        Assert.Equal((Zone.Battlefield, "Stomping Ground"), (In(game, ground), Board(game)));
    }

    [Fact]
    public void Exotic_Pets_share_one_counter_of_each_kind_among_your_creatures()
    {
        var game = Start();
        var (one, two, foe, stone) = (Mine(game), Mine(game, name: "Two"), Foe(game), Stone(game));
        Count(game, one, "+1/+1", 3);
        Count(game, two, "+1/+1", 1);
        Count(game, two, "flying", 1);
        Count(game, foe, "menace", 1);
        Count(game, stone, "charge", 2);
        As(game, "Exotic Pets", "{1}{W}{U}");
        var fish = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal(2, fish.Length);
        Assert.All(fish, x => Assert.EndsWith("Blue Creature Fish", Looks(game, x)));
        int Sum(string kind) => fish.Sum(x => Counters(game, x, kind));
        Assert.Equal((1, 1, 0, 0), (Sum("+1/+1"), Sum("flying"), Sum("menace"), Sum("charge")));
        Assert.Equal((3, 1, 1), (Counters(game, one), Counters(game, two), Counters(game, two, "flying")));
        Foe(game, 1, 1, "Wall", keywords: "Flying");
        game.Emit(new SummoningSicknessCleared(P0));
        Combat(game, Step.BeginCombat, fish);
        Combat(game, Step.DeclareAttackers, fish);
        Assert.Equal("", Blocks(game, (Id(game, "Wall", P1), fish[0]), (Id(game, "Wall", P1), fish[1])));
    }

    [Fact]
    public void Aurelias_Fury_divides_X_taps_who_it_hurts_and_stops_the_noncreature_spells_of_hurt_players()
    {
        var game = Start(new Do("Foe|Second|P1"));
        var (foe, second, third) = (Foe(game, 2, 9), Foe(game, 2, 9, "Second"), Foe(game, 2, 9, "Third"));
        var (trick, body, mine) = (Held(game, Trick(type: "Instant"), P1), Held(game, Body("Flash", cost: "{1}") with { Keywords = ["Flash"] }, P1), Held(game, Trick(type: "Instant")));
        Assert.True(CanCast(game, trick, P1));
        As(game, "Aurelia's Fury", "{6}{R}{W}");
        Assert.Equal((6, "TTU"), (Damage(game, foe) + Damage(game, second) + 20 - Life(game, P1), Turned(game, foe, second, third)));
        Assert.True(Damage(game, foe) > 0 && Damage(game, second) > 0 && Life(game, P1) < 20 && Life(game) == 20);
        Assert.Equal((false, true, true), (CanCast(game, trick, P1), CanCast(game, body, P1), CanCast(game, mine)));
        Turn(game, P1);
        Assert.True(CanCast(game, trick, P1));
    }

    [Fact]
    public void Aurelias_Fury_taps_no_creature_whose_damage_was_prevented()
    {
        var game = Start(new Do("Foe|Second"), new Do("Foe"));
        var (foe, second) = (Foe(game, 2, 9), Foe(game, 2, 9, "Second"));
        As(game, "Mending Hands", "{W}", by: P1);
        As(game, "Aurelia's Fury", "{4}{R}{W}");
        Assert.Equal(("UT", 0), (Turned(game, foe, second), Damage(game, foe)));
    }

    [Fact]
    public void Pull_Through_the_Weft_returns_two_nonland_permanents_to_hand_and_two_lands_to_play_tapped()
    {
        var game = Start(new Do("Ox|Stone|Third|Forest|Swamp|Island"));
        Grave(game, Creature("Ox"));
        Grave(game, Thing("Stone", "{1}", "Artifact"));
        Grave(game, Creature("Third"));
        Grave(game, Trick());
        foreach (var land in new[] { "Forest", "Swamp", "Island" }) Grave(game, land);
        As(game, "Pull Through the Weft", "{3}{G}{G}");
        Assert.Equal(("Ox,Stone", "Forest,Swamp", "Island,Pull Through the Weft,Third,Trick"), (HandOf(game), Board(game), GraveOf(game)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
        Assert.Contains(Of(game).Offers, x => x.Names == "Ox,Stone,Third");
    }

    [Theory]
    [InlineData("Ox:2 Forest Axe:2", "Forest", "Ox,Axe")]
    [InlineData("Ox:2 Elk:2 Axe:2", "Next", "Axe,Elk,Ox")]
    public void Roots_of_Wisdom_mills_three_and_returns_a_land_or_Elf_else_draws(string deck, string hand, string grave)
    {
        var game = Start();
        Deck(game, deck + " Next:1");
        As(game, "Roots of Wisdom", "{1}{G}");
        Assert.Equal((hand, string.Join(",", grave.Split(',').Append("Roots of Wisdom").Order())), (HandOf(game), GraveOf(game)));
    }

    [Fact]
    public void Roots_of_Wisdom_may_return_an_Elf_that_was_there()
    {
        var game = Start(new Do("Old"));
        Grave(game, Creature("Old", type: "Elf"));
        Grave(game, Creature("Bear"));
        Deck(game, "Forest Axe:2 Ox:2 Next:1");
        As(game, "Roots of Wisdom", "{1}{G}");
        Assert.Equal(("Old", "Forest,Old"), (HandOf(game), Offer(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Expressive_Iteration_splits_three_cards_and_lets_you_play_the_exiled_one_this_turn(bool land)
    {
        var game = Start();
        var deck = Deck(game, land ? "One:1 Two:2 Forest Four:4" : "One:1 Two:2 Three:3 Four:4");
        Of(game).Says = (state, asked) => asked is ChooseTargets { Candidates: var all } x
            ? DecisionResponse.Of(all.OrderBy(y => Name(state, y) == (x.Prompt.Contains("bottom") ? "Two" : x.Prompt.Contains("exile", StringComparison.OrdinalIgnoreCase) ? land ? "Forest" : "Three" : "One") ? 0 : 1).Take(1)) : null;
        As(game, "Expressive Iteration", "{U}{R}");
        Assert.Equal("Hand,Library,Exile,Library", Zones(game, deck));
        Assert.Equal(("Two", "Four"), (Bottoms(game, 1), Topmost(game)));
        Assert.True(Playable(game, deck[2], "{3}"));
        if (!land)
        {
            Assert.False(Playable(game, deck[2], "{2}"));
            Turn(game, P1);
            Turn(game, P0);
            Assert.False(Playable(game, deck[2], "{3}"));
        }
        else
        {
            Land(game, deck[2]);
            Assert.Equal(Zone.Battlefield, In(game, deck[2]));
        }
    }

    [Fact]
    public void Tahngarths_Glare_lets_each_player_order_the_top_three_of_the_other()
    {
        var game = Start(new Do("P1"));
        var mine = Deck(game, "One:1 Two:1 Three:1 Four:1");
        var theirs = Deck(game, "Ace:1 King:1 Queen:1 Jack:1", P1);
        Of(game).Order = ["Queen", "Ace", "King"];
        Of(game, P1).Order = ["Three", "Two", "One"];
        As(game, "Tahngarth's Glare", "{R}");
        Assert.Equal(("Three,Two,One,Four", "Queen,Ace,King,Jack"), (TopOf(game, 4), TopOf(game, 4, P1)));
        Assert.Equal(("Ace,King,Queen", "One,Two,Three"), (Knows(game, P0, theirs), Knows(game, P1, mine)));
    }

    [Fact]
    public void Spy_Network_shows_hand_top_card_and_face_down_creatures_and_orders_your_top_four()
    {
        var game = Start(new Do("P1"));
        var mine = Deck(game, "One:1 Two:1 Three:1 Four:1 Five:1");
        var theirs = Deck(game, "Ace:1 King:1", P1);
        var (held, hidden) = (Held(game, Creature("Held"), P1), FaceDown(game, "Battering Craghorn", P1));
        Assert.Equal("", Knows(game, P0, theirs[0], theirs[1], held, hidden));
        Of(game).Order = ["Four", "Two", "Three", "One"];
        As(game, "Spy Network", "{U}");
        Assert.Equal(("Ace,Held,Battering Craghorn", "Four,Two,Three,One,Five"), (Knows(game, P0, theirs[0], theirs[1], held, hidden), TopOf(game, 5)));
        Assert.Equal(("", "Hand,Battlefield", true), (Knows(game, P1, mine), Zones(game, held, hidden), game.State.Object(hidden).FaceDown));
    }

    [Fact]
    public void Guided_Passage_has_an_opponent_pick_a_creature_a_land_and_another_card()
    {
        var game = Start(null, new Do("Ox|Swamp|Rune"));
        var deck = Only(game, "Elk:1 Ox:2 Rune:1:Instant Wheel:2:Artifact Forest Swamp");
        As(game, "Guided Passage", "{G}{U}{R}");
        Assert.Equal(("Ox,Rune,Swamp", 3, true), (HandOf(game), Library(game), Shuffled(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.To is null && deck.All(x.Objects.Contains));
        Assert.Equal(new[] { "Elk,Ox", "Forest,Swamp", "Rune,Wheel" }, Of(game, P1).Offers.Select(x => x.Names).Order());
    }

    [Theory]
    [InlineData("One:1 Other:1 Two:2 Three:3 Four:4", "Other,Three,Two")]
    [InlineData("One:1 Three:3 Four:4", "One,Three")]
    public void Gruesome_Menagerie_returns_a_creature_of_one_of_two_and_of_three(string cards, string back)
    {
        var game = Start(new Do("Other"));
        foreach (var card in cards.Split(' ')) Grave(game, Creature(card.Split(':')[0], cost: $"{{{card.Split(':')[1]}}}"));
        Grave(game, Thing("Stone", "{2}", "Artifact"));
        Grave(game, Creature("Alien", cost: "{2}"), P1);
        As(game, "Gruesome Menagerie", "{3}{B}{B}");
        Assert.Equal((back, "", "Alien"), (Board(game), Board(game, P1), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData("Ox|P0|Mine", "Mine,Ox", 4, 0)]
    [InlineData("Ox|P1|Foe", "Foe", 0, 4)]
    public void Invoke_Justice_returns_a_permanent_card_and_distributes_four_counters_for_the_target_player(string targets, string offered, int mine, int theirs)
    {
        var game = Start(new Do(targets));
        ObjectId[] all = [Mine(game), Foe(game), Stone(game)];
        var copter = Put(game, "Smuggler's Copter", P1);
        var ox = Grave(game, Creature("Ox"));
        Grave(game, Trick());
        As(game, "Invoke Justice", "{1}{W}{W}{W}{W}");
        Assert.Equal((Zone.Battlefield, mine, theirs, 0), (In(game, ox), Counters(game, all[0]) + Counters(game, ox), Counters(game, all[1]) + Counters(game, copter), Counters(game, all[2])));
        Assert.Contains(Of(game).Offers, x => x.Names == (mine > 0 ? offered : "Foe,Smuggler's Copter"));
    }

    [Theory]
    [InlineData("Ox", "Ox,Ox", "Elk,Elk,Forest,Forest,Ivy")]
    [InlineData("Yak", "", "Elk,Elk,Forest,Forest,Ivy,Ox,Ox")]
    public void Desperate_Research_takes_all_of_the_name_from_seven_and_exiles_the_rest(string name, string hand, string exiled)
    {
        var game = Start();
        Deck(game, "Ox:1 Elk:1 Forest Ivy:1 Ox:1 Elk:1 Forest Yak:1");
        Of(game).Says = (_, asked) => asked is ChooseOne { AnyName: not null } ? new DecisionResponse(Text: name) : null;
        game.CardNamed = x => x == "Forest" ? Named("Forest") : Creature(x);
        As(game, "Desperate Research", "{1}{B}");
        Assert.Equal((hand, exiled, "Yak"), (HandOf(game), ExileOf(game), Topmost(game)));
    }

    [Fact]
    public void Desperate_Research_names_no_basic_land()
    {
        var game = Start();
        Deck(game, "Forest Ox:1 Ox:1 Ox:1 Ox:1 Ox:1 Ox:1");
        Of(game).Says = (_, asked) => asked is ChooseOne { AnyName: not null } ? new DecisionResponse(Text: "Forest") : null;
        game.CardNamed = x => x == "Forest" ? Named("Forest") : Creature(x);
        As(game, "Desperate Research", "{1}{B}");
        Assert.DoesNotContain("Forest", HandOf(game));
    }

    [Theory]
    [InlineData("Two", "One", "", "One")]
    [InlineData("One", "Two", "One", "")]
    [InlineData("Two", "Three", "Two", "")]
    [InlineData("One", "Uno", "One", "Uno")]
    [InlineData("Rune", "Three", "", "Three")]
    [InlineData("Rune", "Trick", "", "")]
    public void Stronghold_Gambit_puts_the_cheapest_creature_shown_into_play(string mine, string theirs, string board, string other)
    {
        var game = Start(new Do(mine), new Do(theirs));
        foreach (var who in new[] { P0, P1 })
        {
            Held(game, Creature("One", cost: "{1}"), who);
            Held(game, Creature("Uno", cost: "{1}"), who);
            Held(game, Creature("Two", cost: "{2}"), who);
            Held(game, Creature("Three", cost: "{3}"), who);
            Held(game, Trick("{0}"), who);
            Held(game, Trick("{0}", name: "Rune"), who);
        }
        As(game, "Stronghold Gambit", "{1}{R}");
        Assert.Equal((board, other), (Board(game), Board(game, P1)));
        Assert.Equal((board == "" ? 6 : 5, other == "" ? 6 : 5), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Fortunate_Few_spares_the_two_permanents_chosen_and_the_lands()
    {
        var game = Start(new Do("Foe"), new Do("Charm"));
        ObjectId[] mine = [Mine(game), Charm(game), Put(game, "Forest")];
        ObjectId[] theirs = [Foe(game), Stone(game, P1), Put(game, "Plains", P1)];
        As(game, "Fortunate Few", "{3}{W}{W}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", "Battlefield,Graveyard,Battlefield"), (Zones(game, mine), Zones(game, theirs)));
        Assert.Equal(("Foe,Stone", "Charm,Mine"), (Offer(game), Offer(game, who: P1)));
    }

    [Theory]
    [InlineData("Creature", Zone.Battlefield)]
    [InlineData("Artifact", Zone.Exile)]
    public void Search_for_Survivors_puts_a_creature_card_into_play_and_exiles_any_other(string type, Zone to)
    {
        var game = Start();
        var card = Grave(game, Thing("Card", "{2}", type));
        Grave(game, Creature("Alien"), P1);
        As(game, "Search for Survivors", "{2}{R}");
        Assert.Equal((to, P0, "Search for Survivors", "Alien"), (In(game, card), Whose(game, card), GraveOf(game), GraveOf(game, P1)));
    }

    [Fact]
    public void Search_for_Survivors_takes_one_card_at_random_alone()
    {
        var found = new HashSet<string>();
        for (var seed = 0; seed < 30; seed++)
        {
            var game = Start();
            for (var i = 0; i < seed; i++) game.Rng.Next();
            foreach (var name in new[] { "One", "Two", "Three" }) Grave(game, Creature(name));
            As(game, "Search for Survivors", "{2}{R}");
            Assert.Equal(3, game.P0().Graveyard.Count);
            found.Add(Board(game));
        }
        Assert.Equal(["One", "Three", "Two"], found.Order());
    }

    [Theory]
    [InlineData("Two", "0,5")]
    [InlineData("One", "5,0")]
    public void Trial_of_Agony_has_the_opponent_pick_which_of_two_burns_and_the_other_cannot_block(string picked, string hurt)
    {
        var game = Start(new Do("One|Two"), new Do(picked));
        ObjectId[] foes = [Foe(game, 2, 9, "One"), Foe(game, 2, 9, "Two")];
        var (third, mine) = (Foe(game, 2, 9, "Third"), Mine(game));
        As(game, "Trial of Agony", "{R}");
        Assert.Equal((hurt, 0, "One,Third,Two", "One,Two"), (Hurt(game, foes), Damage(game, third), Offer(game), Offer(game, who: P1)));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foes[picked == "One" ? 1 : 0], mine)));
    }

    [Theory]
    [InlineData("One", true)]
    [InlineData("Two", false)]
    public void Trial_of_Agony_burns_the_one_left_when_the_other_target_is_gone(string gone, bool first)
    {
        var game = Start(new Do("One|Two"));
        ObjectId[] foes = [Foe(game, 2, 9, "One"), Foe(game, 2, 9, "Two")];
        As(game, "Trial of Agony", "{R}", settle: false);
        game.MoveToZone(Id(game, gone, P1), Zone.Hand);
        Settle(game);
        Assert.Equal(5, Damage(game, foes[first ? 1 : 0]));
    }

    [Fact]
    public void Trial_of_Agony_needs_two_creatures_of_an_opponent()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var it = Held(game, "Trial of Agony");
        Assert.False(For(game, it, "{R}"));
        Foe(game, name: "Two");
        Assert.True(For(game, it, "{R}"));
    }

    [Theory]
    [InlineData("A|C", "D|A", "Graveyard,Battlefield,Graveyard,Graveyard")]
    [InlineData("B|D", "D|B", "Battlefield,Graveyard,Battlefield,Graveyard")]
    public void Call_to_the_Void_destroys_what_each_player_chose_of_their_own_and_of_the_others(string mine, string theirs, string zones)
    {
        var game = Start(new Do(mine), new Do(theirs));
        ObjectId[] all = [Mine(game, name: "A"), Mine(game, name: "B"), Foe(game, name: "C"), Foe(game, name: "D")];
        As(game, "Call to the Void", "{4}{B}");
        Assert.Equal(zones, Zones(game, all));
        Assert.Equal(new[] { "A,B", "C,D" }, Of(game).Offers.Select(x => x.Names).Order());
        Assert.Equal(new[] { "A,B", "C,D" }, Of(game, P1).Offers.Select(x => x.Names).Order());
    }

    [Fact]
    public void Stick_Together_keeps_a_party_of_each_player_and_sacrifices_the_other_creatures()
    {
        var game = Start(new Do("Priest|Thief|Both"), new Do("Mage"));
        ObjectId[] mine = [Mine(game, name: "Priest", type: "Human Cleric"), Mine(game, name: "Priest2", type: "Cleric"), Mine(game, name: "Thief", type: "Rogue"), Mine(game, name: "Both", type: "Warrior Wizard"), Mine(game, name: "Ox"), Stone(game)];
        ObjectId[] theirs = [Foe(game, name: "Mage", type: "Wizard"), Foe(game, name: "Mage2", type: "Wizard"), Foe(game, name: "Elk")];
        As(game, "Stick Together", "{3}{W}{W}");
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Battlefield,Graveyard,Battlefield", "Battlefield,Graveyard,Graveyard"), (Zones(game, mine), Zones(game, theirs)));
        Assert.Equal(4, game.Log.OfType<Sacrificed>().Count());
    }

    [Fact]
    public void Single_Combat_leaves_each_player_one_creature_or_planeswalker_and_stops_such_spells_until_your_next_turn_ends()
    {
        var game = Start(new Do("Jace Beleren"), new Do("Foe"));
        ObjectId[] mine = [Mine(game), Walker(game, "Jace Beleren", 3), Stone(game)];
        ObjectId[] theirs = [Foe(game), Foe(game, name: "Other")];
        As(game, "Single Combat", "{3}{W}{W}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", "Battlefield,Graveyard"), (Zones(game, mine), Zones(game, theirs)));
        ObjectId[] held = [Held(game, Creature("Ox", cost: "{1}")), Held(game, "Jace Beleren"), Held(game, Thing("Axe", "{1}", "Artifact"))];
        var foes = Held(game, Creature("Elk", cost: "{1}"), P1);
        string Can() => string.Concat(held.Select(x => CanCast(game, x) ? 'y' : 'n'));
        Assert.Equal("nny", Can());
        Turn(game, P1);
        Assert.False(CanCast(game, foes, P1));
        Turn(game, P0);
        Assert.Equal("nny", Can());
        Turn(game, P1);
        Assert.True(CanCast(game, foes, P1));
        Turn(game, P0);
        Assert.Equal("yyy", Can());
    }

    [Theory]
    [InlineData(2, true, 18, 4)]
    [InlineData(2, false, 20, 2)]
    [InlineData(0, false, 20, 0)]
    [InlineData(9, false, 20, 4)]
    public void Choice_of_Damnations_costs_the_number_in_life_or_all_but_that_many_permanents(int number, bool life, int lives, int left)
    {
        var game = Start(new Do("P1", yes: life), new Do("Foe|Stone", number: number));
        Foe(game);
        Stone(game, P1);
        Lands(game, 2, "Plains", P1);
        Mine(game);
        As(game, "Choice of Damnations", "{5}{B}");
        Assert.Equal((lives, left, "Mine"), (Life(game, P1), game.State.Battlefield.Count(x => x.Controller == P1), Board(game)));
        if (left == 2) Assert.Equal(2, game.Log.OfType<Sacrificed>().Count(x => x.Player == P1));
    }

    [Theory]
    [InlineData("P1", "{W}{U}", 2)]
    [InlineData("P0", "{W}{U}", 1)]
    [InlineData("P1|P0", "{W}{W}{U}{U}", 3)]
    public void Officious_Interrogation_investigates_for_each_creature_of_the_target_players(string targets, string mana, int clues)
    {
        var game = Start(new Do(targets));
        Mine(game);
        Foe(game);
        Foe(game, name: "Other");
        Stone(game, P1);
        As(game, "Officious Interrogation", mana);
        Assert.Equal((clues, 0), (On(game, "Clue"), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sewers_of_Estark_makes_an_attacker_unblockable(bool cast)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Declare(game, mine);
        if (cast) As(game, "Sewers of Estark", "{2}{B}{B}");
        Assert.Equal(cast ? "" : "Foe", Blocks(game, (foe, mine)));
    }

    [Fact]
    public void Sewers_of_Estark_keeps_a_blocker_and_what_it_blocks_from_dealing_combat_damage()
    {
        var game = Start(new Do("Blocker"));
        var (one, two) = (Mine(game, 3, 3, "One"), Mine(game, 3, 3, "Two"));
        var (blocker, other) = (Foe(game, 3, 3, "Blocker"), Foe(game, 1, 9, "Other"));
        Declare(game, one, two);
        Blocks(game, (blocker, one), (other, two));
        As(game, "Sewers of Estark", "{2}{B}{B}");
        Hit(game, blocker, P0, 1, false);
        Strike(game);
        Assert.Equal(("0,0,1,3", "19:20"), (Hurt(game, one, blocker, two, other), Lives(game)));
    }

    [Fact]
    public void Sewers_of_Estark_does_nothing_for_a_creature_out_of_combat()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        As(game, "Sewers of Estark", "{2}{B}{B}");
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData("W", "20:17")]
    [InlineData("L", "20:20")]
    public void Invert_Polarity_takes_the_spell_and_may_turn_it_or_counters_it(string coin, string lives)
    {
        var game = Start(new Do("Lightning Bolt|P1"), new Do("P0"));
        var bolt = Held(game, "Lightning Bolt", P1);
        As(game, bolt, "{R}", by: P1, settle: false);
        Toss(game, coin);
        As(game, "Invert Polarity", "{U}{U}{R}");
        Assert.Equal((lives, Zone.Graveyard, coin == "L"), (Lives(game), In(game, bolt), game.Log.OfType<Countered>().Any()));
    }

    [Fact]
    public void Invert_Polarity_gives_you_a_creature_spell_and_you_may_leave_targets_alone()
    {
        var game = Start(new Do("Ox"));
        Turn(game, P1);
        var ox = Held(game, Creature("Ox"), P1);
        As(game, ox, "{1}{G}", by: P1, settle: false);
        Toss(game, "W");
        As(game, "Invert Polarity", "{U}{U}{R}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, ox), Whose(game, ox)));
    }

    [Theory]
    [InlineData("Foe", "Alien", 1)]
    [InlineData("Mine", "Old", 0)]
    public void Reincarnation_returns_a_creature_card_from_the_grave_of_the_dead_ones_owner_to_them(string target, string chosen, int whose)
    {
        var game = Start(new Do(target));
        Say(game, "put onto the battlefield", chosen);
        var (mine, foe) = (Mine(game), Foe(game));
        var (old, alien) = (Grave(game, Creature("Old")), Grave(game, Creature("Alien"), P1));
        Grave(game, Trick(), P1);
        As(game, "Reincarnation", "{1}{G}{G}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, old, alien));
        Dies(game, target == "Foe" ? foe : mine);
        var back = whose == 1 ? alien : old;
        Assert.Equal((Zone.Battlefield, whose, whose == 1 ? "Alien,Foe" : "Mine,Old"), (In(game, back), Whose(game, back).Value, Offer(game)));
    }

    [Fact]
    public void Reincarnation_waits_only_this_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        As(game, "Reincarnation", "{1}{G}{G}");
        Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData("Volcanic Hammer", 19)]
    [InlineData("Lava Burst", 18)]
    [InlineData("Lightning Bolt", 20)]
    public void Backdraft_deals_half_of_what_one_sorcery_of_this_turn_dealt_to_who_cast_it(string spell, int life)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Turn(game, P1);
        As(game, spell, spell == "Lava Burst" ? "{5}{R}" : spell == "Lightning Bolt" ? "{R}" : "{1}{R}", by: P1);
        var mine = Life(game);
        Assert.True(mine < 20);
        As(game, "Backdraft", "{1}{R}");
        Assert.Equal((mine, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Lava Burst", 18)]
    [InlineData("Lava Spike", 19)]
    public void Backdraft_counts_one_sorcery_and_not_all_of_them(string chosen, int life)
    {
        var game = Start(new Do(chosen + "|P1", says: chosen), new Do("P0"));
        Turn(game, P1);
        As(game, "Lava Spike", "{R}", by: P1);
        As(game, "Lava Burst", "{5}{R}", by: P1);
        As(game, "Backdraft", "{1}{R}");
        Assert.Equal((12, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "Ox", "Plains,Rune", "Ox", "Gone")]
    [InlineData(false, "Gone", "Ox,Plains,Rune", "Gone", "")]
    public void Binding_Negotiation_discards_a_nonland_card_or_buries_an_exiled_one(bool take, string pick, string hand, string grave, string exile)
    {
        var game = Start(new Do(pick));
        Held(game, Creature("Ox"), P1);
        Held(game, Trick(name: "Rune"), P1);
        Held(game, "Plains", P1);
        Put(game, Creature("Gone"), P1, Zone.Exile);
        Put(game, Creature("Own"), P0, Zone.Exile);
        if (!take) Say(game, "You may choose a nonland card", "no");
        As(game, "Binding Negotiation", "{1}{B}");
        Assert.Equal((hand, grave, exile, "Own"), (HandOf(game, P1), GraveOf(game, P1), ExileOf(game, P1), ExileOf(game)));
        if (take) Assert.Contains(Of(game).Offers, x => x.Names == "Ox,Rune");
    }

    [Theory]
    [InlineData(4, 1, "6/6", 6)]
    [InlineData(3, 0, "4/4", 4)]
    public void Ents_Fury_puts_a_counter_on_a_strong_creature_then_boosts_it_and_fights(int power, int counters, string size, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, power, power), Foe(game, 1, 9));
        As(game, "Ent's Fury", "{1}{G}");
        Assert.Equal((counters, size, damage, 1), (Counters(game, mine), PT(game, mine), Damage(game, foe), Damage(game, mine)));
        Turn(game, P1);
        Assert.Equal($"{power + counters}/{power + counters}", PT(game, mine));
    }

    [Theory]
    [InlineData(true, "20:10", 1)]
    [InlineData(false, "20:15", 0)]
    public void Explosion_of_Riches_burns_the_opponent_for_each_card_drawn(bool takes, string lives, int cards)
    {
        var game = Start(null, new Do(yes: takes));
        As(game, "Explosion of Riches", "{5}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal(("20:20", 1, cards), (Lives(game), Hand(game), Hand(game, P1)));
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("WLLWLLWW", "18:18", 8)]
    [InlineData("WW", "20:20", 2)]
    public void Mana_Clash_goes_on_until_both_coins_are_heads(string coins, string lives, int flips)
    {
        var game = Start(new Do("P1"));
        Toss(game, coins);
        As(game, "Mana Clash", "{R}");
        Assert.Equal((lives, flips), (Lives(game), game.Log.Count(x => x is MTGEngine.Core.ChoiceMade { Prompt: "flip" })));
    }

    [Theory]
    [InlineData(true, "One,Three,Two", "Covenant of Minds")]
    [InlineData(false, "Eight,Five,Four,Seven,Six", "Covenant of Minds,One,Three,Two")]
    public void Covenant_of_Minds_gives_the_three_cards_or_five_others(bool gives, string hand, string grave)
    {
        var game = Start(new Do("P1"), new Do(yes: gives));
        Deck(game, "One:1 Two:1 Three:1 Four:1 Five:1 Six:1 Seven:1 Eight:1");
        As(game, "Covenant of Minds", "{4}{U}");
        Assert.Equal((hand, grave, gives ? 0 : 5), (HandOf(game), GraveOf(game), game.Log.OfType<Drew>().Count(x => x.Player == P0)));
    }

    [Fact]
    public void Profane_Transfusion_swaps_life_totals_and_makes_a_Horror_of_the_difference()
    {
        var game = Start(new Do("P0|P1"));
        game.Emit(new LifeChanged(P0, -13, ""));
        As(game, "Profane Transfusion", "{6}{B}{B}{B}");
        Assert.Equal(("20:7", "13/13 Colorless Artifact Creature Horror", ""), (Lives(game), Made(game), Made(game, P1)));
    }

    [Fact]
    public void Profane_Transfusion_takes_the_difference_after_the_exchange()
    {
        var game = Start(new Do("P0|P1"));
        Enter(game, "Everlasting Torment");
        game.Emit(new LifeChanged(P0, -13, ""));
        As(game, "Profane Transfusion", "{6}{B}{B}{B}");
        Assert.Equal(("7:20", "13/13 Colorless Artifact Creature Horror"), (Lives(game), Made(game)));
    }

    [Theory]
    [InlineData("Foe", 5, 20)]
    [InlineData("P1", 0, 19)]
    public void Lava_Burst_cannot_be_prevented_from_burning_a_creature(string target, int hurt, int life)
    {
        var game = Start(new Do(target), new Do(target));
        var foe = Foe(game, 2, 9);
        As(game, "Mending Hands", "{W}", by: P1);
        As(game, "Lava Burst", "{5}{R}");
        Assert.Equal((hurt, life), (Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("Foe|Mine", "5,0", 20)]
    [InlineData("P1|Mine", "0,4", 19)]
    public void Lava_Burst_cannot_be_turned_from_a_creature(string targets, string hurt, int life)
    {
        var game = Start(new Do(targets.Split('|')[0]), new Do(targets));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 2, 9));
        As(game, "Captain's Maneuver", "{4}{R}{W}", by: P1);
        As(game, "Lava Burst", "{5}{R}");
        Assert.Equal((hurt, life), (Hurt(game, foe, mine), Life(game, P1)));
    }

    [Theory]
    [InlineData("Foe", "{4}", "4,0", "20:16")]
    [InlineData("Mine", "{3}", "0,3", "17:20")]
    public void Friendly_Fire_burns_the_creature_and_its_controller_for_the_card_revealed(string target, string cost, string hurt, string lives)
    {
        var game = Start(new Do(target));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 2, 9));
        Held(game, Creature("Card", cost: cost), target == "Foe" ? P1 : P0);
        As(game, "Friendly Fire", "{3}{R}");
        Assert.Equal((hurt, lives, 1), (Hurt(game, foe, mine), Lives(game), Hand(game) + Hand(game, P1)));
        Assert.Single(game.Log.OfType<Revealed>());
    }

    [Fact]
    public void Alpha_Brawl_has_the_target_hit_its_fellows_and_all_of_them_hit_back()
    {
        var game = Start(new Do("Foe"));
        var (foe, two, three, mine) = (Foe(game, 3, 9), Foe(game, 2, 3, "Two"), Foe(game, 1, 4, "Three"), Mine(game, 2, 9));
        As(game, "Alpha Brawl", "{6}{R}{R}");
        Assert.Equal((3, 3, 0, Zone.Graveyard, "Foe,Three,Two"), (Damage(game, foe), Damage(game, three), Damage(game, mine), In(game, two), Offer(game)));
    }

    [Fact]
    public void Structural_Assault_counts_every_artifact_put_into_a_graveyard_this_turn()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 2, 9), Foe(game, 2, 9)];
        Dies(game, Stone(game));
        Grave(game, Thing("Never", "{1}", "Artifact"));
        ObjectId[] stones = [Stone(game), Stone(game, P1), Put(game, "Darksteel Ingot", P1)];
        As(game, "Structural Assault", "{3}{R}{R}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "3,3"), (Zones(game, stones), Hurt(game, all)));
    }

    [Fact]
    public void Suppress_hides_a_hand_until_the_end_step_of_that_players_next_turn()
    {
        var game = Start(new Do("P1"));
        ObjectId[] held = [Held(game, Creature("Ox"), P1), Held(game, Trick(), P1)];
        Held(game, Creature("Mine"));
        As(game, "Suppress", "{2}{B}");
        Assert.Equal(("Exile,Exile", "Mine", "", true), (Zones(game, held), HandOf(game), HandOf(game, P1), held.All(x => game.State.Object(x).FaceDown)));
        Begin(game, Step.End);
        Assert.Equal("", HandOf(game, P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", HandOf(game, P1));
        Go(game, Step.End);
        Assert.Equal(("Hand,Hand", "Ox,Trick"), (Zones(game, held), HandOf(game, P1)));
    }

    [Fact]
    public void Suppress_cast_in_that_players_turn_waits_for_their_next_one()
    {
        var game = Start(new Do("P0"));
        Held(game, Creature("Ox"));
        As(game, "Suppress", "{2}{B}");
        Go(game, Step.End);
        Assert.Equal("", HandOf(game));
        Turn(game, P1, Step.End);
        Assert.Equal("", HandOf(game));
        Turn(game, P0, Step.Upkeep, Step.End);
        Assert.Equal("Ox", HandOf(game));
    }

    [Theory]
    [InlineData("{W}{G}", "Blue,Land")]
    [InlineData("{2}", "Blue,Gold,Green,Land,White")]
    public void Mind_Extraction_discards_every_card_of_each_color_of_the_creature_sacrificed(string cost, string left)
    {
        var game = Start(new Do("P1|Mine"));
        var it = Held(game, "Mind Extraction");
        Assert.False(For(game, it, "{2}{B}"));
        var mine = Mine(game, cost: cost);
        foreach (var (name, mana) in new[] { ("White", "{W}"), ("Green", "{1}{G}"), ("Gold", "{U}{W}"), ("Blue", "{U}"), ("Land", "") })
            Held(game, name == "Land" ? Thing("Land", "", "Land") : Creature(name, cost: mana), P1);
        As(game, it, "{2}{B}", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Settle(game);
        Assert.Equal(left, HandOf(game, P1));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Count == 5);
    }

    [Fact]
    public void Imaginary_Threats_makes_their_creatures_attack_and_not_untap()
    {
        var game = Start(new Do("P1"));
        var (foe, idle, mine) = (Foe(game), Foe(game, name: "Idle"), Mine(game));
        Turn(game, P1, Step.Upkeep);
        As(game, "Imaginary Threats", "{2}{U}{U}");
        Tire(game, idle, mine);
        Assert.Equal("Foe", Declare(game));
        Turn(game, P0, Step.Untap);
        Assert.Equal("TTU", Turned(game, foe, idle, mine));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TT", Turned(game, foe, idle));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("UU", Turned(game, foe, idle));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Imaginary_Threats_leaves_no_choice_about_attacking_this_turn_and_cycles(bool cast)
    {
        var game = Start(new Do("P1"));
        Foe(game);
        Turn(game, P1, Step.Upkeep);
        var it = Held(game, "Imaginary Threats");
        if (cast) As(game, it, "{2}{U}{U}");
        else
        {
            Pay(game, it, "{2}");
            Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        }
        Go(game, Step.BeginCombat);
        Go(game, Step.DeclareAttackers);
        Assert.Equal(cast ? "Foe" : "", Attacking(game));
    }

    [Fact]
    public void Ecstatic_Beauty_lets_you_play_three_cards_this_turn_and_gives_suspend_cards_time()
    {
        var game = Start(new Do("P1"));
        var deck = Deck(game, "Ox:2 Forest Axe:1:Artifact");
        game.MoveToZone(deck[2], Zone.Hand);
        var rift = Top(game, "Rift Bolt");
        As(game, "Ecstatic Beauty", "{2}{R}");
        ObjectId[] all = [rift, deck[0], deck[1]];
        Assert.Equal(("Exile,Exile,Exile", "4,0,0"), (Zones(game, all), string.Join(",", all.Select(x => Counters(game, x, "time")))));
        Assert.True(Playable(game, rift, "{2}{R}") && Playable(game, deck[0], "{1}{G}") | Playable(game, deck[0], "{2}") && Playable(game, deck[1]));
        Land(game, deck[1]);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(4, Counters(game, rift, "time"));
        for (var left = 3; left >= 0; left--)
        {
            Turn(game, P0, Step.Upkeep);
            if (left > 0) Assert.Equal(left, Counters(game, rift, "time"));
            Assert.False(Playable(game, deck[0], "{2}"));
        }
        Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, rift)));
    }

    [Fact]
    public void Ecstatic_Beauty_is_suspended_for_red_with_four_counters()
    {
        var game = Start();
        var it = Way(game, "Ecstatic Beauty", "{R}", "suspend");
        Assert.Equal((Zone.Exile, 4), (In(game, it), Counters(game, it, "time")));
        for (var i = 0; i < 4; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), game.P0().Exile.Count));
    }

    [Fact]
    public void Dimensional_Breach_exiles_all_and_each_player_returns_one_card_an_upkeep()
    {
        var game = Start(new Do("Stone|Mine"), new Do("Plains|Foe"));
        ObjectId[] mine = [Mine(game), Stone(game), Put(game, "Forest")];
        ObjectId[] theirs = [Foe(game), Put(game, "Plains", P1)];
        Token(game);
        Put(game, Creature("Gone"), P0, Zone.Exile);
        As(game, "Dimensional Breach", "{5}{W}{W}");
        Assert.Empty(game.State.Battlefield);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("", "Plains"), (Board(game), Board(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Stone", "Plains"), (Board(game), Board(game, P1)));
        for (var i = 0; i < 2; i++)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Forest,Mine,Stone", "Foe,Plains", "Gone"), (Board(game), Board(game, P1), ExileOf(game)));
    }

    [Fact]
    public void Swallow_Whole_exiles_a_tapped_creature_and_strengthens_the_one_tapped_for_it()
    {
        var game = Start(new Do("Foe|Helper"));
        var (foe, fresh, helper, mine) = (Foe(game), Foe(game, name: "Fresh"), Mine(game, name: "Helper"), Mine(game));
        var it = Held(game, "Swallow Whole");
        Tire(game, foe, helper, mine);
        Assert.False(For(game, it, "{W}"));
        game.Emit(new Untapped(helper));
        Assert.True(For(game, it, "{W}"));
        As(game, it, "{W}");
        Assert.Equal((Zone.Exile, 1, 0, 0, true), (In(game, foe), Counters(game, helper), Counters(game, mine), Counters(game, fresh), Tapped(game, helper)));
    }

    [Fact]
    public void Doomsday_keeps_five_cards_of_library_and_graveyard_and_half_your_life()
    {
        var game = Start(new Do("A|B|C|D|E"));
        game.Emit(new LifeChanged(P0, -3, ""));
        Only(game, "A:1 Ox:1 B:1 Elk:1 C:1");
        foreach (var name in new[] { "D", "E", "Old" }) Grave(game, Trick(name: name));
        Of(game).Order = ["E", "A", "D", "C", "B"];
        As(game, "Doomsday", "{B}{B}{B}");
        Assert.Equal((5, "E,A,D,C,B", "Elk,Old,Ox", 8, "Doomsday"), (Library(game), TopOf(game, 5), ExileOf(game), Life(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("death", "death", 2, 0)]
    [InlineData("death", "taxes", 1, 1)]
    [InlineData("taxes", "taxes", 0, 2)]
    public void Capital_Punishment_takes_a_creature_for_each_death_and_a_card_for_each_taxes(string mine, string theirs, int dead, int lost)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Mine(game);
        foreach (var name in new[] { "A", "B", "C" })
        {
            Foe(game, name: name);
            Held(game, Creature(name), P1);
        }
        Held(game, Trick());
        As(game, "Capital Punishment", "{4}{B}{B}");
        Assert.Equal((3 - dead, 3 - lost, 1, "Mine"), (game.State.Battlefield.Count(x => x.Controller == P1), Hand(game, P1), Hand(game), Board(game)));
        Assert.Equal(P0, game.Log.OfType<VotesCast>().Single().Votes[0].Voter);
    }

    [Fact]
    public void Twist_Allegiance_swaps_all_creatures_untapped_and_hasty_until_end_of_turn()
    {
        var game = Start(new Do("P1"));
        ObjectId[] all = [Mine(game), Mine(game, name: "Two"), Foe(game), Foe(game, name: "Three")];
        var stone = Stone(game);
        Tire(game, [.. all, stone]);
        As(game, "Twist Allegiance", "{6}{R}");
        Assert.Equal(("Foe,Stone,Three", "Mine,Two", "UUUUT"), (Board(game), Board(game, P1), Turned(game, [.. all, stone])));
        Assert.All(all, x => Assert.True(Has(game, x, "Haste")));
        Turn(game, P1);
        Assert.Equal(("Mine,Stone,Two", "Foe,Three"), (Board(game), Board(game, P1)));
        Assert.All(all, x => Assert.False(Has(game, x, "Haste")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ray_of_Command_borrows_a_creature_and_taps_it_as_it_is_lost(bool early)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Tire(game, foe);
        As(game, "Ray of Command", "{3}{U}");
        Assert.Equal((P0, false, true), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        if (early) As(game, "Ray of Command", "{3}{U}", by: P1);
        else Turn(game, P1);
        Assert.Equal(P1, Whose(game, foe));
        Assert.Equal((true, early), (Tapped(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData("P1|Foe|Plains", "20:22", 1)]
    [InlineData("P0|Forest", "22:20", 0)]
    public void Restorative_Technique_gives_life_and_a_tapped_land_and_a_counter(string targets, string lives, int counters)
    {
        var game = Start(new Do(targets, few: true));
        var foe = Foe(game);
        As(game, "Restorative Technique", "{2}{G}");
        var land = game.State.Battlefield.Single(x => x.Card.Types.Contains("Land"));
        Assert.Equal((lives, counters, targets[1] == '1' ? P1 : P0, true, true), (Lives(game), Counters(game, foe), land.Controller, land.Tapped, Shuffled(game, land.Controller)));
    }

    [Theory]
    [InlineData("P1|Ghost|Spook", "26:14", "Ox")]
    [InlineData("P1", "22:18", "Ghost,Ox,Spook")]
    public void Devouring_Greed_drains_two_and_two_more_for_each_Spirit(string wants, string lives, string left)
    {
        var game = Start(new Do(wants, few: true));
        Mine(game, name: "Ghost", type: "Spirit");
        Mine(game, name: "Spook", type: "Spirit");
        Mine(game, name: "Ox");
        As(game, "Devouring Greed", "{2}{B}{B}", settle: false);
        Assert.Equal((left, "20:20"), (Board(game), Lives(game)));
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("{4}", 0, true, 0, 0)]
    [InlineData("{5}", 0, true, 1, 4)]
    [InlineData("{5}", 2, true, 0, 1)]
    [InlineData("{1}", 0, false, 1, 4)]
    public void Confiscation_Coup_gives_four_energy_and_takes_the_permanent_for_its_mana_value(string cost, int had, bool yes, int whose, int left)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, cost: cost);
        game.Emit(new EnergyChanged(P0, had));
        As(game, "Confiscation Coup", "{3}{U}{U}");
        Assert.Equal((whose, left), (Whose(game, foe).Value, Energy(game)));
        Turn(game, P1);
        Assert.Equal(whose, Whose(game, foe).Value);
    }

    [Theory]
    [InlineData("{1}{U}{B}", "Ox,Plains")]
    [InlineData("{2}{U}{B}", "Elk,Ox,Plains,Rune,Wastes")]
    public void Mind_Grind_grinds_until_X_lands(string mana, string grave)
    {
        var game = Start();
        Deck(game, "Ox:1 Plains Elk:1 Rune:1:Instant Wastes Next:1", P1);
        var it = Held(game, "Mind Grind");
        Assert.False(For(game, it, "{U}{B}"));
        As(game, it, mana);
        Assert.Equal((grave, "Mind Grind"), (GraveOf(game, P1), GraveOf(game)));
    }

    [Theory]
    [InlineData("One|Two|Three", "5/5 4/4 3/3", "yyy")]
    [InlineData("One", "5/5 2/2 2/2", "ynn")]
    public void Arm_the_Cathars_gives_three_two_and_one_and_vigilance(string targets, string sizes, string vigilant)
    {
        var game = Start(new Do(targets, few: true));
        ObjectId[] all = [Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game, name: "Three")];
        if (targets == "One") Of(game).Says = (state, asked) => asked is ChooseTargets { Min: 0 } ? DecisionResponse.Of(Array.Empty<TargetRef>()) : null;
        As(game, "Arm the Cathars", "{1}{W}{W}");
        Assert.Equal((sizes, vigilant), (PTs(game, all), string.Concat(all.Select(x => Has(game, x, "Vigilance") ? 'y' : 'n'))));
        Turn(game, P1);
        Assert.Equal(("2/2 2/2 2/2", false), (PTs(game, all), all.Any(x => Has(game, x, "Vigilance"))));
    }

    [Theory]
    [InlineData(2, 17, 0)]
    [InlineData(3, 20, 4)]
    public void Repulsive_Mutation_grows_your_creature_then_taxes_a_spell_by_your_greatest_power(int power, int life, int left)
    {
        var game = Start(new Do("Mine|Lightning Bolt"), new Do("P0"));
        var mine = Mine(game, power, 5);
        Mine(game, 1, 1, "Small");
        Foe(game, 9, 9);
        As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        As(game, "Repulsive Mutation", "{2}{G}{U}", settle: false);
        Pool(game, "{4}", P1);
        Settle(game);
        Assert.Equal((2, life, left), (Counters(game, mine), Life(game), game.State.Player(P1).Pool.Total));
    }

    [Fact]
    public void Repulsive_Mutation_needs_no_spell_to_aim_at()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        As(game, "Repulsive Mutation", "{3}{G}{U}");
        Assert.Equal("5/5", PT(game, mine));
    }

    [Fact]
    public void Fireminds_Foresight_finds_instants_of_three_two_and_one()
    {
        var game = Start();
        Only(game, "Three:3:Instant Ox:3 Two:2:Instant Sorc:1:Sorcery Uno:1:Instant Four:4:Instant Dos:2:Instant");
        Of(game).Says = (state, asked) => asked is ChooseTargets x && x.Candidates.FirstOrDefault(c => Name(state, c) == "Dos") is { IsObject: true } dos ? DecisionResponse.Of([dos]) : null;
        As(game, "Firemind's Foresight", "{5}{U}{R}");
        Assert.Equal(("Dos,Three,Uno", true, 3), (HandOf(game), Shuffled(game), game.Log.OfType<Revealed>().Where(x => x.To is null).SelectMany(x => x.Objects).Distinct().Count()));
    }

    [Theory]
    [InlineData(1, 1, true, "{3}")]
    [InlineData(1, 1, false, "")]
    [InlineData(1, 3, false, "{2}")]
    [InlineData(0, 0, true, "")]
    public void Aether_Spike_taxes_a_spell_by_the_energy_paid(int had, int paid, bool resolves, string mana)
    {
        var game = Start(new Do("Ox", number: paid));
        Turn(game, P1);
        game.Emit(new EnergyChanged(P0, had));
        var ox = Held(game, Creature("Ox"), P1);
        As(game, ox, "{1}{G}", by: P1, settle: false);
        As(game, "Aether Spike", "{1}{U}", settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((resolves ? Zone.Battlefield : Zone.Graveyard, had + 2 - paid), (In(game, ox), Energy(game)));
    }

    [Theory]
    [InlineData("{2}", true, 3, "UU")]
    [InlineData("", true, 3, "TT")]
    [InlineData("{1}", true, 3, "TU")]
    [InlineData("{2}", false, 2, "UU")]
    public void Waterbending_Lesson_draws_three_and_discards_unless_you_waterbend(string mana, bool yes, int cards, string turned)
    {
        var game = Start(new Do(yes: yes));
        ObjectId[] helpers = [Mine(game), Stone(game)];
        As(game, "Waterbending Lesson", "{3}{U}", settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((cards, turned.Count(x => x == 'T')), (Hand(game), Turned(game, helpers).Count(x => x == 'T')));
    }

    [Fact]
    public void Waterbending_Lesson_makes_you_discard_without_the_means()
    {
        var game = Start();
        Mine(game);
        As(game, "Waterbending Lesson", "{3}{U}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(true, "5,5", "Ox,Rune")]
    [InlineData(false, "0,0", "")]
    public void Ill_Timed_Explosion_draws_two_and_may_trade_two_for_damage_by_the_dearer(bool yes, string hurt, string lost)
    {
        var game = Start(new Do("Ox|Rune", yes: yes));
        ObjectId[] all = [Mine(game, 2, 9), Foe(game, 2, 9)];
        Deck(game, "Ox:5 Big:7");
        Held(game, Trick("{2}", name: "Rune"));
        As(game, "Ill-Timed Explosion", "{2}{U}{R}");
        Assert.Equal((hurt, yes ? "Big" : "Big,Ox,Rune"), (Hurt(game, all), HandOf(game)));
        Assert.Equal(string.Join(",", lost.Split(',', StringSplitOptions.RemoveEmptyEntries).Append("Ill-Timed Explosion").Order()), GraveOf(game));
    }

    [Fact]
    public void Ill_Timed_Explosion_gives_nothing_for_a_single_card()
    {
        var game = Start();
        var foe = Foe(game, 2, 9);
        Only(game, "Ox:5");
        As(game, "Ill-Timed Explosion", "{2}{U}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal(0, Damage(game, foe));
        Assert.Empty(game.State.Stack);
    }

    [Fact]
    public void Felix_Five_Boots_makes_combat_damage_triggers_of_your_permanents_trigger_twice()
    {
        var game = Start();
        var it = Play(game, "Felix Five-Boots", "{2}{B}{G}{U}");
        Assert.Equal("Menace", All(game, it, "Menace"));
        var (thief, mine) = (Put(game, "Scroll Thief"), Mine(game));
        Put(game, "Coastal Piracy");
        Hit(game, thief, P1, 1);
        Assert.Equal(4, Hand(game));
        Hit(game, mine, P1, 1);
        Assert.Equal(6, Hand(game));
        Hit(game, thief, P1, 1, false);
        Assert.Equal(6, Hand(game));
    }

    [Fact]
    public void Felix_Five_Boots_doubles_nothing_of_an_opponent_nor_of_what_follows_the_damage()
    {
        var game = Start();
        Put(game, "Felix Five-Boots");
        var (theirs, mate) = (Put(game, "Scroll Thief", P1), Put(game, "Ajani's Pridemate"));
        var mine = Mine(game, keywords: "Lifelink");
        Hit(game, theirs, P0, 1);
        Assert.Equal(1, Hand(game, P1));
        Hit(game, mine, P1, 1);
        Assert.Equal((1, 20), (Counters(game, mate), Life(game)));
    }

    [Theory]
    [InlineData("{2}", true)]
    [InlineData("{1}", false)]
    public void Felix_Five_Boots_has_ward_2(string mana, bool dies)
    {
        var game = Start(null, new Do("Felix Five-Boots"));
        var it = Put(game, "Felix Five-Boots");
        As(game, "Murder", "{1}{B}{B}", by: P1, settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Dr_Beverly_Crusher_makes_your_life_gain_triggers_trigger_twice()
    {
        var game = Start(new Do("P0", says: "gains 3"), new Do("P1", says: "gains 3"));
        var it = Play(game, "Dr. Beverly Crusher", "{2}{W}");
        var (mate, theirs) = (Put(game, "Ajani's Pridemate"), Put(game, "Ajani's Pridemate", P1));
        As(game, "Healing Salve", "{W}");
        Assert.Equal((23, 2, 2, 0), (Life(game), Counters(game, it), Counters(game, mate), Counters(game, theirs)));
        As(game, "Healing Salve", "{W}", by: P1);
        Assert.Equal((23, 2, 2, 1), (Life(game, P1), Counters(game, it), Counters(game, mate), Counters(game, theirs)));
    }

    [Fact]
    public void Swift_Reconfiguration_makes_a_creature_a_Vehicle_with_crew_5_and_nothing_else()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Crew"));
        var foe = Foe(game, 3, 4, keywords: "Flying");
        Turn(game, P1);
        As(game, "Swift Reconfiguration", "{W}");
        Turn(game, P0);
        Assert.Equal(("Green Artifact Vehicle", true), (Looks(game, foe), Has(game, foe, "Flying")));
        Turn(game, P1);
        var weak = Foe(game, 4, 4, "Crew");
        Assert.DoesNotContain(Abilities(game, foe, P1), x => x.Text.Contains("crew", StringComparison.OrdinalIgnoreCase));
        game.Emit(new CountersChanged(weak, "+1/+1", 1));
        Use(game, foe, "crew", P1);
        Assert.Equal(("3/4 Green Artifact Creature Vehicle", true), (Looks(game, foe), Tapped(game, weak)));
        Turn(game, P0);
        Assert.Equal("Green Artifact Vehicle", Looks(game, foe));
    }

    [Fact]
    public void Swift_Reconfiguration_takes_a_creature_out_of_combat()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 4);
        Turn(game, P1);
        Declare(game, foe);
        As(game, "Swift Reconfiguration", "{W}");
        Go(game, Step.CombatDamage);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Natural_Emergence_returns_a_red_or_green_enchantment_and_makes_your_lands_first_striking_creatures()
    {
        var game = Start(new Do("Ivy"));
        var (ivy, blue, land, theirs) = (Charm(game, name: "Ivy", cost: "{G}"), Charm(game, name: "Blue", cost: "{U}"), Put(game, "Forest"), Put(game, "Plains", P1));
        Charm(game, P1, "Alien", "{R}");
        Tire(game, land);
        var it = Play(game, "Natural Emergence", "{2}{R}{G}");
        Assert.Equal(("Hand,Battlefield,Battlefield", "Ivy,Natural Emergence"), (Zones(game, ivy, blue, it), Offer(game)));
        Assert.Equal(("2/2 Colorless Creature Land Forest", true, "Colorless Land Plains"), (Looks(game, land), Has(game, land, "FirstStrike"), Looks(game, theirs)));
        Assert.Equal("G", TapsFor(game, land));
    }

    [Fact]
    public void Natural_Emergence_alone_returns_itself()
    {
        var game = Start();
        var it = Play(game, "Natural Emergence", "{2}{R}{G}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void One_with_the_Stars_leaves_an_enchantment_with_its_abilities()
    {
        var game = Start(new Do("Elvish Mystic"));
        var elf = Put(game, "Elvish Mystic");
        Charm(game, P1);
        Tire(game, elf);
        var it = Play(game, "One with the Stars", "{3}{U}");
        Assert.Equal(("Green Enchantment", "G", "Charm,Elvish Mystic"), (Looks(game, elf), TapsFor(game, elf), Offer(game)));
        game.Emit(new Untapped(elf));
        Assert.Equal("", Declare(game, elf));
        Dies(game, it);
        Assert.Equal("1/1 Green Creature Druid Elf", Looks(game, elf));
    }

    [Theory]
    [InlineData("Vigilance", 15)]
    [InlineData("", 18)]
    public void Solid_Footing_has_a_vigilant_creature_deal_damage_by_its_toughness(string keyword, int life)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 1, 4, keywords: keyword);
        Begin(game, Step.BeginCombat);
        As(game, "Solid Footing", "{W}");
        Assert.Equal("2/5", PT(game, mine));
        Fight(game, [mine]);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Tomik_guards_lands_and_land_cards_in_graveyards_from_spells_of_your_opponents()
    {
        var game = Start(new Do("Plains|Forest"), new Do("Forest|Plains"));
        var it = Play(game, "Tomik, Distinguished Advokist", "{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Put(game, "Forest");
        Put(game, "Plains", P1);
        Grave(game, "Plains", P1);
        Turn(game, P1);
        var (rain, growth) = (Held(game, "Stone Rain", P1), Held(game, "Regrowth", P1));
        Assert.Equal((false, false), (For(game, rain, "{2}{R}", by: P1), For(game, growth, "{1}{G}", by: P1)));
        Grave(game, Creature("Ox"), P1);
        Assert.True(For(game, growth, "{1}{G}", by: P1));
        Turn(game, P0);
        Assert.True(For(game, Held(game, "Stone Rain"), "{2}{R}"));
        Dies(game, it);
        Turn(game, P1);
        Assert.True(For(game, rain, "{2}{R}", by: P1));
    }

    [Fact]
    public void Tomik_keeps_opponents_from_playing_lands_out_of_graveyards()
    {
        var game = Start();
        var it = Put(game, "Tomik, Distinguished Advokist");
        Put(game, "Crucible of Worlds");
        Put(game, "Crucible of Worlds", P1);
        var (mine, theirs, held) = (Grave(game, "Forest"), Grave(game, "Plains", P1), Held(game, "Plains", P1));
        Assert.True(Playable(game, mine));
        Turn(game, P1);
        Assert.Equal((false, true), (Playable(game, theirs, by: P1), Playable(game, held, by: P1)));
        Dies(game, it);
        Assert.True(Playable(game, theirs, by: P1));
    }

    [Fact]
    public void Blightbeetle_stops_counters_on_the_creatures_of_opponents()
    {
        var game = Start(null, new Do("Foe|Mine"));
        var it = Play(game, "Blightbeetle", "{1}{B}");
        var (foe, mine) = (Foe(game), Mine(game));
        Turn(game, P1);
        As(game, "Predictive Preparations", "{1}{W}", by: P1);
        Assert.Equal((0, 1), (Counters(game, foe), Counters(game, mine)));
        Assert.Equal("1/1", PT(game, As(game, "Triskelion", "{6}", by: P1)));
        var growth = Held(game, "Giant Growth", P1);
        As(game, growth, "{G}", by: P1);
        Assert.DoesNotContain("Blightbeetle", Offer(game, who: P1));
        Dies(game, it);
        Turn(game, P1);
        As(game, "Predictive Preparations", "{1}{W}", by: P1);
        Assert.Equal(1, Counters(game, foe));
    }

    [Theory]
    [InlineData("Creature")]
    [InlineData("Artifact")]
    [InlineData("Enchantment")]
    [InlineData("Land")]
    public void Ward_of_Bones_stops_who_has_more_of_a_type_from_playing_another(string type)
    {
        var game = Start();
        Play(game, "Ward of Bones", "{6}");
        string[] types = ["Creature", "Artifact", "Enchantment", "Land"];
        var held = types.ToDictionary(x => x, x => Held(game, x == "Land" ? Named("Plains") : Thing(x, "{1}", x), P1));
        Turn(game, P1);
        string Can() => string.Join(",", types.Where(x => Playable(game, held[x], "{1}", P1)));
        Assert.Equal("Creature,Artifact,Enchantment,Land", Can());
        for (var i = 0; i < (type == "Artifact" ? 2 : 1); i++) Put(game, Thing("More" + i, "{1}", type), P1);
        Assert.Equal(string.Join(",", types.Where(x => x != type)), Can());
        Put(game, Thing("Mine", "{1}", type), P0);
        Assert.Equal("Creature,Artifact,Enchantment,Land", Can());
        Turn(game, P0);
        Put(game, Thing("Mine2", "{1}", type), P0);
        Assert.True(Playable(game, Held(game, Thing("Own", "{1}", "Creature")), "{1}"));
    }

    [Theory]
    [InlineData("Plains", "Plains", true)]
    [InlineData("", "", false)]
    public void Averna_puts_a_land_from_among_the_cards_cascaded_onto_the_battlefield_tapped(string wanted, string lands, bool cast)
    {
        var game = Start(new Do(wanted));
        Play(game, "Averna, the Chaos Bloom", "{G}{U}{R}");
        var deck = Deck(game, "Forest Plains Big:6 Ox:2 Next:1");
        if (!cast) Say(game, "Put a land card", "");
        Of(game).Says = (_, asked) => asked is YesNo { Prompt: var prompt } && prompt.Contains("Ox") ? new DecisionResponse(Yes: cast) : null;
        As(game, "Bloodbraid Elf", "{2}{R}{G}");
        Assert.Equal((lands, 0), (string.Join(",", game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).Select(x => x.Card.Name)), game.P0().LandsPlayedThisTurn));
        Assert.Equal((cast ? Zone.Battlefield : Zone.Library, Zone.Library, Zone.Library), (In(game, deck[3]), In(game, deck[2]), In(game, deck[0])));
        if (cast) Assert.True(Tapped(game, deck[1]));
    }

    [Fact]
    public void Kopala_makes_spells_and_abilities_of_opponents_that_target_your_Merfolk_cost_two_more()
    {
        var game = Start(null, new Do("Kopala, Warden of Waves|P0"));
        var it = Play(game, "Kopala, Warden of Waves", "{1}{U}{U}");
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        As(game, "Lightning Bolt", "{R}", by: P1);
        Pool(game, "", P1);
        game.Take(Abilities(game, pinger, P1).First(), P1);
        Settle(game);
        Assert.Equal((0, Zone.Battlefield), (Damage(game, it), In(game, it)));
        game.Emit(new Untapped(pinger));
        Pool(game, "{2}", P1);
        game.Take(Abilities(game, pinger, P1).First(), P1);
        Settle(game);
        Assert.Equal((1, 0), (Damage(game, it), game.State.Player(P1).Pool.Total));
        As(game, "Shock", "{2}{R}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("", "{2}{U}")]
    [InlineData("Spirit", "{1}{U}")]
    [InlineData("Enchantment", "{1}{U}")]
    [InlineData("Spirit,Enchantment", "{U}")]
    [InlineData("Both", "{U}")]
    public void Geistlight_Snare_costs_less_for_a_Spirit_and_for_an_enchantment(string board, string mana)
    {
        var game = Start(new Do("Ox"));
        foreach (var what in board.Split(','))
            if (what == "Spirit") Mine(game, type: "Spirit");
            else if (what == "Enchantment") Charm(game);
            else if (what == "Both") Put(game, Body("Both", type: "Spirit") with { Types = ["Enchantment", "Creature"] }, P0);
        Foe(game, type: "Spirit");
        Charm(game, P1);
        Turn(game, P1);
        var ox = Held(game, Creature("Ox"), P1);
        As(game, ox, "{1}{G}", by: P1, settle: false);
        Play(game, "Geistlight Snare", mana, false);
        Pool(game, board == "Both" ? "{3}" : "{2}", P1);
        Settle(game);
        Assert.Equal(board == "Both" ? Zone.Battlefield : Zone.Graveyard, In(game, ox));
    }

    [Theory]
    [InlineData(4, 8, "{1}{U}{U}{U}")]
    [InlineData(4, 7, "{4}{U}{U}{U}")]
    [InlineData(2, 8, "{U}{U}{U}")]
    public void Lullmages_Domination_takes_a_creature_of_mana_value_X_for_three_less_from_a_full_graveyard(int value, int buried, string mana)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: $"{{{value}}}");
        for (var i = 0; i < buried; i++) Grave(game, Trick(), P1);
        var it = Held(game, "Lullmage's Domination");
        As(game, it, mana);
        Assert.Equal((P0, "Foe"), (Whose(game, foe), Offer(game)));
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, foe));
    }

    [Theory]
    [InlineData(7, "{1}{U}{U}{U}")]
    [InlineData(8, "{U}{U}{U}")]
    public void Lullmages_Domination_takes_nothing_dearer_than_it_was_paid_for(int buried, string mana)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{4}");
        for (var i = 0; i < buried; i++) Grave(game, Trick(), P1);
        var it = Held(game, "Lullmage's Domination");
        if (For(game, it, mana)) As(game, it, mana);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Theory]
    [InlineData("Adarkar Wastes,Wastes,Plains", "{1}{R}{R}", "Adarkar Wastes")]
    [InlineData("Plains", "{3}{R}{R}", "")]
    [InlineData("Wastes,Wastes,Wastes,Wastes", "{R}{R}", "")]
    public void Obsidian_Charmaw_costs_less_for_their_lands_that_make_colorless_and_destroys_a_nonbasic_one(string lands, string mana, string lost)
    {
        var game = Start();
        foreach (var land in lands.Split(',')) Put(game, land, P1);
        Tire(game, game.State.Battlefield.Select(x => x.Id).ToArray());
        Tire(game, Put(game, "Wastes"), Put(game, "Adarkar Wastes"));
        var it = Play(game, "Obsidian Charmaw", mana);
        Assert.Equal(("Flying", lost), (All(game, it, "Flying"), GraveOf(game, P1)));
    }

    [Fact]
    public void Cemetery_Prowler_exiles_a_card_as_it_enters_or_attacks_and_makes_spells_of_its_types_cheaper()
    {
        var game = Start(new Do("Golem|Ox|Rune"));
        Grave(game, Golem(), P1);
        var it = Play(game, "Cemetery Prowler", "{1}{G}{G}");
        Assert.Equal((Zone.Exile, "Vigilance"), (game.State.All.Single(x => x.Card.Name == "Golem").Zone, All(game, it, "Vigilance")));
        ObjectId[] held = [Held(game, Golem("G", cost: "{4}")), Held(game, Creature("C", cost: "{4}")), Held(game, Thing("A", "{4}", "Artifact")), Held(game, Thing("I", "{4}", "Instant"))];
        string Costs() => string.Join(",", held.Select(x => Enumerable.Range(0, 5).First(n => For(game, x, $"{{{n}}}"))));
        Assert.Equal("2,3,3,4", Costs());
        Assert.False(For(game, Held(game, Golem("T", cost: "{4}") with { Keywords = ["Flash"] }, P1), "{3}", by: P1));
        Grave(game, Creature("Ox"));
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal(("2,3,3,4", ""), (Costs(), GraveOf(game)));
        Grave(game, Trick(type: "Instant", name: "Rune"));
        Declare(game, it);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal("2,3,3,3", Costs());
    }

    [Theory]
    [InlineData("{2}{B}")]
    [InlineData("{2}{R}")]
    public void Everlasting_Torment_stops_life_gain_and_prevention_and_withers_all_damage(string mana)
    {
        var game = Start(new Do("Foe|P0", says: "gains 3"), new Do("Foe"));
        As(game, "Everlasting Torment", mana);
        var (foe, mine) = (Foe(game, 3, 9), Mine(game, 2, 9));
        As(game, "Mending Hands", "{W}", by: P1);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal((3, 0, "0/6"), (Counters(game, foe, "-1/-1"), Damage(game, foe), PT(game, foe)));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(5, Counters(game, foe, "-1/-1"));
        Hit(game, mine, P1, 2);
        Assert.Equal((18, 0), (Life(game, P1), game.State.Player(P1).Poison));
        Hit(game, foe, P0, 2);
        Say(game, "target", "P0");
        As(game, "Healing Salve", "{W}");
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Defensive_Formation_lets_you_assign_the_damage_of_creatures_attacking_you()
    {
        var game = Start();
        Play(game, "Defensive Formation", "{W}");
        ObjectId[] mine = [Mine(game, 1, 4, "One"), Mine(game, 1, 4, "Two")];
        var foe = Foe(game, 5, 9);
        Turn(game, P1);
        Say(game, "Assign", "2");
        Declare(game, foe);
        Blocks(game, (mine[0], foe), (mine[1], foe));
        Strike(game);
        Assert.Equal(("2,3", "Battlefield,Battlefield"), (Hurt(game, mine), Zones(game, mine)));
    }

    [Fact]
    public void Defensive_Formation_has_no_say_in_what_your_own_attackers_do()
    {
        var game = Start();
        Put(game, "Defensive Formation");
        var it = Mine(game, 5, 9);
        ObjectId[] foes = [Foe(game, 1, 4, "One"), Foe(game, 1, 4, "Two")];
        Declare(game, it);
        Blocks(game, (foes[0], it), (foes[1], it));
        Strike(game);
        Assert.Equal((1, 0), (Of(game).Asked.OfType<DivideDamage>().Count(), Times(game, "Assign") + Times(game, "Assign", P1)));
    }

    [Fact]
    public void Alirios_enters_tapped_with_a_Reflection_and_untaps_only_without_one()
    {
        var game = Start();
        var it = Play(game, "Alirios, Enraptured", "{2}{U}");
        Assert.Equal((true, "3/2 Blue Creature Reflection"), (Tapped(game, it), Made(game)));
        var reflection = Tokens(game)[0].Id;
        Tire(game, reflection);
        Turn(game, P0, Step.Untap);
        Assert.Equal("TU", Turned(game, it, reflection));
        Dies(game, reflection);
        Foe(game, type: "Reflection");
        Turn(game, P0, Step.Untap);
        Assert.Equal("U", Turned(game, it));
    }

    [Fact]
    public void Winters_Rest_taps_a_creature_and_keeps_it_so_while_you_have_another_snow_permanent()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Winter's Rest", "{1}{U}");
        Assert.True(Tapped(game, foe));
        Put(game, "Snow-Covered Island", P1);
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
        Tire(game, foe);
        Put(game, "Snow-Covered Island");
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
    }

    [Fact]
    public void Master_Biomancer_has_your_other_creatures_enter_as_Mutants_with_counters_for_its_power()
    {
        var game = Start();
        var it = Play(game, "Master Biomancer", "{2}{G}{U}");
        Assert.Equal((0, "2/4"), (Counters(game, it), PT(game, it)));
        var ox = As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal((2, "4/4 Green Creature Bear Mutant"), (Counters(game, ox), Looks(game, ox)));
        Count(game, it, "+1/+1", 1);
        As(game, "Kamahl's Summons", "{3}{G}");
        var card = Held(game, Creature("Shown"));
        As(game, "Kamahl's Summons", "{3}{G}");
        Assert.Equal("5/5 Green Creature Bear Mutant", Made(game));
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, As(game, Creature("Foe"), "{1}{G}", by: P1)));
        Assert.Equal(Zone.Hand, In(game, card));
    }

    sealed class Opener(int mulligans, int powders) : IDecisionMaker
    {
        int _mulligans = mulligans, _powders = powders;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo keep when keep.Prompt.StartsWith(Game.KeepPrompt) => new DecisionResponse(Yes: _mulligans-- <= 0),
            YesNo offer when offer.Prompt.Contains("Serum Powder") => new DecisionResponse(Yes: _powders-- > 0),
            ChooseTargets some => DecisionResponse.Of(some.Candidates.Take(some.Min)),
            _ => new DecisionResponse(),
        };
    }

    [Theory]
    [InlineData(0, 0, 7, 0)]
    [InlineData(0, 1, 7, 7)]
    [InlineData(0, 2, 7, 14)]
    [InlineData(1, 1, 6, 7)]
    public void Serum_Powder_trades_an_opening_hand_for_as_many_cards(int mulligans, int powders, int hand, int exiled)
    {
        var game = Game.Start([Cards.DeckOf("A", (Cards.Named("Serum Powder"), 40)), Cards.DeckOf("B", (Cards.Basic("Forest"), 40))], [new Opener(mulligans, powders), new PassiveAgent()], seed: 1, handSize: 7, shuffle: false, mulligans: true);
        Assert.Equal((hand, exiled, 40 - hand - exiled), (Hand(game), game.P0().Exile.Count, Library(game)));
    }

    [Fact]
    public void Serum_Powder_makes_colorless_mana()
    {
        var game = Start();
        Assert.Equal("C", TapsFor(game, Play(game, "Serum Powder", "{3}")));
    }

    [Theory]
    [InlineData("life,shuffle", 15, 1)]
    [InlineData("life,life", 10, 2)]
    [InlineData("shuffle,shuffle", 20, 0)]
    public void The_Valeyard_makes_an_opponent_face_a_villainous_choice_twice(string choices, int life, int left)
    {
        var game = Start(new Do("Foe"));
        Play(game, "The Valeyard", "{2}{U}{B}{R}");
        var foe = Foe(game);
        Foe(game, name: "Second");
        Foe(game, name: "Third");
        var facing = new Queue<string>(choices.Split(','));
        Of(game, P1).Says = (_, asked) =>
        {
            if (asked is not ChooseOne one || !one.Options.Any(x => x.Contains("5 life"))) return null;
            var wanted = facing.Dequeue();
            return DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(wanted)));
        };
        As(game, "This Is How It Ends", "{3}{B}");
        Assert.Equal((0, life, left, Zone.Library), (facing.Count, Life(game, P1), game.State.Battlefield.Count(x => x.Controller == P1), In(game, foe)));
    }

    [Theory]
    [InlineData(true, 2, 1)]
    [InlineData(false, 1, 1)]
    public void The_Valeyard_gives_you_a_second_vote(bool there, int dead, int lost)
    {
        var game = Start(new Do(says: "death"), new Do(says: "taxes"));
        if (there) Put(game, "The Valeyard");
        foreach (var name in new[] { "A", "B", "C" }) Foe(game, name: name);
        foreach (var name in new[] { "D", "E", "F" }) Held(game, Creature(name), P1);
        As(game, "Capital Punishment", "{4}{B}{B}");
        Assert.Equal((3 - dead, 3 - lost), (game.State.Battlefield.Count(x => x.Controller == P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, 20 - 7 - 2, "0,0")]
    [InlineData(false, 20, "7,2")]
    public void Siege_Behemoth_lets_your_creatures_strike_past_their_blockers_while_it_attacks(bool yes, int life, string hurt)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Siege Behemoth", "{5}{G}{G}");
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game, 1, 9, "One"), Foe(game, 1, 9, "Two")];
        Assert.True(Has(game, it, "Hexproof"));
        Declare(game, it, mine);
        Blocks(game, (foes[0], it), (foes[1], mine));
        Strike(game);
        Assert.Equal((life, hurt), (Life(game, P1), Hurt(game, foes)));
    }

    [Fact]
    public void Siege_Behemoth_lets_you_pick_which_creatures_and_helps_none_while_it_stays_home()
    {
        var game = Start();
        var it = Put(game, "Siege Behemoth");
        var mine = Mine(game);
        ObjectId[] foes = [Foe(game, 1, 9, "One"), Foe(game, 1, 9, "Two")];
        Declare(game, mine);
        Blocks(game, (foes[1], mine));
        Strike(game);
        Assert.Equal((20, 2), (Life(game, P1), Damage(game, foes[1])));
        game.Emit(new Untapped(mine));
        Of(game).Says = (_, asked) => asked is YesNo { Prompt: var prompt } ? new DecisionResponse(Yes: prompt.Contains("Mine")) : null;
        Declare(game, it, mine);
        Blocks(game, (foes[0], it), (foes[1], mine));
        Strike(game);
        Assert.Equal((18, 7), (Life(game, P1), Damage(game, foes[0])));
    }

    [Fact]
    public void Splinter_Twin_copies_the_creature_with_haste_until_the_next_end_step()
    {
        var game = Start(new Do("Scroll Thief"));
        var thief = Put(game, "Scroll Thief");
        Play(game, "Splinter Twin", "{2}{R}{R}");
        Count(game, thief, "+1/+1", 1);
        Pay(game, thief, "{T}", "copy");
        var copy = Tokens(game).Single();
        Assert.Equal(("1/3 Blue Creature Merfolk Rogue", true, false), (Looks(game, copy.Id), Has(game, copy.Id, "Haste"), Has(game, thief, "Haste")));
        Hit(game, copy.Id, P1, 1);
        Assert.Equal(1, Hand(game));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal(Zone.Battlefield, In(game, thief));
    }

    [Fact]
    public void Splinter_Twin_on_their_creature_gives_them_the_token()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Splinter Twin", "{2}{R}{R}");
        Assert.Empty(Abilities(game, foe));
        Turn(game, P1);
        Pay(game, foe, "{T}", "copy", P1);
        Assert.Equal((0, 1), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Elemental_Mastery_makes_hasty_Elementals_for_the_power_until_the_next_end_step()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, 2);
        Play(game, "Elemental Mastery", "{3}{R}");
        Pay(game, mine, "{T}", "create", settle: false);
        Count(game, mine, "+1/+1", 1);
        Settle(game);
        Assert.Equal("1/1 Red Creature Elemental, 1/1 Red Creature Elemental, 1/1 Red Creature Elemental", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Kira_counters_the_first_spell_or_ability_each_turn_that_targets_a_creature_of_yours()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var it = Play(game, "Kira, Great Glass-Spinner", "{1}{U}{U}");
        var (mine, other, foe, pinger) = (Mine(game, 2, 9), Mine(game, 2, 9, "Other"), Foe(game, 2, 9), Put(game, "Prodigal Sorcerer", P1));
        Assert.True(Has(game, it, "Flying"));
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(0, Damage(game, mine));
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(3, Damage(game, mine));
        Say(game, "target", "Other", P1);
        Pay(game, pinger, "{T}", by: P1);
        Assert.Equal(0, Damage(game, other));
        Say(game, "target", "Foe", P1);
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(3, Damage(game, foe));
        Turn(game, P1);
        As(game, "Giant Growth", "{G}");
        Assert.Equal("2/9", PT(game, mine));
    }

    [Fact]
    public void Regal_Sliver_has_each_Sliver_crown_you_then_strengthen_your_Slivers()
    {
        var game = Start();
        var it = Play(game, "Regal Sliver", "{3}{W}");
        Assert.Equal((P0, "3/3"), (game.State.Monarch, PT(game, it)));
        var (bear, theirs) = (Mine(game), Foe(game, type: "Sliver"));
        Settle(game);
        Assert.Equal(P0, game.State.Monarch);
        var second = Come(game, Creature("Second", type: "Sliver"));
        Assert.Equal("4/4 3/3 2/2 2/2", PTs(game, it, second, bear, theirs));
        Turn(game, P1);
        Assert.Equal("3/3 2/2", PTs(game, it, second));
        game.Emit(new BecameMonarch(P1));
        Come(game, Creature("Third", type: "Sliver"));
        Assert.Equal((P0, "3/3"), (game.State.Monarch, PT(game, it)));
    }

    [Fact]
    public void Relic_Vial_draws_for_a_creature_and_with_a_Cleric_drains_for_each_of_yours_that_dies()
    {
        var game = Start(new Do("Mine|Priest"));
        var it = Play(game, "Relic Vial", "{3}");
        Mine(game);
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, "20:20", ""), (Hand(game), Lives(game), Board(game).Replace("Relic Vial", "")));
        Foe(game, type: "Cleric");
        Dies(game, Mine(game));
        Assert.Equal("20:20", Lives(game));
        Mine(game, name: "Priest", type: "Cleric");
        Dies(game, Foe(game, name: "Second"));
        Assert.Equal("20:20", Lives(game));
        Dies(game, Mine(game));
        Assert.Equal("21:19", Lives(game));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, "22:18"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("{1}{G}", "{1}{G}", true)]
    [InlineData("{1}{G}", "{2}", false)]
    [InlineData("{1}{W}", "", true)]
    public void Essence_Leak_makes_its_controller_pay_for_a_red_or_green_permanent_or_lose_it(string cost, string mana, bool stays)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: cost);
        Play(game, "Essence Leak", "{U}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1);
        Pool(game, mana, P1);
        game.Emit(new StepBegan(Step.Upkeep, P1));
        game.CheckStateAndTriggers();
        typeof(Game).GetMethod("QueueStepTriggers", Hidden)?.Invoke(game, null);
        Settle(game);
        Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, stays ? 0 : 2), (In(game, foe), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData("One", "3,0", 3)]
    [InlineData("One|Foe", "", 3)]
    public void Spoils_of_War_distributes_a_counter_for_each_creature_and_artifact_card_in_their_graveyard(string targets, string exact, int total)
    {
        var game = Start(new Do(targets));
        Grave(game, Creature("Ox"), P1);
        Grave(game, Thing("Axe", "{1}", "Artifact"), P1);
        Grave(game, Golem(), P1);
        Grave(game, Trick(), P1);
        Grave(game, Creature("Mine"));
        ObjectId[] all = [Mine(game, name: "One"), Foe(game)];
        As(game, "Spoils of War", "{3}{B}");
        Assert.Equal(total, all.Sum(x => Counters(game, x)));
        if (exact != "") Assert.Equal(exact, string.Join(",", all.Select(x => Counters(game, x))));
        else Assert.All(all, x => Assert.True(Counters(game, x) > 0));
    }

    [Fact]
    public void Spoils_of_War_has_X_set_by_the_graveyard()
    {
        var game = Start(new Do("One"));
        Grave(game, Creature("Ox"), P1);
        Grave(game, Creature("Elk"), P1);
        var one = Mine(game, name: "One");
        var it = Held(game, "Spoils of War");
        Assert.False(For(game, it, "{1}{B}"));
        As(game, it, "{4}{B}", left: 2, settle: false);
        game.MoveToZone(Grave(game, Creature("Late"), P1), Zone.Exile);
        Settle(game);
        Assert.Equal(2, Counters(game, one));
    }

    [Fact]
    public void Muldrotha_plays_a_land_and_a_permanent_spell_of_each_type_from_your_graveyard_each_turn()
    {
        var game = Start();
        Play(game, "Muldrotha, the Gravetide", "{3}{B}{G}{U}");
        ObjectId[] all = [Grave(game, "Forest"), Grave(game, "Island"), Grave(game, Creature("Ox")), Grave(game, Creature("Elk")), Grave(game, Thing("Axe", "{2}", "Artifact")), Grave(game, Thing("Aura", "{2}", "Enchantment")), Grave(game, Trick("{2}"))];
        string Can(PlayerId? by = null) => string.Concat(all.Select(x => Playable(game, x, "{2}{G}", by) ? 'y' : 'n'));
        Assert.Equal("yyyyyyn", Can());
        As(game, all[2], "{1}{G}");
        Assert.Equal("yynnyyn", Can().Remove(2, 1).Insert(2, "n"));
        As(game, all[4], "{2}");
        Land(game, all[0]);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, Zone.Battlefield), (In(game, all[0]), In(game, all[2]), In(game, all[4])));
        Assert.Equal("nnyn", string.Concat(new[] { 1, 3, 5, 6 }.Select(x => Can()[x])));
        Turn(game, P1);
        Assert.DoesNotContain("y", Can());
        Turn(game, P0);
        Assert.Equal("yyyn", string.Concat(new[] { 1, 3, 5, 6 }.Select(x => Can()[x])));
    }

    [Fact]
    public void Muldrotha_lets_a_card_of_two_types_go_as_either()
    {
        var game = Start();
        Put(game, "Muldrotha, the Gravetide");
        ObjectId[] all = [Grave(game, Golem("One")), Grave(game, Golem("Two")), Grave(game, Golem("Three"))];
        As(game, all[0], "{2}");
        As(game, all[1], "{2}");
        Assert.False(Playable(game, all[2], "{2}"));
    }

    [Fact]
    public void Johann_casts_one_instant_or_sorcery_from_the_top_of_your_library_each_turn()
    {
        var game = Start();
        Play(game, "Johann, Apprentice Sorcerer", "{2}{U}{R}");
        var deck = Deck(game, "One:1:Instant Two:1:Sorcery Ox:1");
        Settle(game);
        Assert.Equal("One", Knows(game, P0, deck));
        Assert.Equal((false, true, false), (For(game, deck[0], ""), For(game, deck[0], "{1}"), For(game, deck[1], "{1}")));
        As(game, deck[0], "{1}");
        Assert.Equal((Zone.Graveyard, false), (In(game, deck[0]), For(game, deck[1], "{1}")));
        Turn(game, P1);
        Assert.False(For(game, deck[1], "{1}"));
        var flash = Deck(game, "Quick:1:Instant")[0];
        As(game, flash, "{1}");
        Turn(game, P0);
        As(game, deck[1], "{1}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, deck[2], "{1}"));
    }

    [Fact]
    public void Krrik_pays_two_life_for_each_black_mana_and_grows_with_black_spells()
    {
        var game = Start();
        var it = Held(game, "K'rrik, Son of Yawgmoth");
        Assert.False(For(game, it, "{3}"));
        As(game, it, "{4}{B}");
        Assert.Equal((16, true, 0), (Life(game), Has(game, it, "Lifelink"), Counters(game, it)));
        As(game, Creature("Ox", cost: "{1}{B}"), "{1}");
        Assert.Equal((14, 1), (Life(game), Counters(game, it)));
        As(game, Creature("Elk", cost: "{1}{B}"), "{1}{B}");
        Assert.Equal((14, 2), (Life(game), Counters(game, it)));
        var green = Held(game, Creature("Green", cost: "{1}{G}"));
        Assert.Equal((false, false), (For(game, green, "{1}"), For(game, Held(game, Creature("Half", cost: "{1}{B}"), P1), "{1}", by: P1)));
        As(game, green, "{1}{G}");
        Assert.Equal(2, Counters(game, it));
        var shade = Put(game, "Frozen Shade");
        Pool(game, "");
        game.Take(Abilities(game, shade).First(), P0);
        Settle(game);
        Assert.Equal((12, "1/2"), (Life(game), PT(game, shade)));
    }

    [Theory]
    [InlineData(1, 1, "Plains", "Island")]
    [InlineData(2, 1, "", "Island,Plains")]
    public void Land_Equilibrium_costs_an_opponent_with_as_many_lands_a_land_for_each_new_one(int mine, int theirs, string lost, string left)
    {
        var game = Start(null, new Do("Plains"));
        Play(game, "Land Equilibrium", "{2}{U}{U}");
        Lands(game, mine);
        Lands(game, theirs, "Plains", P1);
        Turn(game, P1);
        Land(game, Held(game, "Island", P1), P1);
        Assert.Equal((lost, left), (GraveOf(game, P1), Board(game, P1)));
        Assert.Equal(mine, On(game, "Forest"));
    }

    [Fact]
    public void Land_Equilibrium_lets_the_new_land_go_and_leaves_yours_alone()
    {
        var game = Start(null, new Do("Island"));
        Put(game, "Land Equilibrium");
        Land(game, Held(game, "Forest"));
        Put(game, "Plains", P1);
        Turn(game, P1);
        As(game, "Rampant Growth", "{1}{G}", by: P1);
        Assert.Equal((1, 1), (On(game, "Forest"), game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Fact]
    public void Keen_Eared_Sentry_gives_you_hexproof_and_an_opponent_one_venture_a_turn()
    {
        var game = Start(null, new Do("P0|P1"));
        var it = Play(game, "Keen-Eared Sentry", "{1}{W}");
        Turn(game, P1);
        As(game, "Sign in Blood", "{B}{B}", by: P1);
        Assert.Equal("20:18", Lives(game));
        Put(game, "Radiant Solar", P1);
        Put(game, "Radiant Solar");
        Settle(game);
        Foe(game);
        Mine(game);
        Settle(game);
        Assert.Equal((2, 1), (game.P0().DungeonRoom, game.State.Player(P1).DungeonRoom));
        Turn(game, P0);
        Foe(game, name: "Next");
        Settle(game);
        Assert.Equal(2, game.State.Player(P1).DungeonRoom);
        Dies(game, it);
        Foe(game, name: "Last");
        Settle(game);
        Assert.Equal(4, game.State.Player(P1).DungeonRoom);
    }

    [Theory]
    [InlineData("{G}")]
    [InlineData("{W}")]
    public void Arcus_Acolyte_gives_your_other_creatures_without_a_counter_outlast(string mana)
    {
        var game = Start();
        var (mine, grown, foe) = (Mine(game), Mine(game, name: "Grown"), Foe(game));
        Count(game, grown, "+1/+1", 1);
        var it = Play(game, "Arcus Acolyte", "{G}{W}");
        Assert.Equal("Reach,Lifelink", All(game, it, "Reach", "Lifelink"));
        Pay(game, mine, mana + "{T}", "outlast");
        Assert.Equal((1, false, false), (Counters(game, mine), Offered(game, grown, mana, "outlast"), Offered(game, foe, mana, "outlast")));
        game.Emit(new Untapped(mine));
        Assert.False(Offered(game, mine, mana, "outlast"));
        OnlyAsASorcery(game, it, mana, "outlast");
        Pay(game, it, mana + "{T}", "outlast");
        game.Emit(new Untapped(it));
        Assert.Equal((1, true), (Counters(game, it), Offered(game, it, mana, "outlast")));
        var fresh = Mine(game, name: "Fresh");
        OnlyAsASorcery(game, fresh, mana, "outlast");
    }

    [Fact]
    public void Homing_Sliver_gives_the_Sliver_cards_in_all_hands_slivercycling()
    {
        var game = Start();
        var it = Play(game, "Homing Sliver", "{2}{R}");
        var wanted = Top(game, Creature("Wanted", type: "Sliver"));
        Top(game, Creature("Ox"));
        var (held, bear) = (Held(game, Creature("Held", type: "Sliver")), Held(game, Creature("Bear")));
        Assert.False(Offered(game, bear, "{3}", "cycling"));
        Pay(game, held, "{3}", "cycling");
        Assert.Equal((Zone.Graveyard, Zone.Hand, true, "Wanted"), (In(game, held), In(game, wanted), Shuffled(game), Offer(game)));
        var theirs = Held(game, Creature("Theirs", type: "Sliver"), P1);
        var found = Top(game, Creature("Found", type: "Sliver"), P1);
        Pay(game, theirs, "{3}", "cycling", P1);
        Assert.Equal((Zone.Graveyard, Zone.Hand), (In(game, theirs), In(game, found)));
        Dies(game, it);
        Assert.False(Offered(game, wanted, "{3}", "cycling"));
        var second = Held(game, "Homing Sliver");
        var last = Top(game, Creature("Last", type: "Sliver"));
        Pay(game, second, "{3}", "cycling");
        Assert.Equal(Zone.Hand, In(game, last));
    }

    [Fact]
    public void Shield_of_Kaldra_makes_the_three_of_Kaldra_and_its_bearer_indestructible()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Shield of Kaldra", "{4}");
        ObjectId[] all = [it, Put(game, "Sword of Kaldra"), Put(game, "Helm of Kaldra", P1), Put(game, "Bonesplitter")];
        Pay(game, it, "{4}", "equip");
        Assert.Equal((true, false), (Has(game, mine, "Indestructible"), Has(game, other, "Indestructible")));
        game.Destroy(mine);
        foreach (var id in all) game.Destroy(id);
        Settle(game);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Graveyard", Zone.Battlefield), (Zones(game, all), In(game, mine)));
        Dies(game, it);
        game.Destroy(all[1]);
        Assert.Equal(Zone.Graveyard, In(game, all[1]));
    }

    [Fact]
    public void Umbra_Mystic_has_auras_on_your_permanents_die_for_them()
    {
        var game = Start(new Do("Mine|Foe|Holy Strength"));
        var it = Play(game, "Umbra Mystic", "{2}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId[] auras = [Wear(game, "Pacifism", mine, P1), Wear(game, "Holy Strength", mine), Wear(game, "Holy Strength", foe)];
        Hit(game, foe, mine, 3);
        Assert.Equal(3, Damage(game, mine));
        As(game, "Murder", "{1}{B}{B}");
        Assert.Equal((Zone.Battlefield, "Battlefield,Graveyard,Battlefield", 0), (In(game, mine), Zones(game, auras), Damage(game, mine)));
        Hit(game, foe, mine, 3);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, mine), In(game, auras[0])));
        As(game, "Murder", "{1}{B}{B}");
        Assert.Equal(Zone.Graveyard, In(game, mine));
        As(game, "Murder", "{1}{B}{B}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, foe, auras[2]));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Umbra_Mystic_guards_a_noncreature_permanent_too()
    {
        var game = Start();
        Put(game, "Umbra Mystic");
        var forest = Put(game, "Forest");
        var aura = Wear(game, "Essence Leak", forest, P1);
        game.Destroy(forest);
        Settle(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, forest, aura));
    }

    [Theory]
    [InlineData("Human", true)]
    [InlineData("Angel", true)]
    [InlineData("Bear", false)]
    public void Bladed_Bracers_give_a_Human_or_an_Angel_vigilance(string type, bool vigilant)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: type);
        var it = Play(game, "Bladed Bracers", "{1}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("3/3", vigilant), (PT(game, mine), Has(game, mine, "Vigilance")));
    }

    [Fact]
    public void Viridian_Betrayers_have_infect_while_an_opponent_is_poisoned()
    {
        var game = Start();
        var it = Play(game, "Viridian Betrayers", "{1}{G}{G}");
        game.Emit(new PoisonChanged(P0, 1));
        Hit(game, it, P1, 3);
        Assert.Equal((17, 0), (Life(game, P1), game.State.Player(P1).Poison));
        game.Emit(new PoisonChanged(P1, 1));
        Hit(game, it, P1, 3);
        var foe = Foe(game, 5, 5);
        Hit(game, it, foe, 3);
        Assert.Equal((17, 4, "2/2"), (Life(game, P1), game.State.Player(P1).Poison, PT(game, foe)));
    }

    [Theory]
    [InlineData("One|Two", "4/4", "Flying,Trample")]
    [InlineData("One", "3/3", "Flying,Trample")]
    [InlineData("", "2/2", "")]
    public void Hellkite_Hatchling_flies_and_tramples_if_it_devoured(string eaten, string size, string keywords)
    {
        var game = Start();
        Mine(game, name: "One");
        Mine(game, name: "Two");
        Of(game).Says = (state, asked) => asked is ChooseTargets { Min: 0 } some ? DecisionResponse.Of(some.Candidates.Where(x => eaten.Split('|').Contains(Name(state, x)))) : null;
        var it = Play(game, "Hellkite Hatchling", "{2}{R}{G}");
        Assert.Equal((size, keywords, 2 - eaten.Split('|', StringSplitOptions.RemoveEmptyEntries).Length), (PT(game, it), All(game, it, "Flying", "Trample"), game.State.Battlefield.Count(x => x.Controller == P0) - 1));
        game.Emit(new CountersChanged(it, "+1/+1", -Counters(game, it)));
        Assert.Equal(keywords, All(game, it, "Flying", "Trample"));
    }

    [Fact]
    public void Ozai_keeps_unspent_mana_as_red_and_flies_indestructible_on_six()
    {
        var game = Start();
        var it = Play(game, "Ozai, the Phoenix King", "{2}{B}{B}{R}{R}");
        string Kw() => All(game, it, "Flying", "Indestructible", "Trample", "Haste");
        Pool(game, "{G}{G}{U}{W}{1}");
        Assert.Equal("Trample,Haste", Kw());
        Pool(game, "{G}{G}{U}{W}{2}");
        Assert.Equal("Flying,Indestructible,Trample,Haste", Kw());
        Pool(game, "{6}", P1);
        Pool(game, "");
        Assert.Equal("Trample,Haste", Kw());
        Pool(game, "{G}{1}");
        Combat(game, Step.BeginCombat, [it]);
        Assert.Equal("RR", Pooled(game));
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("RRRRRR", "Flying,Indestructible,Trample,Haste"), (Pooled(game), Kw()));
        Dies(game, it);
        Go(game, Step.EndCombat);
        Go(game, Step.Main2);
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData("Flying", "Flying")]
    [InlineData("FirstStrike", "FirstStrike")]
    [InlineData("Trample", "Trample")]
    [InlineData("Vigilance", "")]
    [InlineData("Flying Trample", "Flying,Trample")]
    public void Escaped_Shapeshifter_has_what_a_creature_of_an_opponent_has(string theirs, string has)
    {
        var game = Start();
        var it = Play(game, "Escaped Shapeshifter", "{3}{U}{U}");
        string Kw() => All(game, it, "Flying", "FirstStrike", "Trample", "Vigilance");
        Mine(game, keywords: theirs);
        Foe(game, name: "Escaped Shapeshifter", keywords: theirs);
        Assert.Equal("", Kw());
        var foe = Foe(game, keywords: theirs);
        Assert.Equal(has, Kw());
        Dies(game, foe);
        Assert.Equal("", Kw());
    }

    [Fact]
    public void Escaped_Shapeshifter_has_their_protection_from_colors()
    {
        var game = Start();
        var it = Put(game, "Escaped Shapeshifter");
        ObjectId[] spells = [Held(game, "Lightning Bolt", P1), Held(game, "Murder", P1)];
        Of(game, P1).Says = (_, asked) => asked is ChooseTargets ? new DecisionResponse(Cancel: true) : null;
        bool Aims(int which) => TargetsFor(game, spells[which], which == 0 ? "{R}" : "{1}{B}{B}").Contains("Escaped Shapeshifter");
        Assert.Equal((true, true), (Aims(0), Aims(1)));
        Put(game, "Paladin en-Vec", P1);
        Assert.Equal((false, false, true), (Aims(0), Aims(1), Has(game, it, "FirstStrike")));
    }

    static string TargetsFor(Game game, ObjectId spell, string mana)
    {
        Of(game, P1).Offers.Clear();
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        if (game.LegalActions(P1).OfType<CastSpell>().FirstOrDefault(x => x.Card == spell) is { } cast) game.Take(cast, P1);
        return Offer(game, who: P1) ?? "";
    }

    [Theory]
    [InlineData("P1", true)]
    [InlineData("P0", false)]
    public void Omenport_Vigilante_strikes_twice_after_a_crime_of_yours(string target, bool twice)
    {
        var game = Start(new Do(target), new Do("P0"));
        var it = Play(game, "Omenport Vigilante", "{1}{W}");
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.False(Has(game, it, "DoubleStrike"));
        As(game, "Lightning Bolt", "{R}", settle: false);
        Assert.Equal(twice, Has(game, it, "DoubleStrike"));
        Settle(game);
        Turn(game, P1);
        Assert.False(Has(game, it, "DoubleStrike"));
    }

    [Theory]
    [InlineData("war", "peace", "9/6 5/2 2/5")]
    [InlineData("peace", "peace", "6/9 2/5 2/5")]
    [InlineData("peace", "war", "6/9 2/5 5/2")]
    public void Archangel_of_Strife_has_each_player_choose_war_or_peace(string mine, string theirs, string sizes)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var (own, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Archangel of Strife", "{5}{W}{W}");
        Assert.Equal((sizes, true), (PTs(game, it, own, foe), Has(game, it, "Flying")));
        Dies(game, it);
        Assert.Equal("2/2 2/2", PTs(game, own, foe));
    }

    [Fact]
    public void Bruenor_strengthens_each_creature_for_its_Equipment_and_equips_first_for_nothing()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Bruenor Battlehammer", "{2}{R}{W}");
        var mine = Mine(game);
        ObjectId[] axes = [Put(game, "Bonesplitter"), Put(game, "Bonesplitter")];
        Assert.True(Offered(game, axes[0], "", "equip"));
        Pool(game, "");
        game.Take(Abilities(game, axes[0]).First(), P0);
        Settle(game);
        Assert.Equal(("6/2 5/3", false), (PTs(game, mine, it), Offered(game, axes[1], "", "equip")));
        Pay(game, axes[1], "{1}", "equip");
        Assert.Equal("10/2", PT(game, mine));
        var foe = Foe(game);
        Wear(game, "Bonesplitter", foe, P1);
        Assert.Equal("4/2", PT(game, foe));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Offered(game, axes[1], "", "equip"));
    }

    [Fact]
    public void Takeno_strengthens_your_other_Samurai_for_their_bushido()
    {
        var game = Start();
        var it = Play(game, "Takeno, Samurai General", "{5}{W}");
        ObjectId[] all = [it, Put(game, "Devoted Retainer"), Put(game, "Battle-Mad Ronin"), Mine(game, type: "Samurai"), Put(game, "Devoted Retainer", P1)];
        Assert.Equal("3/3 2/2 3/3 2/2 1/1", PTs(game, all));
        var foe = Foe(game, 1, 9);
        Turn(game, P0);
        Declare(game, it);
        Blocks(game, (foe, it));
        Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Quantum_Riddler_draws_one_more_with_a_hand_of_at_most_one()
    {
        var game = Start();
        var it = Play(game, "Quantum Riddler", "{3}{U}{U}");
        Assert.Equal((2, true), (Hand(game), Has(game, it, "Flying")));
        Draws(game, 1);
        Assert.Equal(3, Hand(game));
        game.MoveToZone(game.P0().Hand[0], Zone.Graveyard);
        game.MoveToZone(game.P0().Hand[0], Zone.Graveyard);
        As(game, "Concentrate", "{2}{U}{U}");
        Assert.Equal(5, Hand(game));
        Draws(game, 1, P1);
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Quantum_Riddler_warps_in_for_two_and_leaves_at_the_end()
    {
        var game = Start();
        var it = Way(game, "Quantum Riddler", "{1}{U}", "with warp");
        Assert.Equal((Zone.Battlefield, 2), (In(game, it), Hand(game)));
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, it, "{3}{U}{U}"));
    }

    [Fact]
    public void Island_Sanctuary_trades_the_draw_for_a_turn_safe_from_all_but_flyers_and_islandwalkers()
    {
        var game = Start();
        Play(game, "Island Sanctuary", "{1}{W}");
        ObjectId[] foes = [Foe(game), Foe(game, name: "Bird", keywords: "Flying"), Put(game, "River Boa", P1)];
        Draws(game, 1);
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Assert.Equal("Foe,Bird,River Boa", Declare(game, foes));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Upkeep, Step.Draw);
        Assert.Equal(1, Hand(game));
        Turn(game, P1, Step.Untap);
        Assert.Equal("Bird,River Boa", Declare(game, foes));
        game.Emit(new CombatEnded());
        Say(game, "skip", "no");
        Turn(game, P0, Step.Upkeep, Step.Draw);
        Assert.Equal(2, Hand(game));
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe,Bird,River Boa", Declare(game, foes));
    }

    [Fact]
    public void Thunderstaff_blunts_each_creature_while_untapped_and_strengthens_attackers()
    {
        var game = Start();
        var it = Play(game, "Thunderstaff", "{3}");
        ObjectId[] foes = [Foe(game), Foe(game, 3, 3, "Two"), Foe(game, 1, 1, "Three")];
        Turn(game, P1);
        Declare(game, foes[0], foes[1]);
        Pay(game, it, "{2}{T}");
        Assert.Equal("3/2 4/3 1/1", PTs(game, foes));
        Strike(game);
        Assert.Equal(13, Life(game));
        game.Emit(new Untapped(it));
        Turn(game, P1, Step.Untap);
        Fight(game, foes);
        Assert.Equal(13 - 1 - 2, Life(game));
        Hit(game, foes[0], P0, 2, false);
        Assert.Equal(8, Life(game));
        Turn(game, P0);
        Hit(game, it, P1, 1, false);
        Fight(game, [Mine(game)]);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Darksteel_Mutation_leaves_an_indestructible_Insect()
    {
        var game = Start(new Do("Captain"));
        var foe = Put(game, Body("Captain", 5, 5, "Human Pirate", "{3}{G}", "Flying Trample") with { Supertypes = ["Legendary"] }, P1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Darksteel Mutation", "{1}{W}");
        Assert.Equal(("1/2 Green Artifact Creature Insect", "Indestructible", true), (Looks(game, foe), All(game, foe, "Flying", "Trample", "Indestructible"), Now(game, foe).Supertypes.Contains("Legendary")));
        As(game, "Murder", "{1}{B}{B}");
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Dies(game, it);
        Assert.Equal("6/6 Green Creature Human Pirate", Looks(game, foe));
    }

    [Theory]
    [InlineData(8, "Expedition Lookout", "")]
    [InlineData(7, "", "")]
    public void Expedition_Lookout_attacks_unblockable_against_a_full_graveyard(int cards, string attacking, string blocking)
    {
        var game = Start();
        var it = Play(game, "Expedition Lookout", "{1}{U}");
        for (var i = 0; i < 9; i++) Grave(game, Trick());
        for (var i = 0; i < cards; i++) Grave(game, Trick(), P1);
        var foe = Foe(game);
        Assert.Equal(attacking, Declare(game, it));
        if (attacking != "") Assert.Equal(blocking, Blocks(game, (foe, it)));
    }

    [Fact]
    public void Become_the_Pilot_takes_a_creature_that_only_its_owner_can_block()
    {
        var game = Start(new Do("Foe"));
        var (foe, wall) = (Foe(game), Foe(game, 1, 9, "Wall"));
        Play(game, "Become the Pilot", "{3}{U}{U}");
        Assert.Equal((P0, "4/4"), (Whose(game, foe), PT(game, foe)));
        Declare(game, foe);
        Assert.Equal("Wall", Blocks(game, (wall, foe)));
    }

    [Fact]
    public void Become_the_Pilot_on_your_own_creature_makes_it_unblockable()
    {
        var game = Start(new Do("Mine"));
        var (mine, wall) = (Mine(game), Foe(game, 1, 9, "Wall"));
        Play(game, "Become the Pilot", "{3}{U}{U}");
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (wall, mine)));
        Strike(game);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Ichor_Synthesizer_gains_oil_for_noncreature_spells_and_strikes_on_four()
    {
        var game = Start();
        var it = Play(game, "Ichor Synthesizer", "{1}{U}");
        var foe = Foe(game);
        As(game, Creature("Ox"), "{1}{G}");
        for (var i = 0; i < 3; i++) Spell(game, "{1}");
        Assert.Equal((3, "1/3"), (Counters(game, it, "oil"), PT(game, it)));
        Spell(game, "{1}");
        Assert.Equal((4, "3/3"), (Counters(game, it, "oil"), PT(game, it)));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Ichor_Synthesizer_can_be_blocked_before_that()
    {
        var game = Start();
        var it = Put(game, "Ichor Synthesizer");
        Count(game, it, "oil", 3);
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Homura_cannot_block_and_comes_back_as_an_enchantment_for_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Homura, Human Ascendant // Homura's Essence", "{4}{R}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Strike(game);
        Turn(game, P0);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "Red Enchantment", true), (In(game, it), Looks(game, it), Now(game, it).Supertypes.Contains("Legendary")));
        Assert.Equal(("4/4", true, "2/2", false), (PT(game, mine), Has(game, mine, "Flying"), PT(game, foe), Has(game, foe, "Flying")));
        Pay(game, mine, "{R}");
        Pay(game, mine, "{R}");
        Assert.Equal("6/4", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, mine));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, "2/2"), (In(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(30, "7/7", true, 0)]
    [InlineData(29, "2/2", false, 1)]
    public void Caduceus_makes_its_bearer_mighty_on_thirty_life(int life, string size, bool sturdy, int damage)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Caduceus, Staff of Hermes", "{2}{W}");
        Pay(game, it, "{W}{W}", "equip");
        game.Emit(new LifeChanged(P0, life - 20, ""));
        Assert.Equal((size, sturdy, true), (PT(game, mine), Has(game, mine, "Indestructible"), Has(game, mine, "Lifelink")));
        Hit(game, foe, mine, 1);
        Assert.Equal(damage, Damage(game, mine));
    }

    [Fact]
    public void Fly_gives_flying_and_a_venture_for_combat_damage()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Play(game, "Fly", "{U}");
        Assert.Equal((true, false), (Has(game, mine, "Flying"), Has(game, other, "Flying")));
        Hit(game, other, P1, 1);
        Hit(game, mine, P1, 1, false);
        Assert.Equal(0, game.P0().DungeonRoom);
        Hit(game, mine, P1, 1);
        Assert.Equal((1, 0), (game.P0().DungeonRoom, game.State.Player(P1).DungeonRoom));
    }

    [Fact]
    public void Fly_on_their_creature_ventures_for_its_controller()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Fly", "{U}");
        Hit(game, foe, P0, 1);
        Assert.Equal((0, 1), (game.P0().DungeonRoom, game.State.Player(P1).DungeonRoom));
    }

    [Theory]
    [InlineData("Dalek", "Foe")]
    [InlineData("Bear", "")]
    public void Aces_Baseball_Bat_strikes_first_and_draws_a_Dalek_block_while_attacking(string type, string blocks)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game, 1, 9, type: type);
        var it = Play(game, "Ace's Baseball Bat", "{2}");
        Pay(game, it, "{3}", "equip");
        Assert.Equal(("5/2", false), (PT(game, mine), Has(game, mine, "FirstStrike")));
        Declare(game, mine);
        Assert.True(Has(game, mine, "FirstStrike"));
        Assert.Equal(blocks, Blocks(game));
    }

    [Fact]
    public void Aces_Baseball_Bat_equips_a_legendary_creature_for_one()
    {
        var game = Start(new Do("Hero"));
        var hero = Put(game, Body("Hero") with { Supertypes = ["Legendary"] }, P0);
        var mine = Mine(game);
        var it = Put(game, "Ace's Baseball Bat");
        Pool(game, "{1}");
        game.Take(Assert.Single(Abilities(game, it)), P0);
        Settle(game);
        Assert.Equal("5/2 2/2", PTs(game, hero, mine));
    }

    [Fact]
    public void Lo_and_Li_find_a_Lesson_or_Noble_and_give_Nobles_and_Lessons_lifelink()
    {
        var game = Start(new Do("Foe|Duke"));
        Only(game, "Ox:1");
        var (duke, lesson) = (Top(game, Creature("Duke", type: "Noble")), Top(game, "Firebending Lesson"));
        Top(game, Creature("Elk"));
        var it = Play(game, "Lo and Li, Twin Tutors", "{4}{B}");
        Assert.Equal((Zone.Hand, "Duke,Firebending Lesson", true), (In(game, duke), Offer(game), Shuffled(game)));
        game.MoveToZone(lesson, Zone.Hand);
        var (noble, bear, theirs, foe) = (Mine(game, type: "Noble"), Mine(game, name: "Bear"), Foe(game, name: "Theirs", type: "Noble"), Foe(game, 2, 9));
        Assert.Equal((true, false, false, false), (Has(game, noble, "Lifelink"), Has(game, bear, "Lifelink"), Has(game, theirs, "Lifelink"), Has(game, it, "Lifelink")));
        Mana(game, 1);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == lesson), P0);
        Settle(game);
        Assert.Equal(20 + Damage(game, foe), Life(game));
        Assert.True(Damage(game, foe) > 0);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(20 + Damage(game, foe) - 3, Life(game));
    }

    [Fact]
    public void Malignus_is_half_the_life_of_an_opponent_rounded_up_and_cannot_be_prevented()
    {
        var game = Start(null, new Do("P1"));
        var it = Play(game, "Malignus", "{3}{R}{R}");
        Assert.Equal("10/10", PT(game, it));
        game.Emit(new LifeChanged(P1, -3, ""));
        game.Emit(new LifeChanged(P0, 20, ""));
        Assert.Equal("9/9", PT(game, it));
        As(game, "Mending Hands", "{W}", by: P1);
        Hit(game, it, P1, 3);
        Assert.Equal((14, "7/7"), (Life(game, P1), PT(game, it)));
        Assert.Equal(7, Now(game, Grave(game, "Malignus")).Power);
    }

    [Fact]
    public void Vizier_of_the_Menagerie_casts_creatures_from_the_top_with_mana_of_any_type()
    {
        var game = Start();
        Play(game, "Vizier of the Menagerie", "{3}{G}");
        Deck(game, "Rune:1:Instant");
        var top = Top(game, Creature("Ox", cost: "{W}{U}"));
        Settle(game);
        Assert.Equal("Ox", Knows(game, P0, top));
        var (held, spell, theirs) = (Held(game, Creature("Held", cost: "{B}{B}")), Held(game, Trick("{B}", "Instant")), Held(game, Body("Theirs", cost: "{B}", keywords: "Flash"), P1));
        Assert.Equal((false, false), (For(game, spell, "{R}"), For(game, theirs, "{R}", by: P1)));
        Assert.False(For(game, top, "{R}"));
        As(game, top, "{R}{1}");
        Assert.Equal(Zone.Battlefield, In(game, top));
        Settle(game);
        Assert.False(For(game, game.P0().Library[0], "{W}"));
        As(game, held, "{2}");
        Assert.Equal(Zone.Battlefield, In(game, held));
    }

    [Theory]
    [InlineData("artifact", "UTUT")]
    [InlineData("creature", "TUUT")]
    [InlineData("land", "TTTU")]
    public void Storage_Matrix_lets_each_player_untap_one_kind(string chosen, string turned)
    {
        var game = Start(new Do(says: chosen), new Do(says: "land"));
        var it = Play(game, "Storage Matrix", "{3}");
        ObjectId[] mine = [Stone(game), Mine(game), Put(game, Golem(), P0), Put(game, "Forest")];
        ObjectId[] theirs = [Foe(game), Put(game, "Plains", P1)];
        Tire(game, [.. mine, .. theirs]);
        Turn(game, P0, Step.Untap);
        Assert.Equal((turned, "TT"), (Turned(game, mine), Turned(game, theirs)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TU", Turned(game, theirs));
        Tire(game, it);
        Turn(game, P1, Step.Untap);
        Assert.Equal("UU", Turned(game, theirs));
        Tire(game, mine);
        Turn(game, P0, Step.Untap);
        Assert.Equal(("UUUU", false), (Turned(game, mine), Tapped(game, it)));
    }

    [Theory]
    [InlineData("+1/+1", 3, 0, 0)]
    [InlineData("kind", 1, 1, 1)]
    public void Bribe_Taker_takes_a_counter_for_each_kind_on_your_permanents(string choice, int grown, int charged, int shielded)
    {
        var game = Start();
        var (stone, mine, foe) = (Stone(game), Mine(game), Foe(game));
        Count(game, stone, "charge", 3);
        Count(game, mine, "shield", 1);
        Count(game, mine, "+1/+1", 2);
        Count(game, foe, "flying", 1);
        Of(game).Says = (_, asked) => asked is ChooseOne one ? DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains("+1/+1") == (choice == "+1/+1" || one.Prompt.Contains("+1/+1")) && !x.StartsWith("No")))) : null;
        var it = Play(game, "Bribe Taker", "{5}{G}");
        Assert.Equal((grown, charged, shielded, 0, true), (Counters(game, it), Counters(game, it, "charge"), Counters(game, it, "shield"), Counters(game, it, "flying"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Fangorn_makes_two_green_for_each_Treefolk_attacking_and_keeps_green_mana()
    {
        var game = Start();
        var it = Play(game, "Fangorn, Tree Shepherd", "{4}{G}{G}{G}");
        var (two, bear, foe) = (Mine(game, name: "Two", type: "Treefolk"), Mine(game), Foe(game, type: "Treefolk"));
        Assert.Equal((true, true, false, false), (Has(game, it, "Vigilance"), Has(game, two, "Vigilance"), Has(game, bear, "Vigilance"), Has(game, foe, "Vigilance")));
        Pool(game, "{R}{1}");
        Declare(game, it, two, bear);
        Assert.Equal("GGGG", Pooled(game));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal("GGGG", Pooled(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("GGGG", Pooled(game));
    }

    [Fact]
    public void Fangorn_makes_nothing_for_other_attackers()
    {
        var game = Start();
        Put(game, "Fangorn, Tree Shepherd");
        Declare(game, Mine(game));
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData("{2}{W}{U}", "WUCC")]
    [InlineData("{X}{G}", "G")]
    [InlineData("{W/U}{B}", "UB")]
    public void Elemental_Resonance_adds_the_mana_cost_of_the_permanent_each_first_main_phase(string cost, string made)
    {
        var game = Start(new Do("Foe", says: "Blue"));
        Foe(game, cost: cost);
        Play(game, "Elemental Resonance", "{2}{G}{G}");
        Turn(game, P1);
        Begin(game, Step.Main1, P1);
        Assert.Equal("", Pooled(game));
        var before = game.Log.Count;
        Turn(game, P0, Step.Main1);
        string Made() => string.Concat(game.Log.Skip(before).OfType<ManaAdded>().Where(x => x.Player == P0).SelectMany(x => Enumerable.Repeat(x.Color is { } color ? ManaCost.Symbol(color) : "C", x.Amount)).OrderBy(x => "WUBRGC".IndexOf(x)));
        Assert.Equal(made, Made());
        Go(game, Step.Main2);
        Assert.Equal(made, Made());
    }

    [Fact]
    public void Sphinx_of_the_Second_Sun_adds_a_beginning_phase_after_your_second_main_phase()
    {
        var game = Start();
        var it = Play(game, "Sphinx of the Second Sun", "{6}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        var land = Put(game, "Forest");
        game.PlayTurn(P0);
        var turn = game.State.Turn;
        string Steps(int of)
        {
            var (at, steps) = (0, new List<Step>());
            foreach (var happened in game.Log)
                if (happened is TurnBegan began) at = began.Turn;
                else if (happened is StepBegan step && at == of) steps.Add(step.Step);
            return string.Join(",", steps.Where(x => x is Step.Untap or Step.Upkeep or Step.Draw or Step.Main1 or Step.Main2 or Step.End));
        }
        Assert.Equal("Untap,Upkeep,Draw,Main1,Main2,Untap,Upkeep,Draw,End", Steps(turn));
        Assert.Equal(2, game.Log.OfType<Drew>().Count(x => x.Player == P0));
        game.PlayTurn(P1);
        Assert.Equal("Untap,Upkeep,Draw,Main1,Main2,End", Steps(game.State.Turn));
        Assert.False(Tapped(game, land));
    }

    [Fact]
    public void Skilled_Animator_makes_an_artifact_a_creature_as_long_as_it_stays()
    {
        var game = Start(new Do("Stone"));
        var (stone, other) = (Stone(game), Stone(game, P1, "Alien"));
        var it = Play(game, "Skilled Animator", "{2}{U}");
        Assert.Equal(("5/5 Colorless Artifact Creature", "Colorless Artifact", "Stone"), (Looks(game, stone), Looks(game, other), Offer(game)));
        Turn(game, P1);
        Turn(game, P0);
        Count(game, stone, "+1/+1", 1);
        Assert.Equal("6/6", PT(game, stone));
        Dies(game, it);
        Assert.Equal("Colorless Artifact", Looks(game, stone));
    }

    [Fact]
    public void Opal_Guardian_wakes_as_an_opponent_casts_a_creature_spell()
    {
        var game = Start();
        var it = Play(game, "Opal Guardian", "{W}{W}{W}");
        As(game, Creature("Ox"), "{1}{G}");
        Turn(game, P1);
        Spell(game, "{1}", "Instant", P1);
        Assert.Equal("White Enchantment", Looks(game, it));
        As(game, Creature("Elk"), "{1}{G}", by: P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("3/4 White Creature Gargoyle", "Flying,ProtectionFromRed"), (Looks(game, it), All(game, it, "Flying", "ProtectionFromRed")));
        Settle(game);
        Turn(game, P0);
        Assert.Equal("3/4 White Creature Gargoyle", Looks(game, it));
    }

    [Fact]
    public void Captured_by_the_Consulate_holds_a_creature_and_draws_their_spells_to_it()
    {
        var game = Start(new Do("Foe"), new Do("Mine|P0|Other"));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 2, 9));
        Play(game, "Captured by the Consulate", "{3}{W}");
        Assert.Equal("Foe", Offer(game));
        As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal((0, 3), (Damage(game, mine), Damage(game, foe)));
        Say(game, "target", "P0", P1);
        As(game, "Ancestral Recall", "{U}", by: P1);
        Assert.Equal((3, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
        Foe(game, name: "Other");
        Of(game, P1).Picks.Clear();
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2, P1);
        As(game, "Predictive Preparations", "{1}{W}", by: P1);
        Assert.Equal((1, 1, 0), (Counters(game, mine), Counters(game, game.State.Battlefield.Single(x => x.Card.Name == "Other").Id), Counters(game, foe)));
        Say(game, "target", "Mine");
        As(game, "Giant Growth", "{G}");
        Assert.Equal("6/13", PT(game, mine));
    }

    [Theory]
    [InlineData("Forest|Plains", 2)]
    [InlineData("", 0)]
    public void Kazandu_Stomper_returns_up_to_two_lands(string names, int back)
    {
        var game = Start();
        foreach (var land in new[] { "Forest", "Plains", "Swamp" }) Tire(game, Put(game, land));
        Put(game, "Island", P1);
        Mine(game);
        if (names == "") Of(game).Says = (_, asked) => asked is ChooseTargets { Min: 0 } ? DecisionResponse.Of(Array.Empty<TargetRef>()) : null;
        else Say(game, "", names);
        var it = Play(game, "Kazandu Stomper", "{5}{G}");
        Assert.Equal((back, true, 4 - back + 1), (Hand(game), Has(game, it, "Trample"), game.State.Battlefield.Count(x => x.Controller == P0)));
        Assert.DoesNotContain("Island", Offer(game));
    }

    [Theory]
    [InlineData("Ox:1 Elk:1 Rune:1:Instant", "Elk", "Ox,Rune")]
    [InlineData("Axe:1:Artifact Forest Rune:1:Instant", "", "Axe,Forest,Rune")]
    public void Colossal_Grave_Reaver_mills_three_and_puts_one_of_the_creatures_into_play(string deck, string made, string grave)
    {
        var game = Start(new Do("Elk"));
        Grave(game, Creature("Old"));
        Deck(game, deck);
        var it = Play(game, "Colossal Grave-Reaver", "{6}{B}{G}");
        Assert.Equal((string.Join(",", new[] { "Colossal Grave-Reaver", made }.Where(x => x != "")), string.Join(",", grave.Split(',').Append("Old").Order())), (Board(game), GraveOf(game)));
        Assert.True(Has(game, it, "Flying"));
        Deck(game, "Yak:1 Axe:1:Artifact Rune:1:Instant");
        Declare(game, it);
        Assert.Contains("Yak", Board(game));
        Dies(game, Mine(game));
        Assert.Contains("Mine", GraveOf(game));
    }

    // ---- Others with the faults mended here --------------------------------------------------------------------------

    [Fact]
    public void Atris_shows_the_three_cards_to_the_opponent_who_parts_them()
    {
        var game = Start(new Do("P1"));
        var deck = Deck(game, "One:1 Two:1 Three:1 Four:1");
        As(game, "Atris, Oracle of Half-Truths", "{2}{U}{B}", settle: false);
        ResolveTop(game);
        var seen = new List<string>();
        Of(game, P1).Says = (state, asked) => { seen.Add(string.Join(",", deck.Where(x => state.Object(x).IsKnownTo(P1)).Select(x => state.Object(x).Card.Name)) + "/" + string.Join(",", deck.Where(x => state.Object(x).IsKnownTo(P0)).Select(x => state.Object(x).Card.Name))); return null; };
        Settle(game);
        Assert.Equal("One,Two,Three/", seen[0]);
    }

    [Theory]
    [InlineData(true, "5:20")]
    [InlineData(false, "20:5")]
    public void Soul_Conduit_exchanges_nothing_when_one_player_cannot_gain_life(bool banned, string lives)
    {
        var game = Start(new Do("P0|P1"));
        var it = Put(game, "Soul Conduit");
        if (banned) Put(game, "Erebos, God of the Dead", P1);
        game.Emit(new LifeChanged(P0, -15, ""));
        Pay(game, it, "{6}{T}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(true, "7:20", "0/13")]
    [InlineData(false, "13:20", "0/7")]
    public void Tree_of_Redemption_exchanges_nothing_when_you_cannot_gain_life(bool banned, string lives, string size)
    {
        var game = Start();
        var it = Put(game, "Tree of Redemption");
        if (banned) Put(game, "Erebos, God of the Dead", P1);
        game.Emit(new LifeChanged(P0, -13, ""));
        Pay(game, it, "{T}");
        Assert.Equal((lives, size), (Lives(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Hyena Umbra", "Snake Umbra")]
    [InlineData("Snake Umbra", "Hyena Umbra")]
    public void Of_two_umbras_you_choose_which_one_is_destroyed(string lost, string left)
    {
        var game = Start(new Do(lost));
        var mine = Mine(game);
        Wear(game, "Hyena Umbra", mine);
        Wear(game, "Snake Umbra", mine);
        game.Destroy(mine);
        Assert.Equal((lost, $"{new[] { "Mine", left }.Order().Aggregate((a, b) => a + "," + b)}"), (GraveOf(game), Board(game)));
    }

    [Theory]
    [InlineData("{U}", 5)]
    [InlineData("{G}", 3)]
    public void Torch_Breath_counts_two_more_for_X_against_a_blue_creature(string color, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9, cost: color);
        As(game, "Torch Breath", "{3}{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Fact]
    public void An_artifact_that_stops_being_a_creature_leaves_the_combat()
    {
        var game = Start(new Do("Stone"));
        var stone = Stone(game);
        var it = Play(game, "Skilled Animator", "{2}{U}");
        Assert.Equal("Stone", Declare(game, stone));
        Dies(game, it);
        Assert.Equal("", Attacking(game));
        Strike(game);
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void Captains_Maneuver_moves_nothing_to_a_target_that_is_gone()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, source) = (Mine(game, 2, 9), Foe(game, 2, 9), Foe(game, name: "Source"));
        As(game, "Captain's Maneuver", "{3}{R}{W}");
        Dies(game, foe);
        Hit(game, source, mine, 2);
        Assert.Equal((2, "20:20"), (Damage(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData("Arena")]
    [InlineData("Magus of the Arena")]
    public void The_two_creatures_of_an_Arena_fight_each_other(string name)
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var (mine, foe, idle) = (Mine(game, 2, 9), Foe(game, 3, 9), Mine(game, 4, 9, "Idle"));
        var it = Put(game, name);
        Pay(game, it, "{3}{T}");
        Assert.Equal((3, 2, 0, "TTU"), (Damage(game, mine), Damage(game, foe), Damage(game, idle), Turned(game, mine, foe, idle)));
    }

    [Fact]
    public void The_creatures_of_an_Arena_do_not_fight_when_one_is_gone()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 3, 9));
        var it = Put(game, "Arena");
        Pay(game, it, "{3}{T}", settle: false);
        Dies(game, foe);
        Settle(game);
        Assert.Equal((0, true), (Damage(game, mine), Tapped(game, mine)));
    }
}
