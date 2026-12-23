namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rashmi and Ragavan, held whole with what it means.</summary>
/// <exampledoc>Rashmi and Ragavan</exampledoc>
[WholeLine]
public class RashmiAndRagavanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast your first spell during each of your turns, exile the top card of target opponent's library and create a treasure token. then you may cast the exiled card without paying its mana cost if it's a spell with mana value less than the number of artifacts you control. if you don't cast it this way, you may cast it this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [SpellOrdinal.First, SpellCountPeriod.EachTurn]))),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Ir.Position.Top],
                        Zone: new("Library", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                    1,
                    Binding: "#2")),
            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#2", "it"), "ManaValue"),
                    Ir.Comparison.Less,
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: YouControl)))),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#2", "it"), Free: true), You)),
            new Ir.Conditional(
                new Ir.IsInZone(new Ir.Reference("#2", "it"), new("Exile")),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#2", "it"), Duration: new Ir.ThisTurn()), You))),
        new Ir.ItsPhase(new("Turn", Whose: You)));
}
