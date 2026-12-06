using Mirror;

public interface IAttackResolverContext
{
    void TriggerAttackAnimation(
        NetworkIdentity attackerIdentity,
        bool isBlocked,
        NetworkIdentity defenderIdentity);
    void StartDamagePass(
        NetworkConnectionToClient connection,
        NetworkIdentity victimIdentity,
        int shaderIn);
    void StealChips(Player attacker, Player victim);
    void StartAttackVortex(Card card, Player attackPlayer);
    void StartDefenseSequence(Card defenseCard, Player defensePlayer);
    void CancelSequence();
    void ReleaseAttackRoutine();
}
