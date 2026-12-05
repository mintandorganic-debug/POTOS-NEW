using Mirror;

public interface IAttackResolverContext
{
    void TriggerAttackAnimation(
        NetworkIdentity attackerIdentity,
        bool isBlocked,
        NetworkIdentity defenderIdentity);
    void StartDamagePass(NetworkConnectionToClient connection, NetworkIdentity victimIdentity);
    void StartAttackVortex(Card card, Player attackPlayer);
    void StartDefenseSequence(Card defenseCard, Player defensePlayer);
    void CancelSequence();
    void ReleaseAttackRoutine();
}
