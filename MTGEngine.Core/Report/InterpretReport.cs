using System.Text;

namespace MTGEngine.Core;

/// <summary>
/// What of the lowered corpus the interpreter can execute: per line, whether every node is one the engine handles,
/// and across the corpus the node kinds that most often stand in the way - the engine's counterpart of the lowering
/// report, and the loop that drives engine work.
/// </summary>
public sealed class InterpretReport
{
    int _cards, _cardsExecutable, _lines, _linesExecutable, _linesClosed, _linesClosedExecutable;
    readonly Dictionary<string, (int Lines, string Example)> _blockers = new();
    readonly Dictionary<string, (int Cards, string Example)> _soleBlockers = new();

    /// <summary>A node kind to list the blocked cards of: each card whose only blocker it is, with the lines it blocks (<c>blocked-by</c>).</summary>
    public string Listing { get; init; }

    /// <summary>The cards and lines <see cref="Listing"/> blocks, where it is the card's only blocker.</summary>
    public List<(string Card, string Line)> Listed { get; } = [];

    /// <summary>Every card that isn't executable, with every node kind blocking it: the input for clustering the tail by mechanism (<c>tools/blocker_clusters.py</c>).</summary>
    public List<(string Card, IReadOnlyList<string> Blockers)> Blocked { get; } = [];

    /// <summary>Blockers invisible to a scan of EngineClosed flags in rules.jsonl.</summary>
    public List<(string Card, string Text)> ClosedBlockers { get; } = [];

    /// <summary>
    /// What keeps the engine from running <paramref name="card"/>, by kind; none when it runs. The same judgment as the
    /// report's executable count, for anything choosing cards to play (the duel server's deck check).
    /// </summary>
    public static IReadOnlyList<string> BlockersOf(CardRules card)
    {
        var report = new InterpretReport();
        report.Add(card);
        return report.Blocked.Count == 0 ? [] : report.Blocked[0].Blockers;
    }

    public void Add(CardRules card)
    {
        _cards++;
        var allExecutable = true;
        var cardBlockers = new HashSet<string>();
        List<string> listed = [];

        // (A meld card's back face is counted under its own name: CardRules.CountedFaces.)
        foreach (var face in card.CountedFaces)
        foreach (var line in face.Lines)
        {
            _lines++;
            if (line.EngineClosed)
                _linesClosed++;

            // The engine drops a handled or casting keyword's reminder text, so its lowering doesn't need running.
            var permanent = face.Types?.Contains("Instant") != true && face.Types?.Contains("Sorcery") != true;
            var unsupported = LineBlockers(face, line, permanent);
            if (line.EngineClosed && unsupported.Count == 0)
            {
                _linesExecutable++;
                _linesClosedExecutable++;
            }
            else
            {
                allExecutable = false;
                if (line.EngineClosed)
                    ClosedBlockers.Add((card.Name, line.Text));
                foreach (var kind in line.EngineClosed ? unsupported : unsupported.Count == 0 ? ["(not engine-closed)"] : unsupported)
                {
                    cardBlockers.Add(kind);
                    if (kind == Listing)
                        listed.Add(line.Text);
                    var (count, example) = _blockers.GetValueOrDefault(kind);
                    _blockers[kind] = (count + 1, example ?? line.Text);
                }
            }
        }

        // Cleave: cast for its cleave cost the card reads without its bracketed words, which the lowering gives as a
        // second reading of the whole card (CardRules.Cleaved); that reading has to be one the engine runs too.
        if (card.Lines.Any(l => l.Abilities.Select(CardDefinition.Unwrap).OfType<KeywordLine>().Any(k => k.Keywords.Any(x => CardDefinition.Normalize(x.Keyword) == "Cleave"))))
        {
            var cleaved = card.Cleaved is null ? ["Keyword.Cleave"]
                : card.Cleaved.Lines.SelectMany(l => l.EngineClosed ? LineBlockers(card.Cleaved, l, permanent: false) : ["Keyword.Cleave"]).Distinct().ToList();
            if (cleaved.Count > 0)
                ClosedBlockers.Add((card.Name, "Keyword.Cleave"));
            foreach (var kind in cleaved)
            {
                allExecutable = false;
                cardBlockers.Add(kind);
                var (count, example) = _blockers.GetValueOrDefault(kind);
                _blockers[kind] = (count + 1, example ?? card.Name);
            }
        }

        // A card that transforms or flips needs its other face. The engine casts or plays a modal card's, a split card's
        // and an adventure's or omen's other face, and a copy of a prepared permanent's; a room's second door can't be unlocked yet.
        var faces = card.Back is null && NeedsBackFace(card) ? "Face.Missing"
            : null;
        if (faces is not null)
        {
            allExecutable = false;
            cardBlockers.Add(faces);
            ClosedBlockers.Add((card.Name, faces));
            if (faces == Listing)
                listed.Add(card.Back?.Name ?? card.Name);
            var (count, example) = _blockers.GetValueOrDefault(faces);
            _blockers[faces] = (count + 1, example ?? card.Name);
        }

        if (allExecutable)
            _cardsExecutable++;
        else
            Blocked.Add((card.Name, cardBlockers.Order(StringComparer.Ordinal).ToList()));
        if (!allExecutable && cardBlockers.Count == 1)
        {
            var kind = cardBlockers.Single();
            var (count, example) = _soleBlockers.GetValueOrDefault(kind);
            _soleBlockers[kind] = (count + 1, example ?? card.Name);
            if (kind == Listing)
                foreach (var text in listed)
                    Listed.Add((card.Name, text));
        }
    }

    /// <summary>What keeps the engine from running a line of <paramref name="face"/>, by kind; none when it runs.</summary>

    static List<string> LineBlockers(CardRules face, LineRules line, bool permanent) =>
        CardDefinition.FoldSpecialEffectLines(CardDefinition.SameForKeywords(CardDefinition.DelayedThisTurn(line, CardDefinition.WithoutCastingReminders(line)))).Select(x => permanent ? CardDefinition.FoldDelayedTrigger(x) : CardDefinition.SpellKeywordAction(x)).SelectMany(InterpreterSupport.Unsupported).Concat(InterpreterSupport.OnPermanent(face, line)).Concat(InterpreterSupport.PoolRestrictions(line))
            // "If that spell would be put into your graveyard, exile it instead" with no play before it to carry it (ReplacementRiders).
            .Concat(ReplacementRiders.SpellRiderUnheld(line) ? ["Replacement.ThatSpell"] : []).Distinct().ToList();

    public double LineFraction => _lines == 0 ? 0 : (double)_linesExecutable / _lines;

    /// <summary>
    /// Whether a two-faced card (by its "Front // Back" name) turns to its other face: transforming, flipping, daybound,
    /// disturb. A one-faced card that transforms something ("transform enchanted creature", an incubator's reminder) doesn't need one.
    /// </summary>
    public static bool NeedsBackFace(CardRules card) => card.Name?.Contains(" // ") == true && CardDefinition.Transforms(card);

    public string ToText(int top = 60)
    {
        var text = new StringBuilder();
        text.AppendLine($"Cards: {_cards:N0}, executable {_cardsExecutable:N0} ({Percent(_cardsExecutable, _cards)})");
        text.AppendLine($"Lines: {_lines:N0}, engine-closed {_linesClosed:N0} ({Percent(_linesClosed, _lines)}), executable {_linesExecutable:N0} ({Percent(_linesExecutable, _lines)}); of the engine-closed, executable {Percent(_linesClosedExecutable, _linesClosed)}");
        text.AppendLine();
        text.AppendLine($"Node kinds the interpreter doesn't handle, by lines blocked (top {top} of {_blockers.Count}):");
        foreach (var (kind, (count, example)) in _blockers.OrderByDescending(x => x.Value.Lines).ThenBy(x => x.Key, StringComparer.Ordinal).Take(top))
            text.AppendLine($"{count,7} lines  {kind}  e.g. {Truncate(example, 90)}");
        text.AppendLine();
        text.AppendLine($"Node kinds that are a card's only blocker, by cards they'd make executable (top {top} of {_soleBlockers.Count}):");
        foreach (var (kind, (count, example)) in _soleBlockers.OrderByDescending(x => x.Value.Cards).ThenBy(x => x.Key, StringComparer.Ordinal).Take(top))
            text.AppendLine($"{count,7} cards  {kind}  e.g. {example}");
        return text.ToString();
    }

    static string Percent(int part, int whole) => whole == 0 ? "0%" : $"{100.0 * part / whole:F1}%";

    static string Truncate(string text, int length) => text is null ? "" : text.Length <= length ? text : text[..(length - 1)] + "…";
}

/// <summary>
/// The IR node kinds the interpreter, resolver, matcher and trigger code understand - kept in one place so the
/// report and the engine can't disagree. A node is supported when its type is, and for a few types when its
/// contents are (a pump's duration, a counter's kind, a mana option's choice).
/// </summary>
public static class InterpreterSupport
{
    static readonly HashSet<Type> _abilities =
    [
        typeof(KeywordLine), typeof(SpellAbility), typeof(TriggeredAbility), typeof(ActivatedAbility), typeof(StaticAbility), typeof(SameAbility),
        typeof(EffectLine), typeof(EnchantAbility), typeof(LabeledAbility), typeof(FlavorAbility), typeof(ReplacementAbility), typeof(LoyaltyAbility), typeof(ActivationLimits), typeof(XManaOnly), typeof(Mode),
        typeof(ChapterAbility), typeof(AdditionalCost), typeof(AlternativeCost), typeof(DieResultRow), typeof(LevelRange), typeof(StationThresholdRow), typeof(StatsLine),
    ];

    static readonly HashSet<Type> _effects =
    [
        typeof(Sequence), typeof(Optional), typeof(Conditional), typeof(Lasting), typeof(Instead), typeof(ResolvesRegardless), typeof(WhenDone), typeof(PlayerDoes), typeof(ManaSpentRider),
        typeof(DealDamage), typeof(Draw), typeof(GainLife), typeof(NoteNumber), typeof(NoteManaType), typeof(ReorderGraveyardAtRandom), typeof(BidLife), typeof(SecretNumbers), typeof(GuessTheNumber), typeof(FlipCoinForStakes), typeof(SwapBlocks), typeof(PayLifeRounds), typeof(LoseLife), typeof(SetLifeTotal), typeof(ExchangeLifeTotals), typeof(ExchangeLifeWithStat), typeof(ExchangeZones), typeof(Destroy), typeof(Exile),
        typeof(Sacrifice), typeof(Tap), typeof(BecomeBlocked), typeof(UntapLimit), typeof(Untap), typeof(TapOrUntap), typeof(ToggleTapped), typeof(PutCounters), typeof(RemoveCounters), typeof(CreateTokens), typeof(Pump),
        typeof(LoseAllAbilities), typeof(LoseAbility), typeof(PutBackOntoStack), typeof(Animate), typeof(ChangeZone), typeof(ShuffleInto), typeof(Shuffle), typeof(Discard), typeof(Mill),
        typeof(CounterSpell), typeof(AddMana), typeof(GainControl), typeof(Fight), typeof(Attach), typeof(GameOutcome), typeof(ExtraTurn),
        typeof(LookAt), typeof(Reveal), typeof(LetVariable), typeof(ForEachOf), typeof(ChoiceOf), typeof(RemoveFromCombat),
        typeof(KeywordAction), typeof(UnlessPaid), typeof(CombatRestriction), typeof(GrantAbility), typeof(Delayed), typeof(SearchLibrary), typeof(DoesntUntap),
        typeof(ChooseCards), typeof(ChooseModes), typeof(Regenerate), typeof(EntersBattlefield), typeof(AsEventHappens), typeof(PayCost),
        typeof(ChooseEffect), typeof(BecomesAspect), typeof(PreventDamage), typeof(DamageCantBePrevented), typeof(CantGainLife), typeof(AdditionalPhase), typeof(RedirectDamage), typeof(CostModification),
        typeof(PlayCard), typeof(CantBeRegenerated), typeof(CantBeTargeted), typeof(MustCombat), typeof(SetStats), typeof(Replacement),
        typeof(Otherwise), typeof(StillOfKind), typeof(Remains), typeof(RevealUntil), typeof(CantPlay), typeof(GetEnergy), typeof(CanAsThough), typeof(Convoke),
        typeof(LifeTotalFloor), typeof(PhasesInTapped), typeof(KeepsCounters), typeof(TriggersCantRemove), typeof(FacesChoicesAgain), typeof(ReselectAttack), typeof(JoinsAttack), typeof(ChooseBlocks), typeof(ChooseAttacks), typeof(BlocksAttacker), typeof(CounterCap), typeof(CombatantLimit), typeof(EventsDontTrigger), typeof(CopySpell), typeof(DistributeCounters), typeof(MoveCounters), typeof(AssignsNoCombatDamage), typeof(ExchangeControl), typeof(Phasing), typeof(CantPhase), typeof(Meld),typeof(MustBlock), typeof(MustBeBlocked), typeof(CrewsAsThoughPowerGreater), typeof(PlayWithTopCardRevealed), typeof(PlayerCant), typeof(DoubleCounters), typeof(DoubleStats), typeof(SwitchStats), typeof(ChangeTargets), typeof(CantBeActivated), typeof(CanBlock), typeof(CreateEmblem),
        typeof(FlipCoin), typeof(PlayedThisWayGains), typeof(PayLifeForMana), typeof(NoManaToCast), typeof(WhileElsewhere), typeof(ExileAsItResolves), typeof(ChooseForEach), typeof(ExileAllButChosenColors), typeof(DoubleX), typeof(DrawsFromBottom), typeof(RevealFirstDraw), typeof(StateRuleExemption), typeof(CastTargetRestriction), typeof(DevotionIncrease), typeof(BecomeCrewed), typeof(KeywordDoesntTrigger), typeof(CascadePutsALand), typeof(DestructionRemovesDamage), typeof(SharesKeywords), typeof(SpellCostFloor), typeof(RollDice), typeof(EachPlayerPaysAnyMana), typeof(DamageDealtAsThough), typeof(CantTransform), typeof(CrewsUsingToughness), typeof(CantBeTurnedFaceUp), typeof(UnlockDoors), typeof(CastAsThoughFlash), typeof(MustBlock), typeof(MayNotUntap), typeof(Skip), typeof(TurnFace), typeof(Transform), typeof(SetDayNight),
        typeof(GainClassLevel), typeof(ControlPlayer), typeof(BecomeCopy), typeof(MayPlayFrom), typeof(ManaRestriction), typeof(ExtraLandPlays), typeof(SpendManaAsThough), typeof(ActivateAnyTime), typeof(ActivateTwice), typeof(ManaProductionChange), typeof(SpendOnlyManaFrom), typeof(DoubleMana), typeof(ManaDoesntEmpty), typeof(SeparateIntoPiles), typeof(Repeat), typeof(AddCounterOfEachKind), typeof(LoseUnspentMana), typeof(AttachableOnlyTo), typeof(PlayOnlyWhen), typeof(CantHaveKeywords), typeof(CantBeAttached), typeof(Tally), typeof(KeepUnspentMana), typeof(ManaBecomes), typeof(CantHaveCounters), typeof(CantEnterBattlefield), typeof(KeepsName), typeof(EndTheTurn), typeof(Exert), typeof(TributeChoice), typeof(BeginGameOnBattlefield), typeof(KeywordCostIsManaCost), typeof(PayToEnd), typeof(ChangeText), typeof(ChooseOption), typeof(AdditionalTriggers),
        typeof(AssignsDamageByToughness), typeof(AssignsDamageToADefendingCreature), typeof(DefenderAssignsCombatDamage), typeof(DamageSourcesColorless), typeof(ManaDrained), typeof(ExileHandWhenYouCouldMulligan), typeof(DividesCombatDamageAmongDefenders), typeof(StationsByToughness), typeof(AssignsDamageAsThoughPowerPositive), typeof(HealedByNewDamage), typeof(KeepsOneLoyalty), typeof(TransformsInsteadOfDying), typeof(ReturnInsteadOfLearning), typeof(ExilesInsteadOfPayingLife), typeof(ExhaustAgain), typeof(AttachToPlayerAsTransforms), typeof(AsThisTransforms), typeof(CasualtyCopy), typeof(IgnoreThisEffect), typeof(ExileFromGraveyardTotaling), typeof(RestartGame), typeof(ReselectTargetAtRandom), typeof(RevealContestChangesTargets), typeof(NoteCounters), typeof(ReturnExiledWithNotedCounters), typeof(NoteManaSpent), typeof(CastWhileSearchingLibrary), typeof(ColorWordsBecomeChosen), typeof(CastFaceDownWithinManaSpent), typeof(CommandPlay), typeof(BlockByRandomPiles), typeof(AddNotedMana), typeof(TapsOthersLands), typeof(NoteCreatureType), typeof(ExileHaunting), typeof(ExchangeTextBoxes), typeof(CastCopyOfNamedCard), typeof(CirclesColors), typeof(SpaceSculptor), typeof(BlockedOnlyInSector), typeof(ControlsOpponentsSearches), typeof(ExilesWhatOpponentsFind), typeof(NameGiven), typeof(GuessWhether), typeof(LingersUntilEndOfTurn), typeof(MaximumHandSize), typeof(NoMaximumHandSize), typeof(LegendRuleOff), typeof(KeywordActionBonus), typeof(GainAbilitiesOf), typeof(HasCharacteristicsOf),typeof(ProtectionDoesntRemoveThis), typeof(AssignsDamageAsThoughUnblocked), typeof(PlayWithHandRevealed),
        typeof(CountsAsNamed), typeof(Companion), typeof(KeepsColor), typeof(Vote), typeof(AdditionalVote),
    ];

