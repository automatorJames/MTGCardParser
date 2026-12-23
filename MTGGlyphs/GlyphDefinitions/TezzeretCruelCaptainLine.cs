namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tezzeret, Cruel Captain, held whole with what it means.</summary>
/// <exampledoc>Tezzeret, Cruel Captain</exampledoc>
[WholeLine]
public class TezzeretCruelCaptainLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−7]: you get an emblem with \"at the beginning of combat on your turn, put three +1/+1 counters on target artifact you control. if it's not a creature, it becomes a 0/0 robot artifact creature"];

    // The emblem's combat trigger puts three +1/+1 counters on target artifact you control, animating it as a 0/0 Robot if it isn't a creature.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -7,
        new Ir.CreateEmblem(
            You,
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Artifact], Controller: YouControl),
                            Binding: "#1"),
                        new("+1/+1", 3)),
                    new Ir.Conditional(
                        new Ir.IsKind(new Ir.Reference("#1", "it", "artifact"), [CardType.Creature], true),
                        new Ir.Animate(
                            new Ir.Reference("#1", "it", "artifact"),
                            0,
                            0,
                            Subtypes: ["Robot"],
                            Types: ["Artifact", "Creature"]))))));
}
