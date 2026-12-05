public interface IAttackLifecycleContext
{
    bool HasAttackRoutine { get; }
    void StopAttackRoutine();
    void ReleaseAttackRoutine();
    void StartAttackPreparation(Mirror.NetworkIdentity attackerIdentity, string actionId);
    void ShowAttackTimer(float time);
    void HideAttackTimer();
    void TriggerAttackAnimation(
        Mirror.NetworkIdentity attackerIdentity,
        bool isBlocked,
        Mirror.NetworkIdentity defenderIdentity);
    void CancelAttackAnimation(Mirror.NetworkIdentity attackerIdentity);
}