    static readonly HashSet<Type> _selectors =
    [
        typeof(Self), typeof(Creator), typeof(ObjectSelector), typeof(PlayerSelector), typeof(Reference), typeof(Union), typeof(SelfAbility), typeof(AbilitiesOf), typeof(AttackedBy), typeof(MostVoted),
    ];

    static readonly HashSet<Type> _quantities =
    [
        typeof(Fixed), typeof(Variable), typeof(CountOf), typeof(AsCast), typeof(CreatureTypesNoted), typeof(MostInCommon), typeof(TotalOf), typeof(LifeTotal), typeof(DamageOrLifeTotal), typeof(Negated), typeof(Product), typeof(Arithmetic), typeof(UnspentMana), typeof(Speed), typeof(UnlockedDoors), typeof(TurnsTaken),
        typeof(Adjusted), typeof(Scaled), typeof(CharacteristicOf), typeof(VoteCount), typeof(RandomNumber), typeof(VotesOn), typeof(Special), typeof(Bound), typeof(AnyOf), typeof(Extreme), typeof(DistinctCount), typeof(SpentToCast), typeof(Devotion), typeof(TimesAttacked), typeof(TimesKickedWith), typeof(DamageDealtByOneSpell), typeof(AmountThisWay), typeof(AmountOfManaSpent),
    ];

    static readonly HashSet<Type> _conditions =
    [
        typeof(And), typeof(Not), typeof(WasCycled), typeof(HasMaxSpeed), typeof(ItsAnExtraTurn), typeof(HasDesignation), typeof(SharesColorWithManaMade), typeof(VoteWon), typeof(AttackedLastCombat), typeof(IgnoresThis), typeof(WouldTarget), typeof(HadToAttack), typeof(FromModular), typeof(TopCardIsChosenKind), typeof(AttackingItsOwner), typeof(VotedLikeYou), typeof(IsPaired), typeof(Controls), typeof(CountCondition), typeof(CompareCount), typeof(ThereAre), typeof(IsKind), typeof(ObjectIs), typeof(AbilityResolvedNthTime), typeof(SelfOnBattlefield), typeof(MTGRulesIR.Model.ChoiceMade),
        typeof(DrawCircumstance), typeof(HasKeywordsCondition), typeof(HasAbility), typeof(HasCountersCondition), typeof(IsInZone), typeof(StartedTheTurnUntapped), typeof(ItsPhase), typeof(Did), typeof(OutcomeCondition), typeof(Happened),
        typeof(WasCastWith), typeof(Targets), typeof(HandSize), typeof(WasAffectedThisWay), typeof(WasCast), typeof(ManaSpent), typeof(CompareControl), typeof(Or), typeof(DayNight), typeof(MostCommonColor), typeof(SharesMostCommonColor), typeof(TiedForExtreme),
    ];

    static readonly HashSet<Type> _events =
    [
        typeof(ObjectEvent), typeof(PhaseEvent), typeof(SpellCastEvent), typeof(PlayerEvent), typeof(EitherEvent), typeof(PlayerAction), typeof(NamedEvent), typeof(EffectEvent), typeof(WouldHappen), typeof(CombatEncounterEvent), typeof(ConditionEvent),
    ];

    static readonly HashSet<Type> _costs =
    [
        typeof(PayMana), typeof(TapSelf), typeof(UntapSelf), typeof(PayLife), typeof(PayManaCostOf), typeof(PayGenericMana), typeof(ActionCost), typeof(CompoundCost), typeof(CostChoice), typeof(KeywordCost), typeof(PayAnyAmount), typeof(PayEnergy), typeof(PawprintCost),
    ];

    static readonly HashSet<Type> _predicates =
    [
        typeof(HasKeywords), typeof(HasStats), typeof(CharacteristicBound), typeof(CharacteristicCompared), typeof(HasExtreme), typeof(Distinct), typeof(Related), typeof(ActedOn), typeof(CastFrom), typeof(QualifierChoice), typeof(QualifiedKind), typeof(Compared), typeof(CastDuring),
        typeof(CastBy), typeof(PairedWith), typeof(WithCounters), typeof(Satisfying), typeof(ChosenBy), typeof(OfChosen), typeof(NotAmong), typeof(WhereThereIsOne), typeof(Targeting), typeof(TargetedBy), typeof(SharesCharacteristic), typeof(ShareAspect), typeof(SharedController), typeof(OwnedByController), typeof(Named), typeof(InCombatWith), typeof(RelativeCharacteristic), typeof(WithKeyword), typeof(ManaCostHas),
    ];

    static readonly HashSet<Type> _durations =
    [
        typeof(ThisTurn), typeof(UntilPhase), typeof(While), typeof(UntilThisLeaves), typeof(UntilEvent), typeof(DuringPhase), typeof(RestOfGame),
    ];

    static readonly HashSet<Type> _other =
    [
        typeof(Term), typeof(ObjectFilter), typeof(Qualifier), typeof(Controlled), typeof(ZoneRef), typeof(PhaseRef), typeof(DamagePortion),
        typeof(CounterSpec), typeof(TokenSpec), typeof(TokenCopy), typeof(Compared), typeof(KeywordInstance), typeof(Playable), typeof(StatsMod), typeof(ManaAmount), typeof(ManaChoice), typeof(Timing), typeof(PayCost),
    ];

    static readonly HashSet<string> _objectEvents =
    [
        // A spell going to the graveyard as it resolves (a zone replacement's event, Game.ResolvesIntoGraveyard).
        Game.ResolvesIntoGraveyard,
        "EntersTheBattlefield", "DealsNoncombatDamageEqualToToughness", "CountersRemoved", "TimeCounterRemovedWhileExiled", "EntersTransformed", "BecomesCrewed", "BecomesRenowned", "IsReturnedToHand", "DealsCombatDamageToEnchantedPlayer", "AttacksEnchantedPlayer", "AttacksThePlayerWithTheMostLife", "AttacksTheMonarch", "IsReturnedToYourHandFromTheBattlefield", "IsReturnedToAPlayersHand",
        "IsPutIntoAGraveyardFromAnywhereOtherThanTheBattlefield", "PutIntoAnOpponentsGraveyardFromTheirLibrary", "PutIntoExile", "EntersWithoutBeingPlayed", "Mentors", "ExiledFromYourGraveyard", "DealsDamageToACreatureOrOpponent", "PutIntoAGraveyardFromAnywhere", "IsReturnedToYourHand", "Evolves", "Trains", "EnlistsACreature", "Fights", "DealsDamageToOneOrMoreCreatures", "DealsCombatDamageToOneOrMoreBlockingCreatures", "BecomesSaddled", "BlocksTwoOrMoreCreatures", "DealsNoncombatDamageToAnOpponent", "ExiledFromGraveyardsOrTheBattlefield", "ControlLost", "Played", "ControlGained", "EntersOrTransforms", "Transforms", "TransformsInto", "EntersUntapped", "EntersFromAGraveyard", "EntersFromYourGraveyard", "EntersFromYourHand", "EntersFromExile", "BecomesTappedToPayATeamworkCost", "ExploitsACreature", "Mutates", "BecomesAttached", "BecomesUnattached", "Dies", "IsPutIntoAGraveyardFromTheBattlefield", "IsPutIntoAGraveyardFromAnywhere",
        "IsPutIntoAGraveyard", "LeavesTheBattlefield", "LeavesTheBattlefieldWithoutDying", "IsPutIntoExileFromTheBattlefield", "Attacks", "AttacksOrBlocks",
        "BecomesTappedNotToAttack", "PlayPermissionUsed", "AttacksAPlayerNoOtherDoes", "AttacksAnOpponentOrTheirPlaneswalker", "ExiledFromAnOpponentsLibraryByYou", "EntersFromExile", "DealsExcessCombatDamageToACreature", "CrewsAVehicle", "SaddlesAMount", "PutIntoALibrary", "PutIntoYourGraveyardFromHandOrLibrary", "ExiledFromYourLibrary", "PutIntoAGraveyardFromALibrary", "AttacksAlone", "AttacksAPlayerAlone", "AttacksYou", "AttacksAnOpponent", "AttacksAPlayer", "AttacksYouOrAPlaneswalkerYouControl", "AttacksAPlaneswalker", "AttacksABattle", "PutIntoYourGraveyardFromAnywhere", "PutIntoYourGraveyardFromYourLibrary", "PutIntoAnOpponentsGraveyardFromAnywhere", "DealsCombatDamageToAPlayerOrBattle", "AttacksAndIsntBlocked", "BecomesMonstrous", "Blocks", "BlocksOrBecomesBlocked", "BlocksACreature", "BecomesBlocked", "BecomesTapped", "IsExiledWithThis",
        "BecomesUntapped", "IsTurnedFaceDown", "LeavesExile", "ManaAbilityResolves", "DealsCombatDamageToAPlayer", "DealsCombatDamageToAPlayerOrPlaneswalker", "DealsCombatDamageToAnOpponent", "DealsCombatDamageToOneOfYourOpponents", "DealsCombatDamageToYou",
        "EntersFromAnywhereButHand", "CausesYouToLoseLife", "DealsDamageToOneOrMore", "ExiledFromYourHandOrByYou", "DealsCombatDamage", "DealsDamage", "DealsDamageToAPlayer", "DealsDamageToAnOpponent", "DealsDamageToAnOpponentOrBattle", "DealsDamageToACreature", "DealsDamageToYou", "CausesYouToGainLife",
        "EnteringCausesItsTrigger", "DealsDamageToAPlayerOrPlaneswalker", "DealtCombatDamageToAPlayer", "DealtCombatDamage", "IsMilled", "IsDealtDamage", "IsDealtCombatDamage", "IsDealtNoncombatDamage", "IsDealtExcessDamage", "IsDealtExcessNoncombatDamage", "Cast", "Discarded", "CountersPut", "Enters", "BecomesTarget", "Die", "LeaveTheBattlefield", "Countered", "IsTappedForMana", "IsTurnedFaceUp", "SacrificedForEmerge", "ExiledFromBattlefieldWhileCrafting", "TriggeredByPermanentEntering", "AttackingCausesItsTrigger", "BecomesTappedOrNonTapAbilityActivated",
        "DealsCombatDamageToACreature", "LeaveYourGraveyard", "LeavesYourGraveyard", "LeaveAnOpponentsGraveyard", "PutIntoYourHandFromYourGraveyard", "Destroyed", "IsDestroyed", "Sacrificed", "IsSacrificed",
        "CumulativeUpkeepPaid", "CumulativeUpkeepNotPaid", Triggers.AddsManaOfTheChosenColor, Triggers.IsTappedForColorlessMana,
    ];

    static readonly HashSet<string> _qualifierVocabularies =
    [
        "CardType", "CreatureType", "LandType", "PermanentSubtype", "PlaneswalkerType", "ArtifactType", "EnchantmentType", "SpellSubtype", "PrintedSubtype", "Supertype", "ManaColor",
        "ColorCount", "ManaSpentColor", "Colorfulness", "ManaValueParity", "TapState", "CardState", "CardOwnership", "CombatState", "TargetingOnly", nameof(ObjectKind), "Distinction", "Keyword", "AttachedBy", "Kind", "Position", "Provenance", "DelvedBy", "TokenWord", "CounterKind", "PlayerIdentity", "CardGroup", "CountSuffix", "Manner", "AbilitiesWord",
        "LeftoverCards", "AffectedThisWay", "BattlefieldScope", "TargetPlayerProviso", "DamageHistory", "ThisWayAction", "CastFrom", "SpellOrdinal", "SpellStatus", "SpellTurnScope", "LandProduction", "SpellCountPeriod", "AbilityCategory", "FromAmongCards", "AbilityPresence", "CardHistory", "Payable",
    ];

    /// <summary>The ways of casting the engine records on a spell (Casting.CastFace), which "if this spell was cast using …" reads.</summary>
    static readonly HashSet<string> _castOptions =
    [
        "Cast", "Kicked", "AdditionalCost", "AdditionalCostPaid", "Bargained", "Madness", "Foretell", "Surge", "Spectacle", "Sneak", "Mayhem", "Warped", "Emerged", "Prowl", "Freerunning", "WebSlinging", "Teamwork", "Casualty", "Conspired", "Flashback", "Buyback", "Offspring", "ManaFromTreasure", "ManaFromArtifact", "Alternative", "Escaped", "Embalmed",
    ];

    static readonly HashSet<string> _kindVocabularies =
    [
        nameof(ObjectKind), "ChosenSector", "CardGroup", "TokenWord", "PlayerIdentity", "ManaColor", "Colorfulness", "TapState", "CombatState", "RetargetedObject", "CopiedSpell", "SourceNoun", "StackAbilityKind", "StackObjectKind", "CreatureTypeGroup", "CardAspectWord", "CardAspect", "ManaValueParity", "CardType", "CreatureType", "ColorAndCreatureType", "LandType", "PermanentSubtype", "PlaneswalkerType", "ArtifactType", "EnchantmentType", "SpellSubtype", "Supertype", "PermanentKind", nameof(ChosenCharacteristic), "TypeDesignation", "TarkirFaction", "OptionWord", "ColorRelation", "Option",
    ];

