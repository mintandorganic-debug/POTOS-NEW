using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;

public partial class Player
{
    private CardExchangeHand cardExchange;
    public CardExchangeHand CardExchange => cardExchange ??= new CardExchangeHand(this);

    [Server]
    public void OpenCardExchange(Player target, float duration, int limit, int reveal, bool hover, bool discardOwn, bool discardTarget)
    {
        if (target == this || connectionToClient == null)
            return;

        var offered = new uint[target.cardSockets.Count];
        foreach (Card card in target.CardExchange.Cards())
            offered[card.SocketIndex] = card.netId;

        uint session = CardExchange.SwapSession + 1U;
        double end = NetworkTime.time + duration;
        CardExchange.Open(session, target, offered, end, limit, reveal, hover, discardOwn, discardTarget);
        TargetOpenCardExchange(session, target.netId, offered, end, limit, reveal, hover, discardOwn, discardTarget);
    }

    [TargetRpc]
    private void TargetOpenCardExchange(uint session, uint targetId, uint[] offered, double end,
        int limit, int reveal, bool hover, bool discardOwn, bool discardTarget)
    {
        if (!isServer && NetworkClient.spawned.TryGetValue(targetId, out NetworkIdentity identity) &&
            identity.TryGetComponent(out Player target))
            CardExchange.Open(session, target, offered, end, limit, reveal, hover, discardOwn, discardTarget);
    }

    [Command]
    internal void CmdDropExchangeCard(uint session, uint request, uint source, uint own, int slot, bool discard)
    {
        bool accepted = session == CardExchange.SwapSession && CardExchange.IsSwapOpen &&
            CardExchange.ApplyDrop(source, own, slot, discard);
        TargetResolveExchangeDrop(session, request, accepted, CardExchange.SwapRemaining);
    }

    [TargetRpc]
    private void TargetResolveExchangeDrop(uint session, uint request, bool accepted, int remaining)
    {
        CardExchange.Resolve(session, request, accepted, remaining);
    }

    [Command]
    internal void CmdCloseCardExchange(uint session) => CardExchange.Close(session);
}

public sealed class CardExchangeHand
{
    private readonly Player player;
    private readonly List<Card> cards = new();
    private CardExchangeHand target;
    private uint[] offered = Array.Empty<uint>();
    private int revealCount;

    public CardExchangeHand(Player player) => this.player = player;
    public uint SwapSession { get; private set; }
    public double SwapEndTime { get; private set; }
    public int SwapRemaining { get; private set; }
    public bool SwapRevealOnHover { get; private set; }
    public bool SwapDiscardOwn { get; private set; }
    public bool SwapDiscardTarget { get; private set; }
    public bool IsSwapOpen => target != null && target.player != null && NetworkTime.time < SwapEndTime;
    public int SlotCount => player.cardSockets.Count;
    public event Action<uint, uint, bool> SwapDropResolved;

    internal void Open(uint session, Player victim, uint[] offers, double end, int limit, int reveal,
        bool hover, bool discardOwn, bool discardTarget)
    {
        target = victim.CardExchange;
        offered = offers;
        SwapSession = session;
        SwapEndTime = end;
        SwapRemaining = limit;
        revealCount = reveal;
        SwapRevealOnHover = hover;
        SwapDiscardOwn = discardOwn;
        SwapDiscardTarget = discardTarget;
    }

    public bool TryGetSwapTarget(out CardExchangeHand victim)
    {
        victim = target;
        return IsSwapOpen;
    }

    public uint GetOfferedCardId(int slot) => slot >= 0 && slot < offered.Length ? offered[slot] : 0;

    public bool CanRevealOffer(int slot) => GetOfferedCardId(slot) != 0 &&
        (revealCount < 0 || offered.Take(slot + 1).Count(id => id != 0) <= revealCount);

    private Dictionary<uint, NetworkIdentity> Spawned => player.isServer ? NetworkServer.spawned : NetworkClient.spawned;

    public List<Card> Cards()
    {
        cards.Clear();
        foreach (NetworkIdentity identity in Spawned.Values)
            if (identity.TryGetComponent(out Card card) && IsInHand(card))
                cards.Add(card);

        cards.Sort((a, b) => a.SocketIndex.CompareTo(b.SocketIndex));
        return new List<Card>(cards);
    }

    private bool IsInHand(Card card) => card.OwnerNetId == player.netId && !card.IsInRoulette &&
        card.SocketIndex >= 0 && card.SocketIndex < SlotCount;

    public Card GetCardAt(int slot)
    {
        foreach (NetworkIdentity identity in Spawned.Values)
            if (identity.TryGetComponent(out Card card) && card.SocketIndex == slot && IsInHand(card))
                return card;

        return null;
    }

    public Card GetCardById(uint id)
    {
        return Spawned.TryGetValue(id, out NetworkIdentity identity) &&
            identity.TryGetComponent(out Card card) && IsInHand(card) ? card : null;
    }

    public bool CanGiveInSwap(Card card) => card != null && IsInHand(card) && !offered.Contains(card.netId);

    public void CmdCancelSwap(uint session)
    {
        player.CmdCloseCardExchange(session);
        if (!player.isServer)
            Close(session);
    }

    internal void Close(uint session)
    {
        if (session == SwapSession)
            target = null;
    }

    public void CmdDropSwapCard(uint session, uint request, uint source, uint own, int slot, bool discard) =>
        player.CmdDropExchangeCard(session, request, source, own, slot, discard);

    internal void Resolve(uint session, uint request, bool accepted, int remaining)
    {
        if (session != SwapSession)
            return;

        SwapRemaining = remaining;
        SwapDropResolved?.Invoke(session, request, accepted);
    }

    internal bool ApplyDrop(uint sourceId, uint ownId, int targetSlot, bool discard)
    {
        if (targetSlot == -1)
        {
            Card own = GetCardById(sourceId);
            if (!discard || !SwapDiscardOwn || own == null)
                return false;

            NetworkServer.Destroy(own.gameObject);
            return true;
        }

        Card theirs = target.GetCardById(sourceId);
        if (theirs == null || theirs.SocketIndex != targetSlot || GetOfferedCardId(targetSlot) != sourceId)
            return false;

        if (discard)
        {
            if (!SwapDiscardTarget)
                return false;

            NetworkServer.Destroy(theirs.gameObject);
            return true;
        }

        Card outgoing = GetCardById(ownId);
        if (SwapRemaining == 0 || !CanGiveInSwap(outgoing))
            return false;

        int ownSlot = outgoing.SocketIndex;
        Move(outgoing, target.player, targetSlot);
        Move(theirs, player, ownSlot);
        SwapRemaining--;
        return true;
    }

    private static void Move(Card card, Player owner, int slot)
    {
        NetworkIdentity identity = card.netIdentity;
        if (identity.connectionToClient != null)
            identity.RemoveClientAuthority();

        if (owner.connectionToClient != null)
            identity.AssignClientAuthority(owner.connectionToClient);

        card.owner = owner;
        card.SetOwner(owner.netId, slot);
    }
}
