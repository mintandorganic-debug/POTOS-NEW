using System;
using System.Collections;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class SlotRewardStage : NetworkBehaviour
{
    private const int RewardCount = 3;
    private const int HandLimit = 5;

    [SerializeField] private GameObject machinePrefab;
    [SerializeField] private SlotRewardView rewardView;
    [SerializeField] private Transform tableHole;
    [SerializeField] private Vector3 machineOffset;
    [SerializeField, Min(0.01f)] private float openingDiameter = 0.55f;
    [SerializeField, Min(0.01f)] private float machineHeight = 0.52f;
    [SerializeField, Min(0.01f)] private float machineScale = 2.0f;
    [SerializeField, Min(0f)] private float resultHold = 0.3f;
    [SerializeField, Min(0.05f)] private float liftDuration = 0.65f;
    [SerializeField, Min(0.01f)] private float liftDepth = 0.7f;
    [SerializeField, Range(0f, 1f)] private float emptyChance = 0.25f;
    [SerializeField, Min(10f)] private float choiceTimeout = 40f;

    private readonly int[] rewards = new int[RewardCount];
    private readonly HashSet<int> occupiedSockets = new();
    private Player activePlayer;
    private Action finished;
    private double deadline;
    private double claimTime;
    private uint round;
    private bool hasSpun;

    private GameObject machineInstance;
    private Coroutine machineAnimation;

    public Transform TableHole => tableHole;

    [Server]
    public bool Begin(Player player, Action onFinished)
    {
        if (machinePrefab == null || machinePrefab.GetComponentInChildren<SlotMachine>() == null ||
            rewardView == null || tableHole == null ||
            player == null || player.CardTemplate == null || player.connectionToClient == null)
        {
            return false;
        }

        activePlayer = player;
        finished = onFinished;
        hasSpun = false;
        deadline = NetworkTime.time + choiceTimeout;
        round++;
        TargetOffer(player.connectionToClient, round);
        return true;
    }

    [ServerCallback]
    private void Update()
    {
        if (finished != null && (activePlayer == null || activePlayer.connectionToClient == null ||
            NetworkTime.time >= deadline))
            Finish();
    }

    [Server]
    public bool Finish()
    {
        if (finished == null)
            return false;

        Action callback = finished;
        finished = null;
        activePlayer = null;
        RpcClose(round);
        callback();
        return true;
    }

    [Server]
    private bool IsActiveSender(uint requestRound, NetworkConnectionToClient sender)
    {
        return finished != null && requestRound == round && activePlayer != null &&
               sender != null && sender == activePlayer.connectionToClient;
    }

    [Command(requiresAuthority = false)]
    public void CmdSpin(uint requestRound, NetworkConnectionToClient sender = null)
    {
        if (!IsActiveSender(requestRound, sender) || hasSpun)
            return;

        IReadOnlyList<CardData> cardTypes = activePlayer.CardTemplate.AvailableTypes;
        List<int> validTypes = new();
        if (cardTypes != null)
        {
            for (int i = 0; i < cardTypes.Count; i++)
            {
                if (cardTypes[i] != null)
                    validTypes.Add(i);
            }
        }

        for (int i = 0; i < RewardCount; i++)
        {
            rewards[i] = validTypes.Count == 0 || emptyChance >= 1f ||
                         (emptyChance > 0f && UnityEngine.Random.value < emptyChance)
                ? -1
                : validTypes[UnityEngine.Random.Range(0, validTypes.Count)];
        }

        hasSpun = true;
        float spinTime = machinePrefab.GetComponentInChildren<SlotMachine>().MaximumSpinDuration;
        claimTime = NetworkTime.time + liftDuration * 2f + spinTime + resultHold;
        deadline = claimTime + choiceTimeout;
        RpcSpin(round, activePlayer.netId, activePlayer.transform.position, (int[])rewards.Clone());
    }

    [Command(requiresAuthority = false)]
    public void CmdClaim(uint requestRound, int rewardIndex, uint replacementId,
        NetworkConnectionToClient sender = null)
    {
        if (!IsActiveSender(requestRound, sender))
            return;

        uint addedId = 0;
        if (hasSpun && NetworkTime.time >= claimTime &&
            rewardIndex >= 0 && rewardIndex < RewardCount && rewards[rewardIndex] >= 0)
        {
            int socket = FindSocket(replacementId, out Card previous);
            if (socket >= 0)
            {
                Card added = activePlayer.PrepareRewardCard(rewards[rewardIndex]);
                if (added != null)
                {
                    rewards[rewardIndex] = -1;
                    if (previous != null)
                        NetworkServer.Destroy(previous.gameObject);

                    activePlayer.PlaceRewardCard(added, socket);
                    addedId = added.netId;
                }
            }
        }

        TargetClaimed(sender, round, rewardIndex, addedId);
    }

    [Server]
    private int FindSocket(uint replacementId, out Card previous)
    {
        previous = null;
        occupiedSockets.Clear();
        int handCount = 0;

        foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
        {
            if (!identity.TryGetComponent(out Card card) || card.OwnerNetId != activePlayer.netId)
                continue;

            handCount++;
            occupiedSockets.Add(card.SocketIndex);
            if (card.netId == replacementId && !card.IsInRoulette)
                previous = card;
        }

        if (activePlayer.cardSockets == null)
            return -1;

        int socketCount = Mathf.Min(HandLimit, activePlayer.cardSockets.Count);
        if (handCount == HandLimit)
        {
            return previous != null && previous.SocketIndex >= 0 && previous.SocketIndex < socketCount &&
                   activePlayer.cardSockets[previous.SocketIndex] != null
                ? previous.SocketIndex
                : -1;
        }

        if (handCount > HandLimit || replacementId != 0)
            return -1;

        for (int socket = 0; socket < socketCount; socket++)
        {
            if (activePlayer.cardSockets[socket] != null && !occupiedSockets.Contains(socket))
                return socket;
        }

        return -1;
    }

    [Command(requiresAuthority = false)]
    public void CmdFinish(uint requestRound, NetworkConnectionToClient sender = null)
    {
        if (IsActiveSender(requestRound, sender))
            Finish();
    }

    [TargetRpc]
    private void TargetOffer(NetworkConnection target, uint requestRound)
    {
        rewardView.Offer(this, requestRound);
    }

    [ClientRpc]
    private void RpcSpin(uint requestRound, uint playerId, Vector3 playerPosition, int[] result)
    {
        StopMachine();

        Player player = NetworkClient.spawned.TryGetValue(playerId, out NetworkIdentity identity)
            ? identity.GetComponent<Player>()
            : null;

        bool isRecipient = player != null && player.isLocalPlayer;
        IReadOnlyList<CardData> types = player != null && player.CardTemplate != null
            ? player.CardTemplate.AvailableTypes
            : null;

        CardData[] cards = new CardData[result.Length];
        for (int i = 0; i < result.Length; i++)
        {
            if (types != null && result[i] >= 0 && result[i] < types.Count)
                cards[i] = types[result[i]];
        }

        machineAnimation = StartCoroutine(PlayMachine(requestRound, playerPosition, cards, isRecipient));
    }

    private IEnumerator PlayMachine(uint requestRound, Vector3 playerPosition, CardData[] cards, bool isRecipient)
    {
        Vector3 direction = Vector3.ProjectOnPlane(tableHole.position - playerPosition, Vector3.up);
        Quaternion rotation = direction.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(direction, Vector3.up)
            : tableHole.rotation;

        machineInstance = Instantiate(machinePrefab, Vector3.zero, Quaternion.identity);
        SlotMachine machine = machineInstance.GetComponentInChildren<SlotMachine>();
        Transform lift = machineInstance.transform;
        Bounds housing = machine.PrepareForTable();
        float footprint = new Vector2(housing.size.x, housing.size.z).magnitude;
        float fit = Mathf.Min(openingDiameter / Mathf.Max(footprint, 0.001f),
            machineHeight / Mathf.Max(housing.size.y, 0.001f)) * machineScale;
        lift.localScale *= fit;

        Vector3 baseCenter = new Vector3(housing.center.x, housing.min.y, housing.center.z);
        Vector3 raised = tableHole.position + rotation * (machineOffset - baseCenter * fit);
        Vector3 lowered = raised - Vector3.up * Mathf.Max(liftDepth, housing.size.y * fit + 0.02f);
        lift.SetPositionAndRotation(lowered, rotation);

        yield return MoveLift(lift, lowered, raised);

        Sprite[] faces = new Sprite[cards.Length];
        for (int i = 0; i < faces.Length; i++)
            faces[i] = cards[i] != null ? cards[i].Sprite : null;

        machine.Spin(faces);
        float spinDeadline = Time.time + machine.MaximumSpinDuration + 0.5f;
        yield return new WaitWhile(() => machine != null && machine.IsSpinning && Time.time < spinDeadline);
        yield return new WaitForSeconds(resultHold);
        if (isRecipient)
            rewardView.Reveal(requestRound, cards, machine.PayoutPosition, liftDuration);

        yield return MoveLift(lift, raised, lowered);

        Destroy(machineInstance);
        machineInstance = null;
        machineAnimation = null;
    }

    private IEnumerator MoveLift(Transform lift, Vector3 from, Vector3 to)
    {
        for (float elapsed = 0f; elapsed < liftDuration; elapsed += Time.deltaTime)
        {
            lift.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / liftDuration));
            yield return null;
        }

        lift.position = to;
    }

    [TargetRpc]
    private void TargetClaimed(NetworkConnection target, uint requestRound, int rewardIndex, uint addedId)
    {
        rewardView.Claimed(requestRound, rewardIndex, addedId);
    }

    [ClientRpc]
    private void RpcClose(uint requestRound)
    {
        StopMachine();
        rewardView.Close(requestRound);
    }

    public override void OnStopClient()
    {
        StopMachine();
        if (rewardView != null)
            rewardView.Close();
        base.OnStopClient();
    }

    private void StopMachine()
    {
        if (machineAnimation != null)
        {
            StopCoroutine(machineAnimation);
            machineAnimation = null;
        }

        if (machineInstance != null)
        {
            Destroy(machineInstance);
            machineInstance = null;
        }
    }
}