    /// <summary>
    /// A permanent's line that is an effect with no trigger or cost does something only as a static ability or where the
    /// engine reads it (as the permanent enters, a permission); otherwise it's lowered but never run.
    /// </summary>
    public static IEnumerable<string> OnPermanent(CardRules card, LineRules line)
    {
        if (card.Types?.Contains("Instant") == true || card.Types?.Contains("Sorcery") == true)
            yield break;
        if (line.Abilities is not [var first, ..] || CardDefinition.Unwrap(first) is not EffectLine effectLine)
            yield break;
        // Folded into a static or keyword ability before CardDefinition runs (Colfenor's Plans, Hand of Vecna).
        if (CardDefinition.FoldSpecialEffectLines([effectLine]).FirstOrDefault() is not EffectLine)
            yield break;
        // "When you sacrifice this aura, search …, then shuffle": a triggered ability (CardDefinition.FoldDelayedTrigger).
        if (CardDefinition.FoldDelayedTrigger(effectLine) is TriggeredAbility)
            yield break;
        var parts = CardDefinition.AsStatics(effectLine).ToList();
        if (parts.All(x => x is StaticAbility || x is ReplacementAbility { Effect: EntersBattlefield } || x is ReplacementAbility { Effect: LetVariable shielding } && (Game.StatedShield(shielding) is not null || Game.StatedModifier(shielding))
            || x is ReplacementAbility { Effect: Replacement } && Game.BeforeAction(effectLine.Effect) is not null))
        {
            foreach (var statics in parts.OfType<StaticAbility>())
                if (!IsStaticHandled(Characteristics.WithoutPhase(statics.Effect)) && !FreeOnYourTurn(statics.Effect))
                    yield return $"StaticAbility[{statics.Effect.GetType().Name}]";
            yield break;
        }
        var read = effectLine.Effect switch
        {
            // "If a spell or ability an opponent controls causes you to discard this card, put it onto the battlefield instead": read as it is discarded (Game.Discard).
            Conditional when Game.DiscardedOnto(effectLine) is not null => true,
            // "If a spell or ability an opponent controls causes you to discard a card, you may … put it on top of your library instead": likewise.
            Conditional when Game.DiscardedToLibrary(effectLine) || Game.DiscardedToLibraryByAnEffect(effectLine) => true,
            Conditional { Then: EntersBattlefield or LetVariable { Effect: EntersBattlefield { Objects: null or Self, If: null, With.Count: > 0 } }, Else: null } => true,
            // "If it's neither day nor night, it becomes day as this creature enters": done as it enters (Game.EntryReplacements).
            Conditional { If: MTGRulesIR.Model.DayNight, Then: SetDayNight, Else: null } => true,
            LetVariable { Effect: EntersBattlefield { Objects: null or Self, If: null, With.Count: > 0 } } => true,
            // "This spell costs {x} less to cast, where x is …": read where the spell's cost is (Game.CostToCast).
            CostModification { Spells: Self } or LetVariable { Effect: CostModification { Spells: Self } } => true,
            // "If you have 3 or less life, this spell costs {6} less to cast": likewise, under its condition.
            Conditional { Then: CostModification { Spells: Self } or LetVariable { Effect: CostModification { Spells: Self } }, Else: null } => true,
            // "During turns other than yours, spells you cast cost {1} less to cast": read where the spell's cost is, with its turn.
            Lasting { Effect: CostModification, Duration: DuringPhase } => true,
            BecomeCopy { Verb: "EntersAs" } or Optional { Effect: BecomeCopy { Verb: "EntersAs" or "EntersTappedAs" } } => true,
            Conditional { Then: Optional { Effect: BecomeCopy { Verb: "EntersAs" } }, Else: null } => true,
            Optional { Effect: AsEventHappens { When: ObjectEvent { Subject: Self or null, Events: ["EntersTheBattlefield" or "Enters"] } } } => true,
            Sequence copyThenGains when Game.EntersAsCopyThenGains(copyThenGains) => true,
            CantBeTargeted { Objects: Self } => true,
            // Looking at hidden cards changes nothing in the game (the engine keeps no secrets from its agents).
            Optional { Effect: LookAt } or LookAt => true,
            // "You may cast spells from your hand without paying their mana costs", "any player may cast creature spells … without paying
            // their mana costs and as though they had flash": read where casts are offered (Game.FreeCastGrant).
            Optional { Effect: PlayCard or Sequence } when Game.FreeCastPermission(effectLine) is not null => true,
            // "You may reveal this card from your opening hand. If you do, …": read as the game starts (Game.OpeningHands).
            Optional { Effect: Reveal { What: Self } } => true,
            Conditional { If: OutcomeCondition { Result: "Did" }, Then: Delayed, Else: null } => true,
            // "You may exert this creature as it attacks": asked as attackers are declared (Game.AsTheyAttack); its "when you do" follows as a trigger.
            Optional { Effect: AsEventHappens { When: ObjectEvent { Subject: Self or null, Events: ["Attacks"] } } } => true,
            // "If this creature hasn't been exerted this turn, you may exert it as it attacks": likewise, under its condition.
            Conditional { Else: null, Then: Optional { Effect: AsEventHappens { When: ObjectEvent { Subject: Self or null, Events: ["Attacks"] } } } } => true,
            // "As this permanent transforms into Curse of Leeches, attach it to a player": read as it transforms (Game.Transform).
            AttachToPlayerAsTransforms => true,
            // "As this creature transforms into Olag, it becomes a copy of …": likewise, the effect done then.
            AsThisTransforms => true,
            // "Casualty x. the copy isn't legendary and has starting loyalty x": read where casualty copies the spell (SpellKeywords).
            CasualtyCopy => true,
            // "If this enchantment leaves the battlefield, this effect continues until end of turn" (Game.MoveToZone).
            LingersUntilEndOfTurn => true,
            _ => false,
        };
        if (!read)
            yield return $"EffectLine.OnPermanent[{Describe(effectLine.Effect)}]";
    }

    /// <summary>
    /// "Spend this mana only to …" is kept for the mana ability it follows, or the mana added just before it in an
    /// effect; elsewhere it isn't tied to any mana.
    /// </summary>
    public static IEnumerable<string> PoolRestrictions(LineRules line)
    {
        var abilities = line.Abilities.Select(CardDefinition.Unwrap).ToList();
        for (var i = 0; i < abilities.Count; i++)
        {
            var restrictions = MTGRulesIR.Lowering.NodeWalker.Nodes(abilities[i]).OfType<ManaRestriction>().ToList();
            if (restrictions.Count == 0)
                continue;
            // After an ability that adds mana (a mana ability of the card's own or one it grants, a trigger, a loyalty ability,
            // a spell's step: CardDefinition.FoldManaRestrictions ties it to that mana), after a powerstone's reminder text (the
            // token carries it), or right after adding mana in a sequence ("add {r}{r}{r}. spend this mana only to …").
            static bool MakesMana(IrNode node) => MTGRulesIR.Lowering.NodeWalker.Nodes(node).Any(x => x is AddMana or AddNotedMana || x is TokenSpec { Predefined: "Powerstone" or "Vibranium" });
            // Or among a token's own abilities, after its mana ability (Commodore Guff's wizard).
            var inside = MTGRulesIR.Lowering.NodeWalker.Nodes(abilities[i]).ToList();
            var kept = abilities[i] is StaticAbility { Effect: ManaRestriction } or SpellAbility { Effect: ManaRestriction } && i > 0 && MakesMana(abilities[i - 1])
                || restrictions.Count == inside.OfType<Sequence>().Sum(s => s.Steps.Zip(s.Steps.Skip(1)).Count(p => MakesMana(p.First) && p.Second is ManaRestriction))
                    + inside.OfType<TokenSpec>().Sum(t => t.Abilities is { } own ? own.Zip(own.Skip(1)).Count(p => MakesMana(p.First) && p.Second is StaticAbility { Effect: ManaRestriction }) : 0);
            if (!kept)
                yield return "ManaRestriction.PoolMana";
        }
    }

    static string Describe(Effect effect) =>
        effect switch
        {
            Optional optional => "Optional." + optional.Effect?.GetType().Name,
            Conditional conditional => "Conditional." + conditional.Then?.GetType().Name,
            LetVariable let => "LetVariable." + let.Effect?.GetType().Name,
            _ => effect?.GetType().Name,
        };

