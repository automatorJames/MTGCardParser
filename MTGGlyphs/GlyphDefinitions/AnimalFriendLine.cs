namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Animal Friend, held whole with what it means.</summary>
/// <exampledoc>Animal Friend</exampledoc>
[WholeLine]
public class AnimalFriendLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature has \"whenever this creature attacks, create a 1/1 green squirrel creature token. put a +1/+1 counter on that token for each aura and equipment attached to this creature other than ", Nib.This];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["Attacks"]),
                Steps(
                    new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Squirrel"], ["Green"], 1, 1), 1),
                    new Ir.LetVariable(
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])),
                            new("+1/+1", new Ir.Variable("X"))),
                        "X",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CreatureType.Aura, CreatureType.Equipment],
                                    With: [
                                        new Ir.Related(Ir.Relation.AttachedTo, ThisCard),
                                        new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#granter", "{this}"))]))))))));
}
