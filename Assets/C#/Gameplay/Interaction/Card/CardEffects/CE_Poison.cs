using UnityEngine;

[CreateAssetMenu(menuName = "Game/Card Effects/Card Exchange")]
public class CE_Poison : CE_Base
{
    [SerializeField, Min(1f)] private float duration = 10f;
    [SerializeField, Min(1)] private int swapCards = 3;
    [Tooltip("-1 reveals all cards, 0 keeps all closed.")]
    [SerializeField, Min(-1)] private int revealCards;
    [SerializeField] private bool revealOnHover = true;
    [SerializeField] private bool discardOwnCards = true;
    [SerializeField] private bool discardTargetCards = true;

    public override void ApplyEffectToTarget(Player player) { }

    public override void ApplyEffect(Player attacker, Player target)
    {
        if (attacker != null && target != null)
            attacker.OpenCardExchange(target, duration, swapCards, revealCards, revealOnHover, discardOwnCards, discardTargetCards);
    }
}
