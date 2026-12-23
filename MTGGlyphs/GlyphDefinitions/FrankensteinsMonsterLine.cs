namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Frankenstein's Monster, held whole with what it means.</summary>
/// <exampledoc>Frankenstein's Monster</exampledoc>
[WholeLine]
public class FrankensteinsMonsterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, exile x creature cards from your graveyard. if you can't, put this creature into its owner's graveyard instead of onto the battlefield. for each creature card exiled this way, this creature enters with a +2/+0, +1/+1, or +0/+2 counter on it"];

    // Entry price: exile x creature cards or go to the graveyard; then x counters, each +2/+0, +1/+1 or +0/+2.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(ThisCard, new Ir.EntersBattlefield(ThisCard)),
                    Steps(
                        new Ir.Instead(
                            new Ir.Exile(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Count,
                                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                                    new Ir.Variable("X")))),
                        new Ir.Conditional(new Ir.OutcomeCondition(null, "Did"), new Ir.ChangeZone(ThisCard, new("Battlefield"))),
                        new Ir.Conditional(new Ir.OutcomeCondition(null, "DidNot"), new Ir.ChangeZone(ThisCard, new("Graveyard")))))),
            new Ir.ReplacementAbility(
                new Ir.EntersBattlefield(
                    ThisCard,
                    With: [
                        new Ir.ForEachOf(
                            new Ir.ChoiceOf(
                                [
                                    new Ir.PutCounters(ThisCard, new("+2/+0", 1)),
                                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
                                    new Ir.PutCounters(ThisCard, new("+0/+2", 1))]),
                            new Ir.Variable("X"))]))]);
}
