namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lucius the Eternal, held whole with what it means.</summary>
/// <exampledoc>Lucius the Eternal</exampledoc>
[WholeLine]
public class LuciusTheEternalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["armour of shrieking souls — when ", Nib.This, " dies, exile it and choose target creature an opponent controls. when that creature leaves the battlefield, return this card from exile to the battlefield under its owner's control"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "Armour of Shrieking Souls",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["Dies"]),
            Steps(
                new Ir.Exile(ThisCard),
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#2")]),
                new Ir.Delayed(
                    new Ir.ObjectEvent(new Ir.Reference("#2", "that creature"), ["LeavesTheBattlefield"]),
                    // "Return this card from exile": it stays where it is if it has gone elsewhere since.
                    new Ir.Conditional(new Ir.IsInZone(ThisCard, new("Exile")), new Ir.ChangeZone(ThisCard, new("Battlefield")))))));
}
