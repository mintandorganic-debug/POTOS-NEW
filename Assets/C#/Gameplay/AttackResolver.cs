using Mirror;
using System.Collections;
using UnityEngine;

public class AttackResolver
{
    private readonly IAttackResolverContext context;
    private readonly AttackState state;

    public AttackResolver(
        IAttackResolverContext context,
        AttackState state,
        float defenseTime)
    {
        this.context = context;
        this.state = state;
    }

    public IEnumerator Run()
    {
        Player victim = state.Target != null
            ? state.Target.GetComponentInParent<Player>()
            : null;

        if (victim == null || state.Card == null || state.Attacker == null)
        {
            context.CancelSequence();
            yield break;
        }

        Card defenseCard = state.DefenseCard;

        if (defenseCard != null)
        {
            Player defender = state.Defender != null
                ? state.Defender
                : victim;

            context.StartDefenseSequence(
                defenseCard,
                defender);

            context.ReleaseAttackRoutine();
            yield break;
        }

        Card card = state.Card;
        Player attacker = state.Attacker;

        context.TriggerAttackAnimation(
            attacker.netIdentity,
            false,
            victim.netIdentity);
        state.Target.Attack(card, attacker);

        AttackSequence.Instance?.RpcPlaySequenceAudio(
            AttackSequence.GetCardAudioKey(card),
            1,
            attacker.netIdentity);

        if (card.Data != null &&
            card.Data.CardClass != Card.CardClass.AttackSteal &&
            card.Data.cardEffect != null)
        {
            card.Data.cardEffect.ApplyEffectToTarget(victim);
        }

        if (victim.netIdentity.connectionToClient != null)
        {
            context.StartDamagePass(
                victim.netIdentity.connectionToClient,
                victim.netIdentity);
        }

        context.StartAttackVortex(card, attacker);
        context.ReleaseAttackRoutine();
        yield break;
    }
}
