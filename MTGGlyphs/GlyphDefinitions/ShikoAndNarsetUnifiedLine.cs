namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shiko and Narset, Unified, held whole with what it means.</summary>
/// <exampledoc>Shiko and Narset, Unified</exampledoc>
[WholeLine]
public class ShikoAndNarsetUnifiedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["flurry — whenever you cast your second spell each turn, copy that spell if it targets a permanent or player, and you may choose new targets for the copy. if you don't copy a spell this way, draw a card"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Flurry",
        new Ir.TriggeredAbility(
            new Ir.SpellCastEvent(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Spell], [SpellOrdinal.Second, SpellCountPeriod.EachTurn]),
                    Binding: "#1")),
            Steps(
                Steps(),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Spell],
                                With: [
                                    new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "it")),
                                    new Ir.Targeting(
                                        new Ir.Union(
                                            [
                                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent])),
                                                Player(Ir.PlayerKind.AnyPlayer)],
                                            Ir.Connective.Or))]))),
                    Steps(
                        new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell]))),
                        new Ir.Optional(
                            new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                            You)),
                    new Ir.Draw(You, 1)))));
}
