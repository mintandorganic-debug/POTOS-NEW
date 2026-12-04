using UnityEngine;

public abstract class CE_Base : ScriptableObject
{
    public virtual void ApplyEffect(Player attacker, Player target) => ApplyEffectToTarget(target);

    public abstract void ApplyEffectToTarget(Player player);
}