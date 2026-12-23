namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Soulfire Eruption, held whole with what it means.</summary>
/// <exampledoc>Soulfire Eruption</exampledoc>
[WholeLine]
public class SoulfireEruptionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose any number of target creatures, planeswalkers, and/or players. for each of them, exile the top card of your library, then ", Nib.This, " deals damage equal to that card's mana value to that permanent or player. you may play the exiled cards until the end of your next turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Any]),
                        new Ir.Special("AnyNumber"),
                        Binding: "#1")]),
            new Ir.ForEachOf(
                Steps(
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                            1)),
                    new Ir.DealDamage(
                        ThisCard,
                        [
                            new(
                                new Ir.CharacteristicOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), "ManaValue"),
                                new Ir.Reference("#1", "that permanent or player"))])),
                new Ir.CountOf(new Ir.Reference("#1", "them"))),
            new Ir.Lasting(
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                                Zone: new("Exile")))),
                    You),
                new Ir.UntilPhase(new("Turn", "End", You, true)))));
}