    /// <summary>The names of the nodes under <paramref name="root"/> (itself included) that the interpreter can't handle.</summary>
    public static IEnumerable<string> Unsupported(IrNode root)
    {
        // "If an opponent cast a red spell this turn, you may pay {w} rather than pay this spell's mana cost" is an alternative cost with a condition.
        if ((root is LabeledAbility { Ability: { } labeled } ? labeled : root as Ability) is { } offering && CardDefinition.OfferedAlternative(offering) is { } offered)
            root = offered;
        var replaced = new HashSet<IrNode>(ReferenceEqualityComparer.Instance);
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is Replacement replacement && Game.DamageReplacement(replacement) is not null)
                replaced.Add(replacement.Instead is Sequence { Steps: [var first, ..] } ? first : replacement.Instead);
        // A permanent's own damage replacement with an x, a threshold or a half ("prevent x of that damage, where x is …",
        // "if a source would deal 3 or less damage", "prevent half that damage, rounded up"): read as its shield (Game.ReplacementShields).
        var ownEffect = (root is Ability own ? CardDefinition.Unwrap(own) : null) switch
        {
            ReplacementAbility replaces => replaces.Effect,
            StaticAbility statics => statics.Effect,
            EffectLine line => line.Effect,
            _ => null,
        };
        // "Instead it deals that much damage plus x, where x is …": the modifier with its x (Game.Modify).
        if (ownEffect is LetVariable { Effect: Replacement scaled } scaling && Game.StatedModifier(scaling))
        {
            replaced.Add(ownEffect);
            replaced.Add(scaled);
        }
        // "If a creature you control would connive, instead you draw a card, then that creature connives" (Game.BeforeActing).
        if (ownEffect is not null && Game.BeforeAction(ownEffect) is { } before)
        {
            replaced.Add(before);
            replaced.Add(before.Would);
        }
        if (ownEffect is not null && Game.StatedShield(ownEffect) is not null)
        {
            var shielding = (Replacement)(ownEffect is LetVariable let ? let.Effect : ownEffect);
            replaced.Add(ownEffect);
            replaced.Add(shielding);
            replaced.Add(shielding.Instead);
            if (shielding.Instead is Optional { Effect: { } mayPrevent })
                replaced.Add(mayPrevent);
        }
        // An event inside a history condition ("if a creature entered this turn") is read by History, not matched as a trigger.
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is Happened { Event: ObjectEvent historical } happened && HappenedHandled(happened))
                replaced.Add(historical);
            else if (node is Happened { Event: EitherEvent eitherHistorical } eitherHappened && HappenedHandled(eitherHappened))
                foreach (var member in eitherHistorical.Events)
                    replaced.Add(member);
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is NoMaximumHandSize { Duration: RestOfGame forever })
                replaced.Add(forever);
            // "For the rest of the game, at the beginning of each player's upkeep, …": a delayed trigger that never expires (Interpreter Lasting Delayed).
            else if (node is Lasting { Effect: Delayed, Duration: RestOfGame foreverTriggered })
                replaced.Add(foreverTriggered);
            // "That enchantment gains 'cumulative upkeep {1}'": an ability granted with no end (Interpreter Lasting, until -1).
            else if (node is Lasting { Effect: GrantAbility, Duration: RestOfGame foreverGranted })
                replaced.Add(foreverGranted);
            // "As long as …, you may pay {0} rather than pay the equip cost of the first equip ability you activate each turn" (Game.FirstEquipFree).
            else if (node is AlternativeCostOffer { Alternative: { Replaces: "Equip", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } } freeEquip)
                replaced.Add(freeEquip);
            // "… the cycling cost of the first card you cycle each turn", "… the power-up cost of the first power-up ability you activate …".
            else if (node is AlternativeCostOffer { Alternative: { Replaces: "FirstCycling" or "FirstForetelling" or "PowerUp", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } } freeFirst)
                replaced.Add(freeFirst);
            // "As long as you have seven or more cards in hand, you may pay {0} rather than pay cycling costs" (Game.CostsAsPaid).
            else if (node is AlternativeCostOffer { Alternative: { Replaces: "Cycling", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } } freeCycling)
                replaced.Add(freeCycling);
            // "Rather than pay the mana cost of the next spell you cast this turn, you may pay life …" (Game.NextSpellCosts).
            else if (node is AlternativeCostOffer { Alternative: { Replaces: "Mana", If: null, Additional: null, Cost: PayLife or PayMana, Spells: ObjectSelector { Filter.Qualifiers: { } nextWords } } } nextOffer
                && nextWords.Any(q => q is { Vocabulary: "SpellOrdinal", Quality: "Next" }))
                replaced.Add(nextOffer);
            // "You may pay {x} rather than pay the mana cost for samurai spells you cast, where x is that spell's mana value" (Kentaro).
            else if (node is LetVariable { Definition: CharacteristicOf { Characteristic: "ManaValue" }, Effect: AlternativeCostOffer { Alternative: { Cost: PayMana { Symbols: ["{x}"] }, Replaces: "Mana", Spells: ObjectSelector } } altOffer })
                replaced.Add(altOffer);
        // "As this creature enters or is turned face up": read as it enters (Game.EntryReplacements) and as it's turned up (Game.TurnFaceUp), not matched as a trigger.
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is AsEventHappens { When: ObjectEvent { Subject: null or Self, Events: ["EntersOrIsTurnedFaceUp"] } asFaceUp })
                replaced.Add(asFaceUp);
        // "Until your next turn, you may play those cards", "you may cast that card for as long as it remains exiled": a permission an effect gives as it resolves (Game.GrantPlay).
        if (root is not Ability wrapped || CardDefinition.Unwrap(wrapped) is not (StaticAbility or EffectLine))
            foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
                if (node is MayPlayFrom granted && Game.PlayFromGranted(granted))
                    replaced.Add(granted);
        // "Whenever a player activates an ability that isn't a mana ability", "a loyalty ability": the ability's kind is read by the trigger.
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is PlayerAction { Action: "Activate", What: ObjectSelector { Filter.Qualifiers: { } kinds } })
                foreach (var kind in kinds.Where(q => q.Vocabulary == "AbilityKindWord"))
                    replaced.Add(kind);
            else if (node is CantPlay { Verb: "Activate", What: ObjectSelector { Filter: { Qualifiers: { } cantKinds, With: [Related { Relation: Relation.AbilityOf }] } } })
                foreach (var kind in cantKinds.Where(q => q.Vocabulary == "AbilityKindWord"))
                    replaced.Add(kind);
        // "More cards in hand than each opponent", "more lands than you": the comparison is read with the condition it belongs to.
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is HandSize { ComparedTo: { } handComparison })
                replaced.Add(handComparison);
            else if (node is CompareControl { ComparedTo: { } controlComparison })
                replaced.Add(controlComparison);
        // "As an additional cost to cast this spell, you may waterbend {4}": the keyword action is the cost's payment (KeywordAbilities.CostOf).
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is AdditionalCost { Cost: ActionCost { Action: Optional { Effect: KeywordAction { Actions: [{ Keyword: "Waterbend", Cost: PayMana }], Objects: null } bent } } })
                replaced.Add(bent);
        // "Equip abilities you activate cost {2} less to activate": who activates and the ability's kind are read with the cost (Game.ActivationCost).
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
        {
            var abilities = node switch
            {
                CostModification { Action: "Activate", Spells: ObjectSelector { Filter: { } activated } named } when Game.ReadsActivationFilter(named) => activated,
                ActivateTwice { Abilities: ObjectSelector { Filter: { } twiceFilter } } twice when Game.TwiceRead(twice) => twiceFilter,
                // "Flashback costs you pay cost {2} less": who pays and the keyword are read with the cost (Game.KeywordCostChange).
                CostModification { Spells: ObjectSelector { Filter: { } paid } } keywordCost when Game.KeywordCostRead(keywordCost) => paid,
                _ => null,
            };
            if (abilities is null)
                continue;
            if (abilities.Controller is { } activator)
                replaced.Add(activator);
            foreach (var qualifier in abilities.Qualifiers ?? [])
                replaced.Add(qualifier);
        }
        // "Whenever you put one or more counters on a permanent": counters of any kind, read by the trigger.
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is EffectEvent { Effect: PutCounters { Counters.Kind: null } ofAnyKind })
                replaced.Add(ofAnyKind);
            // "You may cast creature spells from your graveyard using their sneak abilities": the sneak the cards have there (Game.SneakActions).
            else if (node is MayPlayFrom { Using: KeywordCost sneaking } sneak && Game.SneakFromGraveyard(sneak))
                replaced.Add(sneaking);
            // "Whenever you foretell a card": the special action, seen as it's taken (Game.Foretell), not a keyword action done.
            else if (node is EffectEvent { Effect: KeywordAction { Actions: [{ Keyword: "Foretell" }], Objects: null } foretold })
                replaced.Add(foretold);
        // "Unless its controller has this deal 5 damage to them": the damage is the payment (Interpreter UnlessPaid).
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is UnlessPaid { Payment: { Cost: ActionCost { Action: DealDamage { Portions: [{ To: null or Reference }] } } damage } taken })
            {
                replaced.Add(taken);
                replaced.Add(damage);
            }
        // "You may spend mana as though it were mana of any color" with nothing it's for: the standing rule of a permanent (Game.SpendsAsAny).
        if ((root is Ability stated0 ? CardDefinition.AsStatic(CardDefinition.Unwrap(stated0)) : null) is StaticAbility { Effect: SpendManaAsThough { For: null or { Count: 0 } } everything } && Game.SpendRuleRead(everything))
            replaced.Add(everything);
        // "Until end of turn, you may spend white mana as though it were mana of any color": held for the turn (Interpreter, Game.ColorSubstitutions).
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is Lasting { Effect: SpendManaAsThough { For: null or { Count: 0 }, Spent: { } heldSpent } held, Duration: ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" } }
                && Colors.OfName(heldSpent) is not null && Game.SpendRuleRead(held))
                replaced.Add(held);
        var standing = (root is Ability ability ? CardDefinition.Unwrap(ability) : null) switch
        {
            ReplacementAbility { Effect: Replacement stated } => stated,
            StaticAbility { Effect: Replacement stated } => stated,
            _ => null,
        };
        // A permanent's own standing replacement (life gained, counters put, tokens created, its entry price) is read where the event happens (Game.Standing, Game.PaysEntryPrice).
        void Read(Replacement standing)
        {
            replaced.Add(standing);
            replaced.Add(standing.Would);
            // "One or more counters", "that many plus one of each of those kinds of counters": the kind is the counters' own.
            if (standing.Would is WouldHappen { What: { } what })
                replaced.Add(what);
            replaced.Add(standing.Instead is Instead { Effect: { } inner } ? inner : standing.Instead);
            if (standing.Instead is Sequence { Steps: [Instead { Effect: { } first }, ..] })
                replaced.Add(first);
            else if (standing.Instead is Sequence { Steps: [{ } bare, ..] })
                replaced.Add(bare);
        }
        // ("If you would gain life while you have 5 or less life": under its static's condition, which Game.Standing evaluates.)
        if (standing is not null && (Game.IsStandingReplacement(standing) || Game.EntryPrice(standing) is not null))
            Read(standing);
        // "Until end of turn, if one or more tokens would be created under your control, …": the same, set up by an effect for the turn (Interpreter Replacement).
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is Lasting { Effect: Replacement { Duration: null } forTheTurn, Duration: ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" } } && Game.IsStandingReplacement(forTheTurn))
                Read(forTheTurn);
        // A token with one of its own ("if enchanted player would lose life, they lose twice that much life instead"): read from the token as from any permanent.
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is TokenSpec { Abilities: { } tokens })
                foreach (var tokenOwn in tokens.OfType<ReplacementAbility>())
                    if (tokenOwn.Effect is Replacement tokenStanding && Game.IsStandingReplacement(tokenStanding))
                        Read(tokenStanding);
        // "Unless its controller pays {2} plus an additional {1} for each faerie you control": the further payment is added where the first is asked (Interpreter UnlessPaid).
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is UnlessPaid { Payment: { Cost: PayMana, PerEach: null, Plus: null, More: { Cost: PayMana, PerEach: not null, Plus: null, More: null } } withMore })
                replaced.Add(withMore);
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (!replaced.Contains(node) && Problem(node) is { } problem)
                yield return problem;
        // "Untapped lands they controlled at the beginning of this turn" is read only where it's counted (Quantities CountOf);
        // anywhere else the qualifier would match everything.
        var countedAtStart = new HashSet<IrNode>(ReferenceEqualityComparer.Instance);
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is CountOf { Of: ObjectSelector { Filter.Qualifiers: { } counted } })
                countedAtStart.UnionWith(counted.Where(q => q is { Vocabulary: "History", Quality: "AtBeginningOfTurn" }));
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is Qualifier { Vocabulary: "History", Quality: "AtBeginningOfTurn" } && !countedAtStart.Contains(node))
                yield return "Qualifier[History.AtBeginningOfTurn]";
        // A damage modifier with a threshold ("if a source would deal 4 or more damage …") is read from permanents' abilities, not set up by effects.
        foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(root))
            if (node is Replacement modifier && !ReferenceEquals(modifier, standing) && Game.DamageReplacement(modifier) is null && Game.ZoneReplacementOf(modifier) is null && Game.DamageModifier(modifier) is { Threshold: not null })
                yield return "Replacement.DamageModifier.Temporary";
    }

    static string Problem(IrNode node)
    {
        var type = node.GetType();
        var name = type.Name;

        switch (node)
        {
            case Ability when !_abilities.Contains(type):
                return name;
            case Effect when !_effects.Contains(type):
                return name;
            case Selector when !_selectors.Contains(type):
                return name;
            case Quantity when !_quantities.Contains(type):
                return name;
            case Condition when !_conditions.Contains(type):
                return name;
            case Event when !_events.Contains(type):
                return name;
            case Cost when !_costs.Contains(type):
                return name;
            case Predicate when !_predicates.Contains(type):
                return name;
            case Duration when !_durations.Contains(type):
                return name;
            case Token when type != typeof(TokenSpec) && type != typeof(TokenCopy) && type != typeof(ThoseTokens):
                return name;
            case ManaOption when type != typeof(ManaAmount) && type != typeof(ManaChoice):
                return name;
            case Ability or Effect or Selector or Quantity or Condition or Event or Cost or Predicate or Duration or Token or ManaOption:
                break;
            case not null when !_other.Contains(type):
                return name;
        }

        return node switch
        {
            Pump { Duration: { } duration } when !Keeps(duration) && duration is not UntilPhase { Phase.Phase: "EndOfCombatStep" } => $"Pump.Duration[{Describe(duration)}]",
            Animate { Duration: { } duration } when !Keeps(duration) && duration is not UntilPhase { Phase.Phase: "EndOfCombatStep" } => $"Animate.Duration[{Describe(duration)}]",
            Animate { Transforms: true } => "Animate.Transforms",
            ObjectSelector { Quantifier: Quantifier.Count, Count: null } => "ObjectSelector.Count",
            Special { Kind: not ("X" or "YourInstantsAndSorceriesCastBeforeIt" or "RollsOfTenOrMore" or "CreaturesThatCrewedIt" or "AssassinsThatCrewedIt" or "CardsEverExiledWithThis" or "GreatestManaValueNotedThisTurn" or "LifePaidToActivate" or "SacrificedToActivate" or "OneOfEachKindNotThere" or "OneMoreThanInstantsAndSorceriesCastBeforeIt" or "EnergyPaidOrLostThisTurn" or "TimesSquadPaid" or "BlackManaSymbols" or "SpellsCastFromElsewhereThisTurn" or "GreatestPowerAsCast" or "GreatestDamageThisTurn" or "EmergeSacrificeToughness" or "CardsPutIntoHandThisWay" or "PlayersYouAttackedThisCombat" or "PlayersBeingAttacked" or "CardsPutIntoYourGraveyardFromHandOrLibraryThisTurn" or "TimesModesChosenForThatSpell" or "ThatMany" or "ThatMuch" or "ThatNumber" or "All" or "AnyNumber" or "OneOrMore" or "TwoOrMore" or "ThreeOrMore" or "FourOrMore" or "FiveOrMore" or "OneOrTwo" or "OneTwoOrThree" or "TheDifference" or "TwiceThatMany" or "TwiceX" or "AsManyTimesAsChosen" or "TimesKicked" or "TimesAdditionalCostPaid" or "ManaValueOfCraftMaterials" or "TotalPowerOfCraftMaterials" or "TimesMutated" or "DamageDealtToThisThisTurn" or "TimesRegeneratedThisTurn" or "EvenDieRolls" or "OddDieRolls" or "SixesRolled" or "RollsOfFourOrMore" or "RollsOfSixOrMore" or "PowerExiledThisWayYouControlled" or "TimesActivatedThisTurn" or "StartingLifeTotal" or "HighestAmongPlayers" or "MostByAPlayer" or "ThatManyPlusOne" or "XPlusOne" or "XPlusTwo" or "Once" or "AnyNumberOfTimes" or "HighestAmongOpponents" or "MostCardsInAnOpponentsHand" or "XPlusThree" or "XMinusOne" or "LowestAmongPlayers" or "FlipsWon" or "FlipsLost" or "TimesRingTempted" or "TimesResolvedThisTurn" or "ChosenNumber" or "AmountPaidAsEntered" or "CreaturesExiledFromOpponentsThisTurn" or "TimesCountersPutOnItThisTurn" or "TimesPlusOneCountersPutOnItThisTurn" or "CardsInYourHandAtTurnStart" or "TotalToxicValue" or "DifferentlyNamedDungeonsCompleted" or "CardTypesSharedWithExiled" or "LastDieRoll" or "CardsInYourStartingDeck" or "GuessesAndPilesThisTurn" or "OtherDieRoll" or "PowerDifferenceOfChosen" or "ChosenTypeArtifactCreatureOrLand" or "AllExceptOneOfEachColorNonland" or "OpponentsWhoControlledAffected") } special => $"Special.{special.Kind}",
            Term { Vocabulary: "CardAspectWord" } aspect when aspect.Value is not ("Nonbasic" or "NonbasicLandType" or "Token" or TypeChange.AllCreatureTypes) => $"Term[CardAspectWord.{aspect.Value}]",
            Variable { Name: not ("X" or "x") } variable => $"Variable.{variable.Name}",
            ObjectEvent objectEvent when objectEvent.Events.All(x => !_objectEvents.Contains(x)) => $"ObjectEvent.{objectEvent.Events.FirstOrDefault()}",
            ObjectEvent { By: not null } byEvent when byEvent.Events.Any(x => x is not ("BecomesTarget" or "Discarded")) || !Triggers.TargetedByKinds.Contains(byEvent.By) => "ObjectEvent.By",
            PhaseEvent phase when Conditions.StepOf(phase.At.Phase) is null && phase.At.Phase != "Turn" => $"PhaseEvent.{phase.At.Phase}",
            TriggeredAbility { Trigger: PlayerAction { Action: "AttackedWith" or "Activate" or "ActivateInYourGraveyard" or "SearchedLibrary" } or PlayerAction { Action: "Sacrifice", What: null or ObjectSelector } } => null,
            TriggeredAbility { Trigger: (PlayerAction and not PlayerAction { Action: "Discard" or "Exile" or "Reveal", FromHand: false } and not PlayerAction { Action: "Activate" } and not PlayerAction { Action: "PayKeywordCost", What: Self }) or NamedEvent { Kind: not ("ClassBecomesLevel" or "LastCounterRemoved" or "UnlockThisDoor" or "DayNightChanged" or "RingTemptsYou" or "RingBearerChosen" or "YouBecomeTheMonarch" or "PlayersFinishVoting" or "FinalChapterTriggers" or "FinalChapterResolves") } and not NamedEvent { Kind: "Expend", Amount: Fixed } } trigger => $"TriggeredAbility[{trigger.Trigger.GetType().Name}]",
            // ("When you discard a nonland card this way", a spell's own, set up as it resolves: Triggers reads it as the discard it makes.)
            Delayed { When: (PlayerAction and not PlayerAction { Action: "Activate" } and not PlayerAction { Action: "Discard", FromHand: false }) or NamedEvent } delayed => $"Delayed[{delayed.When.GetType().Name}]",
            // "If … this way" of a player is asked of what players do and have done to them (Quantities): searching, and being dealt damage.
            WasAffectedThisWay { Object: PlayerSelector, Action: not ("SearchesLibrary" or "DealtDamage") } unasked => $"WasAffectedThisWay.{unasked.Action} (a player)",
            PreventDamage { Kind: not (null or "Combat" or "Noncombat" or "ByTargeting") } unprevented => $"PreventDamage.{unprevented.Kind}",
            PlayerEvent playerEvent when playerEvent.Event is not ("CausesOwnShuffle" or Game.Chance or "FacesADilemma" or "BecomesTheMonarch" or "AttacksYouAndIsntBlocked" or "PlaysALandOrCastsASpellNotFromHand" or "HasDamagePrevented" or "GainsLife" or "LosesLife" or "GainsOrLosesLife" or "IsDealtDamage" or "Attacks" or "AttacksAPlayer" or "AttacksYou" or "IsAttacked" or "AttacksOneOfYourOpponents" or "DiscardsACard" or "DiscardsOneOrMoreCards" or "CyclesOrDiscardsACard" or "CyclesACard" or "CyclesThisCard" or "DrawsFirstCardEachTurn" or "DrawsSecondCardEachTurn" or "DrawsFifthCardEachTurn" or "DrawsSecondCardDuringTheirTurn" or "CastsSecondSpellDuringTheirTurn" or "AttacksYouWithTwoOrMoreCreatures" or "DrawsFirstCardInDrawStep" or "ActivatesExhaustAbility" or "SacrificesAnotherPermanent" or "ScriesOrSurveils" or "CommitsACrime" or "CompletesADungeon" or "FullyUnlocksARoom" or "PlaysALand" or "PlaysALandOrCastsASpell" or "IsDealtNoncombatDamage" or "Surveils" or "CyclesAnotherCard" or "Scries" or "GetsEnergy" or "IsDealtCombatDamage" or "ShufflesLibrary" or "SearchesLibrary" or "DrawsThirdCardEachTurn" or "TurnsAPermanentFaceUp" or "PaysLife" or "Investigates" or "Bends" or "PutsASpellOrAbilityWithASingleTargetOntoTheStack" or "ChoosesOneOrMoreTargets" or "Waterbends" or "Earthbends" or "Firebends" or "Airbends" or "ManifestsDread" or "ClashesAndWins" or "ActivatesBoastAbility" or "GivesAGift" or "GainsControlOfAPermanentFromYou" or "SolvesACase" or "KicksASpell" or "RollsOneOrMoreDice" or "RollsANatural20" or "RollsTheHighestNaturalResult" or "ActivatesLoyaltyAbilityRemovingTwoOrMore" or "PutsCardsOnBottomWhileScrying" or "Discovers" or "InstantOrSorceryTargetingSingleCreatureDealsDamage" or "WinsACoinFlip" or "LosesACoinFlip") => $"PlayerEvent.{playerEvent.Event}",
            Qualifier { Vocabulary: "PermanentDesignation" } designation when !Filters.Designations.Contains(designation.Quality) => $"Qualifier[PermanentDesignation.{designation.Quality}]",
            Term { Vocabulary: "PermanentDesignation" } designation when !Filters.Designations.Contains(designation.Value) => $"Term[PermanentDesignation.{designation.Value}]",
            // "Each +1/+1 counter you've put on creatures this turn": counted from the turn's history (Quantities).
            Qualifier { Vocabulary: "History", Quality: "PutThisTurn" or "PlusOneCountersPutOnThisTurn" or "ControlledSinceBeginningOfTurn" or "ControlledSinceYourLastTurnBegan" or "DrawnThisTurn" or "ExiledThisTurn" or "PaidForItsAbilitiesThisTurn" or "SurveilledThisTurn" } => null,
            // "Untapped lands they controlled at the beginning of this turn": counted from the battlefield as the turn began (Quantities).
            Qualifier { Vocabulary: "History", Quality: "AtBeginningOfTurn" } => null,
            Qualifier qualifier when qualifier is not ({ Vocabulary: "PermanentDesignation" } or { Vocabulary: "AbilityWord", Quality: "PowerUp" }) && !_qualifierVocabularies.Contains(qualifier.Vocabulary ?? "") => $"Qualifier[{qualifier.Vocabulary}]",
            Qualifier { Vocabulary: "CardGroup", Quality: not ("Historic" or "Outlaw") } group => $"Qualifier[CardGroup.{group.Quality}]",
            Term { Vocabulary: "CardGroup", Value: not ("Historic" or "Outlaw") } group => $"Term[CardGroup.{group.Value}]",
            Qualifier { Vocabulary: "CountSuffix", Quality: not ("Other" or "OrMore") } suffix => $"Qualifier[CountSuffix.{suffix.Quality}]",
            Qualifier { Vocabulary: "AbilityPresence", Quality: not ("NoAbilities" or "AnotherActivatedAbility" or Filters.NonManaActivatedAbility or Filters.ManaAbility or Filters.TapActivatedAbility or Filters.AnyActivatedAbility) } presence => $"Qualifier[AbilityPresence.{presence.Quality}]",
            Qualifier { Vocabulary: "Manner", Quality: not ("AtRandom" or "RandomNumber") } manner => $"Qualifier[Manner.{manner.Quality}]",
            Qualifier { Vocabulary: "Distinction", Quality: not (nameof(Distinction.Other) or nameof(Distinction.NamedThis) or nameof(Distinction.WouldDestroyLandYouControl) or nameof(Distinction.OrTied) or nameof(Distinction.NotOnTheBattlefield) or nameof(Distinction.BeyondTheFirst)) } distinction => $"Qualifier[Distinction.{distinction.Quality}]",
            // ("Counter target spell if it would destroy a land you control", asked of the target: Equinox.)
            Term term when term.Vocabulary != "PermanentDesignation" && term is not { Vocabulary: "Distinction", Value: nameof(Distinction.WouldDestroyLandYouControl) } && term is not { Vocabulary: "CardHistory", Value: "ExploitedByThis" or GameObject.PutWithThis } && term is not { Vocabulary: "SetColor" or "AllColors", Value: "AllColors" } && !_kindVocabularies.Contains(term.Vocabulary ?? "") => $"Term[{term.Vocabulary}]",
            Related { Relation: not (Relation.SharesCreatureTypeWith or Relation.SharesColorWith or Relation.SharesNameWith or Relation.OtherThan or Relation.AttachedTo or Relation.Among or Relation.Is or Relation.On or Relation.ExiledWith or Relation.AbilityOf or Relation.InPartyOf or Relation.DealtDamageBy or Relation.HauntedBy or Relation.DevouredBy or Relation.HostOf or Relation.Convoked or Relation.CreatedWith or Relation.Above or Relation.DirectlyAbove or Relation.CouldEnchant or Relation.BandedWith or Relation.CrewedBy or Relation.UsedToCraft or Relation.SplicedOnto) } related => $"Related.{related.Relation}",
            Happened happened when !HappenedHandled(happened) => $"Happened[{happened.Event?.GetType().Name}{(happened.Event is NamedEvent named ? "." + named.Kind : "")}]",
            PayCost { Cost: ActionCost { Action: var paid } } when !Game.PayableActions.Contains(paid.GetType()) => $"PayCost[ActionCost.{paid.GetType().Name}]",
            // Any action paid as a cost, wherever it is (a keyword's "cumulative upkeep—…", "ward—…", a part of "… and …"):
            // one Game.ActionPayable can't judge is never paid.
            ActionCost actionCost when KeywordAbilities.CostOf(actionCost) is ActionCost { Action: var costAction } && !Game.PayableShape(costAction) && Game.UnlessTargeting(actionCost).Waived is null => $"ActionCost[{costAction.GetType().Name}]",
            // "Unless any opponent has you draw a card": the payer chooses, someone else acts; the payment is done by the payer (Interpreter UnlessPaid).
            UnlessPaid { Payment: { Player: PlayerSelector { Kind: not PlayerKind.You }, Cost: ActionCost { Action: var hadDone } } } when hadDone is not (DealDamage or Draw { Player: PlayerSelector { Kind: PlayerKind.You } }) && hadDone.GetType().GetProperty("Player")?.GetValue(hadDone) is PlayerSelector { Kind: PlayerKind.You } => "UnlessPaid.HasYouAct",
            // "Unless you waterbend {2}": a keyword cost is paid as the cost it stands for (KeywordAbilities.CostOf).
            PayCost pay when KeywordAbilities.CostOf(pay.Cost) is not (PayMana or PayLife or ActionCost or CompoundCost or CostChoice or PayManaCostOf or PayEnergy or PayAnyAmount { Resource: "Life" or "Mana" or "Energy" }) => $"PayCost[{pay.Cost?.GetType().Name}]",
            PayCost { Cost: CostChoice { Options: var choices } } when choices.Any(c => KeywordAbilities.CostOf(c) is not (PayMana or PayLife or ActionCost or CompoundCost)) => "PayCost[CostChoice.Option]",
            PayCost { Cost: CompoundCost { Parts: var parts } } when parts.Any(p => KeywordAbilities.CostOf(p) is not (PayMana or PayLife or ActionCost)) => "PayCost[CompoundCost.Part]",
            PayCost { Cost: PayMana mana } when mana.Symbols.Any(x => x.Contains('e', StringComparison.OrdinalIgnoreCase)) && !mana.Symbols.All(x => x.Equals("{e}", StringComparison.OrdinalIgnoreCase)) => "PayCost.Energy",
            // "Poison counters your opponents have": read where counters are counted (Quantities).
            Controlled { Relation: "Has", Player: PlayerSelector or Self } => null,
            Controlled { Relation: not ("Control" or "Own" or "BothOwnAndControl" or "ControlButDontOwn" or "OwnOrControl" or "Protect") } controlled => $"Controlled.{controlled.Relation}",
            ZoneRef zone when zone.Zone is null || zone.Zone.Split('/').Any(x => x != "OutsideTheGame" && !Enum.TryParse<Zone>(x, out _)) => $"ZoneRef.{zone.Zone}",
            ZoneRef { Position: not (null or "Top" or "Second" or "Third" or "Fourth" or "Fifth" or "SeventhFromTheTop" or "Bottom" or "TopOrBottom" or "TopOrBottomAsYouChoose" or "SecondFromTheTopOrBottom" or Game.BeneathTheTopX) } zone => $"ZoneRef.Position.{zone.Position}",
            CastDuring during when !Conditions.CastDuringSupported(during.Phase) => $"CastDuring.{during.Phase}",
            AdditionalTriggers { Event: not (null or "Entering" or "Dying" or "Attacking" or "DungeonRoom" or "EnteringOrLeaving" or "DealingCombatDamageToAPlayer" or "BeingDealtDamage" or "TurningFaceUp" or "CastingOrCopying" or "Drawing" or "GainingLife") } or AdditionalTriggers { Event: null, Cause: not null } => $"AdditionalTriggers.{((AdditionalTriggers)node).Event}",
            PlayerCant cant when !Game.BarredActions.Contains(cant.Action) => $"PlayerCant.{cant.Action}",
            ExchangeZones zones when Interpreter.ExchangedZone(zones.First) is null || Interpreter.ExchangedZone(zones.Second) is null => "ExchangeZones.Zone",
            PlayerCant { Duration: not (null or ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }) } barredFor when !Game.WhileThisRemains(barredFor.Duration) => $"PlayerCant.Duration[{Describe(barredFor.Duration)}]",
            HasDesignation { Designation: not ("MonarchAsTheTurnBegan" or "CitysBlessing" or "EnduringStory" or "Monarch" or "Initiative") } designation => $"HasDesignation.{designation.Designation}",
            MTGRulesIR.Model.ChoiceMade { Player: null, Choice: not ("GiftPromised" or "GiftNotPromised" or "EvidenceCollected" or "TributeNotPaid" or "TributePaid" or "RevealedCard") } made => $"ChoiceMade.{made.Choice}",
            // "Until this leaves the battlefield" is kept as a linked exile; other events aren't watched for.
            // Exiling "until" something other than this leaving the battlefield isn't linked to anything yet.
            Exile { Until: UntilEvent { Event: PlayerEvent { Event: "BecomesTheMonarch", Player: PlayerSelector { Kind: PlayerKind.AnyOpponent } } } } => null,
            Exile { Until: UntilEvent { Event: not ObjectEvent { Subject: Self or ObjectSelector { Quantifier: Quantifier.Target }, Events: ["LeavesTheBattlefield" or "LeaveTheBattlefield"] } } } => "Exile.Until",
            UntilEvent { Event: not (ObjectEvent or SpellCastEvent or PlayerEvent { Event: "BecomesTheMonarch" }) } => "UntilEvent",
            PutCounters { Counters.Kind: null, Counters.Count: not (null or Special { Kind: "All" }) } => "PutCounters.Kind",
            ManaChoice { Choice: not ("AnyColor" or "AnyOneColor" or "AnyOtherColor" or "AnyCombination" or "DifferentColors" or ManaPayment.AnyColorAmong or ManaPayment.ExiledCardsColors or ManaPayment.CommanderColorIdentity or ManaPayment.ItsColors or "TheChosenColor" or "ThatColor" or "AnyTypeProduced" or "AnyTypeCouldProduce" or "AnyColorCouldProduce" or "MilledCardColoredSymbols" or "ManaCostOf") } choice => $"ManaChoice.{choice.Choice}",
            ManaChoice { Choice: "ManaCostOf", Producer: null } => "ManaChoice.ManaCostOf.Producer",
            ManaChoice { Choice: "AnyTypeCouldProduce" or "AnyColorCouldProduce", Producer: null } => "ManaChoice.CouldProduce.Producer",
            Destroy { Manner: not (null or "CantBeRegenerated") } destroy when destroy is not { Manner: "AtRandom", Objects: ObjectSelector { Quantifier: Quantifier.Count } } => $"Destroy.{destroy.Manner}",
            Exile { Until: not (null or UntilThisLeaves or UntilEvent) } => "Exile.Until",
            CombatEncounterEvent encounter when !Triggers.EncounterKinds.Contains(encounter.Encounter) => $"CombatEncounterEvent.{encounter.Encounter}",
            RevealUntil { Until: not PlayerAction { What: ObjectSelector } } => "RevealUntil.Until",
            CantPlay { Verb: "Activate", OrActivate: AbilitiesOf } => null,
            CantPlay { Verb: "Activate", What: ObjectSelector { Filter.With: [Related { Relation: Relation.AbilityOf }] } } => null,
            CantPlay { Verb: not ("Cast" or "Play") } cantPlay => $"CantPlay.{cantPlay.Verb}",
            AbilitiesOf { Sources: not (null or ObjectSelector) } => "AbilitiesOf.Sources",
            Qualifier { Vocabulary: "TargetPlayerProviso", Quality: not ("AsYouActivate" or "IsTheirOpponent") } proviso => $"Qualifier[TargetPlayerProviso.{proviso.Quality}]",
            CopySpell { Except: not null } => "CopySpell.Except",
            Union { Members.Count: 0 } => "Union.Empty",
            Phasing { Duration: not (null or UntilThisLeaves) } => "Phasing.Duration",
            // "Simultaneously, all phased-out creatures phase in and all creatures with phasing phase out" (Game.PhaseInAndOut).
            Phasing { Direction: not ("In" or "Out" or "InAndOut") } or Phasing { Direction: "InAndOut", Duration: not null } => "Phasing.Direction",
            CantPhase { Direction: not ("In" or "Out") } => "CantPhase.Direction",
            CantPhase { Duration: { } duration } when !(Keeps(duration) || duration is UntilPhase { Phase.Phase: "Turn", Phase.Part: "End", Phase.Whose: PlayerSelector { Kind: PlayerKind.You } }) => $"CantPhase.Duration[{Describe(duration)}]",
            AssignsNoCombatDamage { Duration: not (ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }) } => "AssignsNoCombatDamage.Duration",
            ActedOn { Action: not ("DealtDamageBy" or "Fought" or "Cast" or "Drawn" or "Discarded" or "CycledOrDiscarded" or "Sacrificed" or "PutIntoAGraveyardFromTheBattlefield" or "PutIntoAGraveyardFromLibrary" or "PutIntoAGraveyardFromHandOrLibrary" or "PutIntoAGraveyardFromAnywhere" or "Descended" or "Attacked" or "ActivatedAbility" or "EnteredFromExile" or "Exiled") } or ActedOn { Span: not ("ThisTurn" or null) } => "ActedOn",
            DistinctCount { Aspect: not ("Color" or "Colors" or "ColorPair" or "ColorPairs" or "CardType" or "CardTypes" or "CreatureType" or "CreatureTypes" or "Name" or "Names" or "BasicLandTypes" or "BasicLandType" or "ManaValues" or "ManaValue" or "ManaCosts" or "ManaCost" or "PermanentTypes" or "PlaneswalkerTypes" or "Power" or "Powers" or "CounterKinds" or "CounterKind") } distinct => $"DistinctCount.{distinct.Aspect}",
            DistributeCounters { Among: not ObjectSelector } => "DistributeCounters.Untargeted",
            // The phases and steps Game.AddPhase can add.
            AdditionalPhase { Phase: not ("CombatPhase" or "Combat" or "Upkeep" or "UpkeepStep" or "BeginningPhase" or "MainPhase" or "Main" or "EndStep" or "End") } added => $"AdditionalPhase[{added.Phase}]",
            // A characteristic the engine can't read would compare as 0 (Filters.CharacteristicValue).
            CharacteristicCompared compared when !Filters.KnownCharacteristics.Contains(compared.Characteristic) || !Filters.KnownCharacteristics.Contains(compared.OtherCharacteristic ?? compared.Characteristic) =>
                $"CharacteristicCompared[{compared.Characteristic}/{compared.OtherCharacteristic}]",
            RelativeCharacteristic relative when !Filters.KnownCharacteristics.Contains(relative.Characteristic) => $"RelativeCharacteristic[{relative.Characteristic}]",
            ExtraLandPlays { EachTurn: false } oneTurn when !(oneTurn.Duration is null or ThisTurn && oneTurn.Count is Fixed or Variable) => "ExtraLandPlays.Duration",
            ExtraLandPlays { EachTurn: true, Count: not (Fixed or Special { Kind: "AnyNumber" }) } => "ExtraLandPlays.Count",
            GainControl { Duration: { } controlFor } when !Game.ControlDurationKept(controlFor) => $"GainControl.Duration[{Describe(controlFor)}]",
            // "Until this creature is turned face down": CopyLayer.UntilFaceDown.
            BecomeCopy { Duration: { } duration } when !Keeps(duration) && duration is not UntilEvent { Event: ObjectEvent { Subject: Self, Events: ["IsTurnedFaceDown"] } } => $"BecomeCopy.Duration[{Describe(duration)}]",
            CastAsThoughFlash { Extra: not null, Spells: not (null or Self) } => "CastAsThoughFlash.Extra",
            KeywordCostIsManaCost { Keyword: not ("Flashback" or "Harmonize" or "Plot") } keywordCost => $"KeywordCostIsManaCost.{keywordCost.Keyword}",
            Skip skip when skip.Event is not ("ThatDraw" or "ExtraTurn" or "AllCombatPhasesOfNextTurn") && (skip.Event is not (null or "ThisTurn") || skip.Phase?.Phase != "Turn" && Game.SkippableStep(skip.Phase?.Phase) is null && skip.Phase?.Phase is not ("MainPhase" or "Main")) => $"Skip.{skip.Phase?.Phase ?? skip.Event}",
            // "The new target must be a player", "change the target to enchanted creature if able": one of what it names (Game.ChangeTheTarget).
            ChangeTargets { To: not (null or Self or PlayerSelector or ObjectSelector) } => "ChangeTargets.To",
            CanBlock { Count: not (null or "AnAdditionalCreature" or "AnyNumberOfCreatures" or "AnyNumber") } counted when Characteristics.AdditionalBlocks(counted.Count) < 2 => "CanBlock.Count",
            ManaRestriction restriction when !ManaPayment.Reads(restriction) => $"ManaRestriction.{restriction.Uses.First(x => x.Verb is not ("Cast" or "Activate")).Verb}",
            CanAsThough asThough when Characteristics.AsThough(asThough) is null && asThough is not { Action: "Block", Keyword: "Reach" } => $"CanAsThough.{asThough.Action}.{asThough.Keyword}",
            // "… by spells and abilities you control", "… controlled by target player": whose (Characteristics.TargetableBy).
            CanAsThough { By: not (null or PlayerSelector) } or CanAsThough { Action: not Characteristics.TargetedAction, By: not null } => "CanAsThough.By",
            Remains remains when remains.State is not ("Tapped" or "Untapped" or "OnTheBattlefield" or "Exiled" or "Attached" or "AttachedToIt" or "WasAttached") => $"Remains.{remains.State}",
            GameOutcome { Result: not ("Win" or "Lose" or "Draw") } outcome => $"GameOutcome.{outcome.Result}",
            AmountOfManaSpent { Kind: { } spentKind } when spentKind != "Snow" && Colors.OfName(spentKind) is null => $"AmountOfManaSpent.{spentKind}",
            PayCost { Times: not null } repeated when KeywordAbilities.CostOf(repeated.Cost) is not PayMana => "PayCost.Times",
            AlternativeCost { Spells: not (null or ObjectSelector) } => "AlternativeCost.Spells",
            // "{x}, {t}: draw a card. x is …": the engine still lets the player choose X.
            // A mana rider: a trigger about the spell, "that spell can't be countered", or something done to the permanent it becomes.
            ManaSpentRider { Trigger: false } rider when !Game.AboutTheSpell(rider) && rider.Effect is not (Pump { Keywords.Count: > 0 } or EntersBattlefield { With.Count: > 0 }) => "ManaSpentRider.Effect",
            AmountOfManaSpent { From: not null and not (ObjectSelector or Self) } or AmountOfManaSpent { From: not null, Kind: not null } => "AmountOfManaSpent.From",
            AssignsDamageAsThoughUnblocked { Duration: { } duration } when !Keeps(duration) => $"AssignsDamageAsThoughUnblocked.Duration[{Describe(duration)}]",
            WasCast { During: { } castDuring } when !Conditions.CastDuringSupported(castDuring) => $"WasCast.During.{castDuring.Phase}",
            // A second mode count under a condition ("choose both instead") isn't read by the modal rules yet.
            AssignsDamageByToughness { Duration: { } duration } when !Keeps(duration) => $"AssignsDamageByToughness.Duration[{Describe(duration)}]",
            GainAbilitiesOf { Duration: { } duration } when !Keeps(duration) => $"GainAbilitiesOf.Duration[{Describe(duration)}]",
            // Triggered abilities had this way trigger as printed ones do: triggers are found among a permanent's abilities as they are now.
            GainAbilitiesOf { Category: not ("Activated" or "Loyalty" or "Triggered" or Characteristics.ActivatedOnceEachTurn or Characteristics.ActivatedNonMana) } gainedOf => $"GainAbilitiesOf.{gainedOf.Category}",
            NoMaximumHandSize { Duration: not (null or RestOfGame or UntilPhase { Phase: { Phase: "Turn", Next: true } }) } => "NoMaximumHandSize.Duration",
            // "For the rest of the game" is read where it's known to be kept: on having no maximum hand size.
            RestOfGame => "Duration[RestOfGame]",
            DrawCircumstance { Kind: not ("ExceptFirstDraw" or "FirstEachTurnExceptFirstDraw" or "CyclingAnotherNonland") } circumstance => $"DrawCircumstance.{circumstance.Kind}",
            LifeTotalFloor { Floor: not Fixed } or LifeTotalFloor { ReducedTo: not Fixed } => "LifeTotalFloor.Amount",
            Lasting { Effect: LifeTotalFloor, Duration: not (ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }) } => "LifeTotalFloor.Duration",
            CombatantLimit { Recipient: not (null or PlayerSelector { Kind: PlayerKind.You } or Self or ObjectSelector) } => "CombatantLimit.Recipient",
            CombatantLimit { Action: not ("Attack" or "Block") } limit => $"CombatantLimit.{limit.Action}",
            EventsDontTrigger silence when Game.SilencedKinds(silence.Objects).Count == 0 || silence.Events.Any(x => x is not ("Entering" or "Dying")) => "EventsDontTrigger.Events",
            MaximumHandSize { RestOfGame: true } hand when hand is not { Change: not null, Size: null } => "MaximumHandSize.RestOfGame",
            TriggeredAbility { If: { } condition } when Problem(condition) is { } problem => problem,
            KeywordAction action when action.Actions.Any(x => !KeywordActions.Supported.Contains(x.Keyword)) => $"KeywordAction.{action.Actions.First(x => !KeywordActions.Supported.Contains(x.Keyword)).Keyword}",
            KeywordAction { Other: { Count: > 0 } } => "KeywordAction.Other",
            UnlessPaid { Payment.Cost: ActionCost { Action: var unlessAction } } when !Game.PayableActions.Contains(unlessAction.GetType()) && unlessAction is not DealDamage { Portions: [{ To: null or Reference }] } => $"UnlessPaid[ActionCost.{unlessAction.GetType().Name}]",
            UnlessPaid { Payment.Cost: CompoundCost { Parts: var unlessParts } } when unlessParts.Any(p => KeywordAbilities.CostOf(p) is not (PayMana or PayLife or ActionCost)) => "UnlessPaid[CompoundCost.Part]",
            UnlessPaid { Payment.Cost: not (PayMana or PayLife or PayEnergy or ActionCost or CostChoice or CompoundCost or PayManaCostOf) } unless when KeywordAbilities.CostOf(unless.Payment.Cost) is not (PayMana or PayLife or ActionCost) => $"UnlessPaid[{unless.Payment.Cost?.GetType().Name}]",
            UnlessPaid { Payment.Cost: CostChoice { Options: var unlessChoices } } when unlessChoices.Any(c => KeywordAbilities.CostOf(c) is not (PayMana or PayLife or ActionCost or CompoundCost)) => "UnlessPaid[CostChoice.Option]",
            // "Before that step": mana alone, whoever it asks (Game.BeforehandActions).
            UnlessPaid { Beforehand: true, Payment: not { Cost: PayMana, PerEach: null, More: null } } => "UnlessPaid.Beforehand",
            UnlessPaid { Payment.PerEach: not null, Payment.Cost: not PayMana } perEach when !(perEach is { Effect: CombatRestriction or Lasting { Effect: CombatRestriction }, Payment.Cost: PayLife or ActionCost } && Game.PerCreatureTax(perEach.Payment.PerEach)) => "UnlessPaid.PerEach",
            CombatRestriction { Modifiers: { Count: > 0 } modifiers } when modifiers.Any(x => x is not ("Alone" or "OnlyAlone" or "Except")) => "CombatRestriction.Modifiers",
            CombatRestriction { By: not (null or Self or ObjectSelector or Union) } => "CombatRestriction.By",
            CombatRestriction restriction when restriction.Cant.Any(x => x is not ("Attack" or "Block" or "BeBlocked" or "BeAttacked" or "CrewVehicles" or "BeSacrificed" or "HaveDamageRemovedDuringCleanup" or "LethalDamageByPower" or "WinFirstCoinFlipEachTurn" or "AdaptAsThoughNoCounters" or "LethalDamageFromMultipleSources" or "MustBeTargetedByOpponentsIfAble" or "BeGainedControlOfByOpponents" or "BeEnchanted" or KeywordActions.BecomeSuspected)) => $"CombatRestriction.Cant.{restriction.Cant.First(x => x is not ("Attack" or "Block" or "BeBlocked" or "CrewVehicles" or "BeSacrificed" or "HaveDamageRemovedDuringCleanup" or "LethalDamageByPower" or "WinFirstCoinFlipEachTurn" or "AdaptAsThoughNoCounters" or "LethalDamageFromMultipleSources" or "MustBeTargetedByOpponentsIfAble" or "BeGainedControlOfByOpponents" or "BeEnchanted" or KeywordActions.BecomeSuspected))}",
            CombatRestriction { Recipient: not (null or "You" or "APlayer" or "YouOrYourPlaneswalkers" or "YourPlaneswalkers" or "APlayerItAttackedThisTurn" or "ItsOwner" or "ItsOwnerOrTheirPlaneswalkers") } restriction => $"CombatRestriction.Recipient.{restriction.Recipient}",
            // "Until end of combat on your next turn, you may play that card" (Game.GrantPlay).
            PlayCard { Duration: UntilPhase { Phase: { Phase: "EndOfCombat", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } } } => null,
            PlayCard { Duration: { } duration } when !Keeps(duration) => $"PlayCard.Duration[{Describe(duration)}]",
            PlayCard { ByPaying: not null } play when !Game.PaidInstead(play.ByPaying) && !Game.CostsLess(play.ByPaying) => "PlayCard.ByPaying",
            PlayCard { From: { } from } when !Enum.TryParse<Zone>(from, out _) => "PlayCard.From",
            // "Attacks {this} if able": a requirement for a time, naming the planeswalker that says it (Interpreter, Lasting MustCombat).
            MustCombat must when must.Period is not (null or "EachCombat" or "ThisTurn" or "ThisCombat") || must.Actions.Any(x => x is not ("Attack" or "Block" or "AttackThis" or "AttackYou" or "AttackAPlayer")) => "MustCombat.Kind",
            // "Must attack you … with at least one creature each combat if able": a standing count of attackers (Game.WithAttackMinimums).
            MustCombat { Objects: ObjectSelector { Quantifier: Quantifier.Count } } counted when counted.Period is not (null or "EachCombat") || counted.Actions is not ["Attack"] => "MustCombat.Counted",
            CantBeTargeted { Objects: Self, By: ["Copied"], Duration: null } => null,
            CantBeTargeted cantBe when cantBe.By?.Any(x => x is not ("Countered" or "ActivatedAbilities" or "Spells" or "SpellsOrAbilities" or "Spell" or "Ability" or "Abilities")) == true => $"CantBeTargeted.{cantBe.By.First(x => x is not ("Countered" or "Spells" or "SpellsOrAbilities" or "Spell" or "Ability" or "Abilities"))}",
            CantBeTargeted { Duration: { } duration } when !Keeps(duration) => $"CantBeTargeted.Duration[{Describe(duration)}]",
            EffectEvent { Effect: not (Draw or Sacrifice or Discard or PlayCard { Card: ObjectSelector } or PutCounters { Objects: null or Self or ObjectSelector, Counters: not null } or DealDamage { Portions.Count: 1, Source: null or Self or ObjectSelector } or KeywordAction { Actions.Count: 1, Objects: null or ObjectSelector } or ChangeZone { To.Zone: nameof(Zone.Battlefield), Objects: ObjectSelector } or Tap { Objects: ObjectSelector } or EntersBattlefield { Objects: ObjectSelector, States: ["Tapped"], With: null or { Count: 0 } } or Shuffle or Untap { During: DuringPhase { Phase.Phase: "UntapStep" or "Untap" } } or CreateTokens { Token: TokenSpec { Predefined: not null } } or Pump { Objects: Self, Keywords.Count: > 0, Power: null, Toughness: null, Remove: false } or Phasing { Objects: null or Self or ObjectSelector, Direction: "In" or "Out" } or BecomesAspect { Objects: null or Self, Aspects: [{ Value: "Plotted" }] } or GameOutcome { Result: "Lose", Cant: false }) } effectEvent => $"EffectEvent.{effectEvent.Effect?.GetType().Name}",
            EffectEvent { Effect: KeywordAction { Actions: [{ Keyword: "Foretell" }], Objects: null } } => null,
            EffectEvent { Effect: KeywordAction { Actions: [var acted] } } when !KeywordActions.Supported.Contains(acted.Keyword) => $"EffectEvent.KeywordAction.{acted.Keyword}",
            EffectEvent { Effect: DealDamage { Portions: [{ To: not (null or Self or PlayerSelector or ObjectSelector or Union { Members: [PlayerSelector or ObjectSelector, PlayerSelector or ObjectSelector] }) } or { Amount: not (null or Bound { Value: Fixed }) }] } } => "EffectEvent.DealDamage.Portion",
            CombatRestriction { Duration: UntilPhase { Phase.Phase: "EndOfNextCombat" } } => null,
            CombatRestriction { Duration: { } duration } when !Keeps(duration) => $"CombatRestriction.Duration[{Describe(duration)}]",
            SearchLibrary { Zones: not (null or "Library" or "LibraryAndOrGraveyard" or "LibraryAndGraveyard" or "LibraryGraveyardAndOrOutsideTheGame" or "LibraryAndOrOutsideTheGame" or "HandAndOrLibrary" or "GraveyardHandAndLibrary" or "GraveyardHandAndOrLibrary") } search => $"SearchLibrary.{search.Zones}",
            EntersBattlefield enters when enters.States?.Any(x => x is not ("Tapped" or "Untapped" or "Escapes" or "Prepared" or "TappedAndAttacking" or Game.UnderAnOpponentsControl)) == true => $"EntersBattlefield.{enters.States.First(x => x is not ("Tapped" or "Untapped" or "Escapes" or "Prepared" or "TappedAndAttacking" or Game.UnderAnOpponentsControl))}",
            EntersBattlefield { Duration: not null } lasting when lasting is not { Duration: ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }, Objects: ObjectSelector or Union } => "EntersBattlefield.Duration",
            ReplacementAbility { Effect: not (EntersBattlefield or AsEventHappens or Replacement) } replacement when Game.StatedShield(replacement.Effect) is null && !(replacement.Effect is LetVariable scaling && Game.StatedModifier(scaling)) => $"ReplacementAbility[{replacement.Effect.GetType().Name}]",
            Replacement replacement when !KeywordActions.IsScryAsDraw(replacement) && Game.DamageReplacement(replacement) is null && Game.ZoneReplacementOf(replacement) is null && Game.DamageModifier(Game.ModifierWithX(replacement, 0)) is null && !Game.IsDrawReplacement(replacement) && !Game.IsStandingReplacement(replacement) && !Game.IsEnterControlReplacement(replacement) && !Game.IsStepSkipReplacement(replacement) && !Game.IsSelfEnterExile(replacement) => $"Replacement[{replacement.Would?.GetType().Name}{(replacement.Would is WouldHappen { What: var what } ? "." + what?.GetType().Name : "")}]",
            Replacement { Duration: { } duration } when !Keeps(duration) => $"Replacement.Duration[{Describe(duration)}]",
            WouldHappen { Subject: Self, What: Untap { Objects: Self } } => null,
            WouldHappen { What: not (CopySpell or DealDamage or Draw or GameOutcome or CounterSpell or KeywordAction { Actions: [{ Keyword: "Scry" }], Objects: null }) } would => $"WouldHappen.{would.What?.GetType().Name}",
            WouldHappen { What: Draw, Subject: not (null or PlayerSelector) } => "WouldHappen.Draw.Subject",
            Qualifier { Vocabulary: "DamageHistory", Quality: not ("DealtDamageThisWay" or "DealtDamageThisTurn" or "DealtDamageThisTurnByYou" or Resolver.LastToDamageYou) } history => $"Qualifier[DamageHistory.{history.Quality}]",
            ReplacementAbility { Effect: AsEventHappens { When: not ObjectEvent } } => "AsEventHappens.When",
            AsEventHappens { When: ObjectEvent happens } when happens.Events.All(x => x is not ("EntersTheBattlefield" or "EntersOrTransforms" or "Enters" or "Attacks")) && happens is not { Subject: null or Self, Events: ["IsTurnedFaceUp" or "EntersOrIsTurnedFaceUp"] } => $"AsEventHappens.{happens.Events.FirstOrDefault()}",
            // "As an additional cost to cast green permanent spells, you may pay 2 life": the offer half of a life-for-mana pair (Game.TakeLifeForMana).
            AdditionalCost { Spells: ObjectSelector { Filter: not null }, Cost: ActionCost { Action: Optional { Effect: PayCost { Cost: PayLife { Amount: Fixed } } } } } => null,
            // "Spells your opponents cast that target this creature cost an additional 3 life to cast" (Game.StandingAdditionalLife).
            AdditionalCost { Spells: ObjectSelector { Filter: not null }, Cost: PayLife { Amount: Fixed } } => null,
            AdditionalCost { Spells: not Self } additional when !Game.PaysAnyAmountForCounters(additional) => "AdditionalCost.Spells",
            // "You may pay {0} rather than pay the equip cost of the first equip ability you activate each turn" (Game.FirstEquipFree).
            AlternativeCost { Replaces: "Equip", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } => null,
            // "You may pay {0} rather than pay the echo cost for permanents you control": offered as echo is paid (Interpreter, UnlessPaid).
            AlternativeCost { Replaces: "Echo", Cost: PayMana, If: null, Spells: null } => null,
            // "You may pay {0} rather than pay cycling costs": what a standing offer offers (Game.CostsAsPaid).
            AlternativeCost { Replaces: "FirstCycling" or "FirstForetelling" or "PowerUp", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } => null,
            AlternativeCost { Replaces: "Cycling", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } => null,
            AlternativeCost { Replaces: not "ThisSpellsManaCost" } alternative when !(alternative.Replaces is "Mana" or "ItsManaCost" && alternative.Spells is ObjectSelector) => $"AlternativeCost.{alternative.Replaces}",
            Convoke { Spells: not (null or Self or ObjectSelector) } => "Convoke.Spells",
            // "All lands lose all abilities except mana abilities": the one exception kept (Characteristics).
            LoseAllAbilities { Except: not (null or Characteristics.ManaAbilities) } => "LoseAllAbilities.Except",
            LoseAbility { Ability: not EffectLine { Effect: PreventDamage { To: Self } } } => "LoseAbility.Ability",
            // "Choose a counter on target permanent": among the counters on what the choice is from (Interpreter.Choose).
            // "… on target permanent or suspended card": either of the targets one slot takes (TargetSlots.Of).
            ChooseEffect { Kinds: [Interpreter.ChosenCounterKind], From: var from } when from is not [ObjectSelector { Quantifier: Quantifier.Target or Quantifier.All } or Reference { Binding: not null }, ..]
                && !(from is [Union { Conjunction: Connective.Or, Members: var either }, ..] && either.All(x => x is ObjectSelector { Quantifier: Quantifier.Target })) => "ChooseEffect.CounterKind",
            // "Choose a color and a creature type": each kind in turn (Interpreter.Choose), so each must be one the engine makes.
            ChooseEffect { Kinds: { Count: > 0 } kinds } when kinds.FirstOrDefault(kind => kind is not ("Opponent" or "OneOfYourOpponents" or "Player" or "RandomPlayer" or Interpreter.RandomObject or "Number" or Interpreter.RandomNumber or Choices.TwoBasicLandTypes or Choices.TwoColors or Interpreter.ChosenCounterKind) && Choices.Category(kind) is not ("Color" or "CreatureType" or "CardName" or "LandType" or "CardType" or "OddOrEven" or "PlaneswalkerType")) is { } kind => $"ChooseEffect.{kind}",
            ChooseEffect { Kinds: null or [], From: not ([PlayerSelector or ObjectSelector, ..] or [Union { Members: [ObjectSelector, ObjectSelector] }]) } => "ChooseEffect.From",
            OfChosen chosen when !Choices.Supported.Contains(chosen.Characteristic) => $"OfChosen.{chosen.Characteristic}",
            SharesCharacteristic shares when shares.Characteristic is not ("Name" or "ManaValue" or "Color" or "ColorOrManaValue" or "CreatureType" or "LandType" or "CardType" or "LastCardType" or "PermanentType" or "TotalPowerAndToughness" or Filters.ManaType)
                && !shares.Characteristic.StartsWith(Filters.SharedTypePrefix, StringComparison.Ordinal) => $"SharesCharacteristic.{shares.Characteristic}",
            BecomesAspect { Negated: true } negated when negated.Aspects.Any(x => !TypeChange.Removable([x]) && x is not { Vocabulary: "PermanentDesignation", Value: "Prepared" or "Suspected" or "Goaded" }) => "BecomesAspect.Negated",
            BecomesAspect { Duration: { } duration } when !Keeps(duration) => $"BecomesAspect.Duration[{Describe(duration)}]",
            BecomesAspect { Negated: false } aspect when aspect.Aspects.FirstOrDefault(x => !AspectHandled(x)) is { } unhandled => $"BecomesAspect[{unhandled.Vocabulary}]",
            PreventDamage { Amount: Special { Kind: "ThatMuch" } } => "PreventDamage.ThatMuch",
            RedirectDamage { Amount: Special { Kind: not ("All" or "X") } } => "RedirectDamage.Amount",
            MayPlayFrom from when !Game.PlayFromHandled(from) && !Game.SneakFromGraveyard(from) && !Game.PlotsFromLibrary(from) => "MayPlayFrom",
            // "You may spend white mana as though it were mana of any color" (a kind of mana) and the static form aren't read; color-as-color and permission forms are.
            SpendManaAsThough { Spent: "Colorless", AsThough: "Color", For: [{ Verb: "Cast", What: Reference { Binding: not null } or ObjectSelector { Quantifier: Quantifier.Those } }] } => null,
            SpendManaAsThough spend when !Game.SpendRuleRead(spend) && spend.Spent is not (null or "AnyType") => "SpendManaAsThough.Spent",
            ActivateAnyTime anyTime when !Game.AnyTimeRead(anyTime) && !Game.ForetellAnyTurnRead(anyTime) => "ActivateAnyTime",
            ActivateTwice twice when !Game.TwiceRead(twice) => "ActivateTwice",
            ManaProductionChange change when !ManaPayment.ProductionRead(change) => "ManaProductionChange",
            // "Until end of turn, if you tap a land you control for mana, it produces {u} instead": held for the turn (Interpreter, ManaPayment.ProductionChanges).
            Lasting { Effect: ManaProductionChange, Duration: not (ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }) } => "ManaProductionChange.Duration",
            CostModification { Action: "Pay" } keywordCost when Game.KeywordCostRead(keywordCost) => null,
            ManaDoesntEmpty { Duration: not (null or ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" or "EndOfCombatStep" }) } => "ManaDoesntEmpty.Duration",
            Repeat { ForEach: not null } => "Repeat.ForEach",
            SpendManaAsThough { For: null or { Count: 0 } } => "SpendManaAsThough.For",
            DamageOrLifeTotal total when !(total is { Unit: "Damage", Change: "Prevented", When: "ThisWay" } || total is { Unit: "Damage", Change: "Dealt", When: "ThisTurn" } && (total.By is not null || total.To is not null) || total is { Unit: "Life", Change: "Lost" or "Gained", When: null or "ThisWay" } || total is { When: "ThisTurn", Player: not null } && (total.Unit == "Life" && total.Change is "Gained" or "Lost" || total.Unit == "Damage" && total.Change == "Dealt")) => $"DamageOrLifeTotal.{total.Unit}{total.Change}{total.When}",
            RedirectDamage { Duration: { } redirectFor } when !Keeps(redirectFor) => $"RedirectDamage.Duration[{Describe(redirectFor)}]",
            PreventDamage { Duration: { } duration } when !Keeps(duration) => $"PreventDamage.Duration[{Describe(duration)}]",
            CostModification { Action: "Activate" or "TurnFaceUp", Spells: SelfAbility } => null,
            // Drought: read where spells are cast (Game.StandingSacrifices) and abilities activated (Game.ActivationExtraCosts).
            CostModification perBlack when Game.PerBlackSymbol(perBlack) => null,
            CostModification loyaltyCost when Game.LoyaltyMore(loyaltyCost) is not null => null,
            CostModification { Action: not (null or "Cast" or "Activate") } modification => $"CostModification.{modification.Action}",
            CostModification { Action: "Activate" } activate when activate.Spells is not SelfAbility && !Game.ReadsActivationFilter(activate.Spells) => "CostModification.Activate",
            WasCastWith { Twice: true, How: not "Kicked" } => "WasCastWith.Twice",
            WasCastWith cast when !_castOptions.Contains(cast.How) && !cast.How.StartsWith(MTGRulesIR.Lowering.WhichKicker.Prefix, StringComparison.Ordinal) => $"WasCastWith.{cast.How}",
            Targets { Spell: not (Self or Reference { Text: "it" }) } => "Targets.Spell",
            MustBlock { Duration: not (null or ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }) } => "MustBlock.Duration",
            MustBeBlocked { Duration: not (null or ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }) } => "MustBeBlocked.Duration",
            LabeledAbility { Word: "MaxSpeed", Ability: not (StaticAbility or TriggeredAbility or ActivatedAbility or EffectLine or ReplacementAbility { Effect: Replacement }) } => "LabeledAbility.MaxSpeed",
            // "Modular—sunburst" is no cost but the amount, read by KeywordAbilities.
            KeywordCost keywordCost when !KeywordAbilities.CostHandled(keywordCost) && !Game.CastFromGraveyardFor(keywordCost.Keyword.Keyword) && keywordCost.Keyword.Keyword is not ("Sunburst" or "Suspend") => "KeywordCost",
            CastBy cast when cast.Relation is not ("Control" or "Cast") || cast.Relation == "Cast" && (cast.From is not null && !Filters.CastFromPlaces.Contains(cast.From) || cast.During is not (null or { Phase: "Turn", Whose: not null })) => $"CastBy.{cast.Relation}{(cast.ThisTurn ? ".ThisTurn" : "")}{(cast.From is not null ? ".From" : "")}",
            Timing timing when !Game.TimingKinds.Contains(timing.Kind) => $"Timing.{timing.Kind}",
            PayCost { Plus: not null } => "PayCost.Plus",
            PayCost { More: not null } => "PayCost.More",
            Mode { Cost: not (null or PayMana or PawprintCost) } => "Mode.Cost",
            ActivatedAbility activated when activated.Costs.Any(x => x is ActionCost { Action: var action } && !Game.PayableActions.Contains(action.GetType())) => "ActivatedAbility.Costs",
            KeywordLine line when line.Other is { Count: > 0 } && !line.Other.All(KeywordAbilities.OtherHandled) => "KeywordLine.Other",
            KeywordLine line when line.Keywords.FirstOrDefault(x => !Keywords.Handles(x.Keyword)) is { } keyword => $"Keyword.{CardDefinition.Normalize(keyword.Keyword)}",
            KeywordLine line when line.Keywords.Any(x => CardDefinition.Normalize(x.Keyword) == "Suspend" && !Game.Suspendable(x)) => "Keyword.Suspend.X",
            // Squad paid with something other than mana is offered when its parts can be counted over (Game casting: "squad—exile
            // four cards from your graveyard", "squad—{1}, discard a card"); other kinds aren't.
            KeywordLine line when line.Keywords.Any(x => CardDefinition.Normalize(x.Keyword) == "Squad" && x.Cost is not PayMana && !Game.SquadCostCounted(x.Cost)) => "Keyword.Squad.Cost",
            KeywordLine line when line.Keywords.Any(x => CardDefinition.Normalize(x.Keyword) is "Vanishing" or "Fading" && x.Amount is not Fixed { Value: > 0 } && !(CardDefinition.Normalize(x.Keyword) == "Vanishing" && x.Amount is null)) => "Keyword.Vanishing.Amount",
            KeywordLine line when line.Keywords.Any(x => CardDefinition.Normalize(x.Keyword) == "Foretell" && x.Cost is not PayMana) => "Keyword.Foretell.Cost",
            KeywordLine line when line.Keywords.Any(x => CardDefinition.Normalize(x.Keyword) == "Typecycling" && string.IsNullOrEmpty(x.Parameter)) => "Keyword.Typecycling.Type",
            StaticAbility statics when !IsStaticHandled(Characteristics.WithoutPhase(statics.Effect)) && !FreeOnYourTurn(statics.Effect) => $"StaticAbility[{statics.Effect.GetType().Name}]",
            _ => null,
        };
    }

    static bool HappenedHandled(Happened happened) =>
        History.Supported(happened) || happened switch
        {
            { Event: NamedEvent { Kind: "YouAttacked" }, Span: "ThisTurn" or null } => true,
            { Event: PlayerAction { Action: "Cast", What: null or ObjectSelector { Filter: null or { Qualifiers: null, With: null } } }, Span: "ThisTurn" or null } => true,
            { Event: PlayerAction { Action: "GainedLife" or "LostLife" } } => true,
            _ => false,
        };

    /// <summary>"Once during each of your turns, you may cast … without paying its mana cost": a permission the turn is part of.</summary>
    static bool FreeOnYourTurn(Effect effect) => effect is MayPlayFrom from && Game.FreeOnYourTurn(from);

    static bool IsStaticHandled(Effect effect) =>
        effect switch
        {
            Pump { Duration: null } => true,
            // "While voting, you may vote an additional time" (Interpreter, Vote).
            AdditionalVote => true,
            // "If you do, it gains '…'" of what is played under this one's permission (Game.GainAsPlayed).
            PlayedThisWayGains => true,
            // Read as costs are paid (ManaPayment.AsPayable, ManaPayment.Plan), and as the card is looked at (Characteristics).
            PayLifeForMana { Color: "Black" } or NoManaToCast or WhileElsewhere { Effect: Animate { InAddition: true } } => true,
            // "While you're searching your library, you may cast this card from your library" (Game.CastWhileSearching).
            CastWhileSearchingLibrary => true,
            // "All instances of color words in the text of spells and permanents are changed to the chosen color word" (Game.ApplyStandingTextChanges).
            ColorWordsBecomeChosen => true,
            // "Its name is the last chosen name", kept on what it names (Game.GiveNames).
            NameGiven => true,
            // Opposition Agent: read as an opponent searches (Game.WatchesSearches).
            SpaceSculptor or CirclesColors => true,
            // Judged by the starting deck before the game (Game.RevealCompanions).
            Companion => true,
            ControlsOpponentsSearches or ExilesWhatOpponentsFind => true,
            // "Planeswalkers you control aren't put into their owners' graveyards for having 0 loyalty" (Game.ExemptFromZeroLoyalty).
            StateRuleExemption { Rule: "ZeroLoyalty", Objects: ObjectSelector } => true,
            // "You can't choose an untapped creature as this spell's target as you cast it" (Game.SpellSlots).
            // "This creature has flying as long as a creature card with flying is in a graveyard, …" (Characteristics, layer 6).
            SharesKeywords { From: ObjectSelector } => true,
            // "Each spell that would cost less than three mana to cast costs three mana to cast" (Game.CostToCast).
            SpellCostFloor => true,
            // "Ward abilities of those creatures don't trigger" (Game.KeywordSilenced).
            KeywordDoesntTrigger { Keyword: "Ward", Objects: ObjectSelector } => true,
            CascadePutsALand => true,
            // "Your devotion to each color … is increased by one" (Quantities, Devotion).
            DevotionIncrease { Player: PlayerSelector, Amount: Fixed } => true,
            CastTargetRestriction { Filter: { Qualifiers.Count: > 0, Kinds: null or { Count: 0 }, With: null or { Count: 0 } } } => true,
            // "X is the number of …", "x can't be greater than …": read by Game.XRule as the spell is cast.
            LetVariable { Name: "X" or "x", Definition: Bound { Comparison: Comparison.Equal or Comparison.LessOrEqual }, Effect: Sequence { Steps.Count: 0 } } => true,
            AlternativeCostOffer { Alternative: { Replaces: "Equip", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } } => true,
            AlternativeCostOffer { Alternative: { Replaces: "Cycling" or "FirstCycling" or "FirstForetelling" or "PowerUp", Cost: PayMana { Symbols: ["{0}"] }, If: null, Spells: null } } => true,
            LetVariable { Definition: CharacteristicOf { Characteristic: "ManaValue" }, Effect: AlternativeCostOffer { Alternative: { Cost: PayMana { Symbols: ["{x}"] }, Replaces: "Mana", Spells: ObjectSelector } } } => true,
            // "Those spells cost {g} less to cast if you paid life this way": the reduction half of a life-for-mana pair (Game.TakeLifeForMana).
            CostModification { Change: "Less", Action: "Cast", Condition: OutcomeCondition { Result: "Did" }, Spells: Reference, Amount.Symbols.Count: 1 } => true,
            CantBeRegenerated { Duration: null or ThisTurn } => true,
            // "Players can't untap more than one artifact during their untap steps": read in the untap step (Game.HeldByUntapLimits).
            UntapLimit => true,
            Skip { Phase: { } skipped, Turns: null, Event: null } when Game.SkippableStep(skipped.Phase) is not null => true,
            // "If a player would begin an extra turn, that player skips that turn instead": read as turns begin (Game.ExtraTurnSkipped).
            Skip { Event: "ExtraTurn" } => true,
            // "Reveal the first card you draw each turn": read as cards are drawn (Game.RevealFirstDraw).
            RevealFirstDraw or DrawsFromBottom or Optional { Effect: RevealFirstDraw } => true,
            GameOutcome { Cant: true, Result: "Win" or "Lose" } => true,
            EntersBattlefield { Objects: ObjectSelector or Union, If: null, With.Count: > 0 } => true,
            // "As long as this creature is tapped, other permanents enter tapped" (Archelos): another permanent's standing rule, under its condition (Game, entering tapped).
            EntersBattlefield { Objects: ObjectSelector or Union, If: null, With: null or { Count: 0 }, Duration: null, States: ["Tapped"] or ["Untapped"] } => true,
            CombatRestriction { Duration: null } => true,
            // "Damage that would be dealt by this creature can't be prevented": read as damage is prevented (Game.IsUnpreventable).
            DamageCantBePrevented { Duration: null } => true,
            // "You may spend mana as though it were mana of any color": read where costs are worked out (Game.SpendsAsAny).
            SpendManaAsThough spend => Game.SpendRuleRead(spend),
            // "You may activate equip abilities any time you could cast an instant": read where abilities are offered (Game.ActivatesAnyTime).
            ActivateAnyTime anyTime => Game.AnyTimeRead(anyTime) || Game.ForetellAnyTurnRead(anyTime),
            Optional { Effect: ActivateAnyTime anyTime } => Game.AnyTimeRead(anyTime),
            // "You may activate the loyalty abilities of planeswalkers you control twice each turn": read where they're offered (Game.LoyaltyActivationsAllowed).
            ActivateTwice { Duration: null } twice => Game.TwiceRead(twice),
            Optional { Effect: ActivateTwice { Duration: null } twice } => Game.TwiceRead(twice),
            // "If a land is tapped for mana, it produces {b} instead of any other type": read where mana is made (ManaPayment.ProductionChanges).
            ManaProductionChange change => ManaPayment.ProductionRead(change),
            // "Spend only mana produced by basic lands to cast this spell": read where the spell is paid for (ManaPayment.OnlyFrom).
            SpendOnlyManaFrom { Sources: ObjectSelector, Spells: null or Self } => true,
            // "Flashback costs you pay cost {2} less": read where the keyword's cost is paid (Game.KeywordCostChange).
            CostModification keywordCost when Game.KeywordCostRead(keywordCost) => true,
            // "The flashback cost is equal to its mana cost": read where a granted flashback is cast (Game.FlashbackCostOf).
            KeywordCostIsManaCost { Keyword: "Flashback" or "Harmonize" or "Plot" } => true,
            MustCombat { Period: null or "EachCombat" } => true,
            CantBeTargeted { Duration: null } => true,
            SetStats => true,
            CantPlay => true,
            CastAsThoughFlash { Extra: null } => true,
            // "You may cast this spell as though it had flash if you pay {2} more to cast it": the extra is due when it's cast at instant speed (Game.PaidFlashExtra).
            CastAsThoughFlash { Extra: not null, Spells: null or Self } => true,
            Optional { Effect: CastAsThoughFlash { Extra: null }, Chooser: PlayerSelector { Kind: PlayerKind.AnyPlayer } } => true,
            // "As long as …, you may cast this spell as though it had flash", "you may look at the top card of your library any time", "you may play lands from the top of your library": the permission is the static (CardDefinition.AsStatic).
            Optional { Effect: CastAsThoughFlash { Extra: null } or LookAt } => true,
            Optional { Effect: MayPlayFrom permitted } => Game.PlayFromHandled(permitted) || Game.SneakFromGraveyard(permitted),
            Optional when Game.ExiledPlayPermission(effect) is not null => true,
            BecomeCopy { Verb: "Becomes", Duration: null } => true,
            Optional { Effect: ExtraLandPlays { EachTurn: true, Duration: null, Count: Fixed or Special { Kind: "AnyNumber" } } } => true,
            // Attack and block taxes, paid as attackers or blockers are declared.
            UnlessPaid { Effect: CombatRestriction { Cant: var taxed, If: null, Modifiers: null or { Count: 0 } }, Payment: { Cost: PayMana or PayLife or ActionCost, Player: null } } when taxed.All(x => x is "Attack" or "Block" or "BeBlocked") => true,
            // "… pays {x} for each of those creatures, where x is the number of enchantments you control."
            LetVariable { Effect: UnlessPaid { Effect: CombatRestriction { Cant: var taxedX, If: null, Modifiers: null or { Count: 0 } }, Payment: { Cost: PayMana, Player: null } } } when taxedX.All(x => x is "Attack" or "Block" or "BeBlocked") => true,
            // "Gets +x/+0, where x is the number of mountains you control."
            LetVariable perX when CardDefinition.PumpPerX(perX) is { } pumpPerX => IsStaticHandled(pumpPerX),
            MayNotUntap => true,
            CanBlock { Only: not null, Count: null } => true,
            CanBlock { Count: not null, Period: null or "EachCombat" } => true,
            // "Can block an additional creature each combat for each equipment attached to this creature" (Characteristics).
            ForEachOf { Effect: CanBlock { Count: "AnAdditionalCreature", Period: null or "EachCombat" } } => true,
            CantBeActivated => true,
            Convoke { Spells: null or Self or ObjectSelector } => true,
            // Standing rules read where their event happens: damage to a player (Game.LifeLostToDamage), declaring attackers and blockers (Game.CombatantLimitFor), collecting triggers (Game.CausesNoTriggers).
            LifeTotalFloor or CombatantLimit or EventsDontTrigger => true,
            CantPhase { Direction: "In", Objects: ObjectSelector, Duration: null } => true,
            CanAsThough { Duration: null } => true,
            GrantAbility => true,
            LoseAllAbilities => true,
            DoesntUntap { If: null } => true,
            // Read with the ability before it, or as a condition on the static (CardDefinition.LastingUntaps).
            DoesntUntap { If: Did { Effect: Remains { Objects: Self, State: "Tapped" or "OnTheBattlefield" } } or Controls or HasCountersCondition } => true,
            MustBlock { Duration: null } => true,
            ChooseBlocks { Duration: null } => true,
            CounterCap { Holder: null or Self, Limit: Fixed } => true,
            MustBeBlocked { Duration: null } => true,
            // "Counters remain on {this} …": read as it moves (Game.MoveToZone).
            KeepsCounters { Objects: null or Self } => true,
            TriggersCantRemove => true,
            // "This creature crews vehicles as though its power were 2 greater": read as a crew or saddle cost is paid (Game.CrewPower).
            CrewsAsThoughPowerGreater { Objects: null or Self, Action: "Crews" or "Saddles" or "SaddlesAndCrews" } => true,
            CrewsUsingToughness { Objects: null or Self, Action: "Crews" or "Saddles" or "SaddlesAndCrews" } => true,
            CantBeTurnedFaceUp { Objects: ObjectSelector } => true,
            // "Play with the top card of your library revealed": the card is known to every player (Game.RevealStandingCards).
            PlayWithTopCardRevealed { Player: null or PlayerSelector } => true,
            BecomesAspect { Duration: null } => true,
            Animate { Duration: null, Transforms: false } => true,
            PreventDamage { Duration: null, Amount: Special { Kind: "All" } or Fixed } => true,
            // "You may begin the game with it on the battlefield": read as the game starts (Game.OpeningHands).
            BeginGameOnBattlefield => true,
            // Panharmonicon: read as triggers go on the stack (Game.AdditionalTriggersFor).
            AdditionalTriggers { Event: "Entering" or "Dying" or "Attacking" or "DungeonRoom" or "EnteringOrLeaving" or "DealingCombatDamageToAPlayer" or "BeingDealtDamage" or "TurningFaceUp" or "CastingOrCopying", Cause: null or ObjectSelector or Union { Conjunction: Connective.Or }, Source: null or ObjectSelector or Self or Union } => true,
            // "If a player drawing a card causes …" (Krang), "if you gaining life causes …" (Dr. Beverly Crusher): a player's event.
            AdditionalTriggers { Event: "Drawing" or "GainingLife", Cause: PlayerSelector { Kind: PlayerKind.You or PlayerKind.AnyPlayer or PlayerKind.AnyOpponent }, Source: null or ObjectSelector or Self or Union } => true,
            // "If a triggered ability of another elemental you control triggers, it triggers an additional time."
            AdditionalTriggers { Event: null, Cause: null, Source: null or Self or ObjectSelector or Union } => true,
            // "Players can't cycle cards": read where the action happens (Game.Barred).
            FacesChoicesAgain => true,
            PlayerCant { Duration: null } cant => Game.BarredActions.Contains(cant.Action),
            RedirectDamage { Duration: null, Amount: Special { Kind: "All" } or Fixed, To: Self or ObjectSelector { Quantifier: Quantifier.Attached } or PlayerSelector { Kind: PlayerKind.You } } => true,
            // "All damage that would be dealt to enchanted creature is dealt to its controller instead."
            RedirectDamage { Duration: null, Amount: Special { Kind: "All" } or Fixed, From: ObjectSelector { Quantifier: Quantifier.Attached }, To: PlayerSelector { Kind: PlayerKind.ControllerOf } } => true,
            CantGainLife { Duration: null, RestOfGame: false } => true,
            CantHaveCounters { Objects: null or Self or ObjectSelector } => true,
            DamageDealtAsThough { Keyword: "Wither" or "Infect", To: null or PlayerSelector } => true,
            CantTransform { Objects: ObjectSelector } => true,
            AttachableOnlyTo { Host: ObjectSelector } => true,
            CantHaveKeywords { Objects: null or Self or ObjectSelector } => true,
            CantBeAttached { Objects: null or Self or ObjectSelector } => true,
            PlayOnlyWhen only => Game.PlayTimeRead(only),
            KeepUnspentMana { Player: null or PlayerSelector } => true,
            CantEnterBattlefield { Objects: ObjectSelector } => true,
            MayPlayFrom from => Game.PlayFromHandled(from) || Game.SneakFromGraveyard(from) || Game.PlotsFromLibrary(from),
            Replacement replacement => Game.DamageModifier(replacement) is not null || Game.StatedShield(replacement) is not null || Game.IsDrawReplacement(replacement) || Game.IsStandingReplacement(replacement),
            CostModification loyaltyCost when Game.LoyaltyMore(loyaltyCost) is not null => true,
            CostModification perBlack when Game.PerBlackSymbol(perBlack) => true,
            CostModification { Spells: Self or ObjectSelector or Union, Action: null or "Cast" } => true,
            // "… cost {x} less to cast, where x is this creature's power": the change with its x.
            LetVariable { Effect: CostModification { Spells: ObjectSelector or Union, Action: null or "Cast" } } => true,
            LetVariable { Effect: CostModification { Action: "Activate" } activation } when Game.ReadsActivationFilter(activation.Spells) => true,
            CostModification { Action: "Activate" } activation when Game.ReadsActivationFilter(activation.Spells) => true,
            CostModification { Spells: SelfAbility, Action: "Activate" or "TurnFaceUp" } => true,
            ManaRestriction => true,
            GainControl { Duration: null } => true,
            ExtraLandPlays { EachTurn: true, Duration: null, Count: Fixed or Special { Kind: "AnyNumber" } } => true,
            AssignsDamageByToughness { Duration: null } => true,
            DefenderAssignsCombatDamage => true,
            DamageSourcesColorless => true,
            ExileHandWhenYouCouldMulligan => true,
            StationsByToughness => true,
            AssignsDamageAsThoughPowerPositive => true,
            HealedByNewDamage => true,
            KeepsOneLoyalty => true,
            TransformsInsteadOfDying => true,
            ReturnInsteadOfLearning => true,
            ExilesInsteadOfPayingLife => true,
            ExhaustAgain => true,
            AssignsDamageAsThoughUnblocked { Duration: null } => true,
            DividesCombatDamageAmongDefenders => true,
            AssignsDamageToADefendingCreature => true,
            PlayWithHandRevealed open => open.Duration is null or ThisTurn || Game.WhileThisRemains(open.Duration),
            // "Effects from spells named flame burst count it as a card named flame burst": read where cards named {this} are counted (Filters.NamedThis).
            CountsAsNamed => true,
            MaximumHandSize { RestOfGame: false } => true,
            NoMaximumHandSize { Duration: null } => true,
            // Read by the legend rule (Game.LegendRule).
            LegendRuleOff => true,
            // Read as the action is taken (KeywordActions.Bonus).
            KeywordActionBonus { Action: "Surveil" or "Scry" } => true,
            GainAbilitiesOf { Duration: null, Category: "Activated" or "Loyalty" or "Triggered" or Characteristics.ActivatedOnceEachTurn or Characteristics.ActivatedNonMana } => true,
            // "Has the power, toughness, and creature types of the last creature card exiled with it" (Characteristics.TakenFrom).
            HasCharacteristicsOf { From: ObjectSelector, Characteristics: { Count: > 0 } taken } when taken.All(x => x is "Power" or "Toughness" or "CreatureTypes") => true,
            ProtectionDoesntRemoveThis => true,
            // Read at the untap step (Game): "untap all creatures you control during each other player's untap step".
            Untap { During: DuringPhase { Phase.Phase: "UntapStep" or "Untap" } } => true,
            Sequence sequence => sequence.Steps.All(x => IsStaticHandled(Characteristics.WithoutPhase(x))),
            _ => false,
        };

    static bool AspectHandled(Term aspect) =>
        aspect.Vocabulary switch
        {
            "CardType" or "CreatureType" or "LandType" or "ArtifactType" or "EnchantmentType" or "PermanentSubtype" or "ManaColor" => true,
            "TypeDesignation" => aspect.Value is "ChosenType" or "ChosenColor" or "EveryBasicLandType" or "EveryLandType" or TypeChange.SecondChosenType,
            "Supertype" => aspect.Value is "Snow" or "Legendary" or "Basic",
            "SetColor" or "AllColors" => aspect.Value == "AllColors",
            "PermanentDesignation" => aspect.Value is "RingBearer" or "Saddled" or "Prepared" or "Renowned" or "Suspected" or "Solved" or "Plotted" or "Harnessed",
            "CardAspect" => aspect.Value is "NoManaCost" or "DistinctNames",
            nameof(ChosenCharacteristic) => aspect.Value is "ColorOfYourChoice" or "ColorOrColorsOfYourChoice" or "BasicLandTypeOfYourChoice" or "CreatureTypeOfYourChoice",
            _ => false,
        };

    static bool Keeps(Duration duration) =>
        duration switch
        {
            ThisTurn => true,
            UntilPhase { Phase.Phase: "EndOfTurn" or "EndStep" or "Cleanup" or "End" or "AnotherExiledWithThis" } => true,
            UntilPhase { Phase.Phase: "Turn", Phase.Next: true } => true,
            UntilPhase { Phase.Phase: "UntapStep" or "Untap", Phase.Next: true } => true,
            UntilPhase { Phase: { Phase: "NextTurn", Part: "End" } } => true,
            UntilPhase { Phase.Phase: "Untap" or "Upkeep" or "YourNextTurn" } => true,
            While or UntilThisLeaves => true,
            DuringPhase => true,
            _ => false,
        };

    static string Describe(Duration duration) =>
        duration is UntilPhase until ? $"UntilPhase.{until.Phase.Phase}" : duration.GetType().Name;
}
