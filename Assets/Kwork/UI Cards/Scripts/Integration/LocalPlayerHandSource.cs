using Mirror;
using System.Collections.Generic;
using UnityEngine;

namespace CardCarouselUI
{
    public class LocalPlayerHandSource : IHandSource
    {
        public IReadOnlyList<HandCardInfo> GetCards()
        {
            global::GameLog.Write(
                "LocalPlayerHandSource",
                "GetCards collecting local hand cards");

            List<global::Card> cards = new();
            foreach (NetworkIdentity identity in NetworkClient.spawned.Values)
            {
                if (identity.TryGetComponent(out global::Card card) && LocalHandCardFilter.IsInLocalHand(card))
                    cards.Add(card);
            }

            cards.Sort(CompareBySocket);
            List<HandCardInfo> hand = new(cards.Count);
            foreach (global::Card card in cards)
                hand.Add(ToInfo(card));

            global::GameLog.Write(
                "LocalPlayerHandSource",
                $"GetCards localHandCards={hand.Count}");

            return hand;
        }

        private static int CompareBySocket(global::Card first, global::Card second)
        {
            int order = first.SocketIndex.CompareTo(second.SocketIndex);
            return order != 0 ? order : first.netId.CompareTo(second.netId);
        }

        private static HandCardInfo ToInfo(global::Card card)
        {
            global::CardData data = card.Data;

            global::GameLog.Write(
                "LocalPlayerHandSource",
                $"ToInfo card={(card != null ? card.name : "NULL")} netId={(card != null ? card.netId.ToString() : "NULL")} data={(data != null ? data.name : "NULL")}");

            return new HandCardInfo(
                data.CardName,
                data.Sprite,
                data.Description,
                ToCategory(data.CardClass),
                isHovered => HandCardHighlight.Set(card, isHovered),
                () =>
                {
                    global::GameLog.Write(
                        "LocalPlayerHandSource",
                        $"Card activated from hand card={(card != null ? card.name : "NULL")} netId={(card != null ? card.netId.ToString() : "NULL")}");

                    return card != null && card.PlayFromHand();
                },
                card.netId);
        }

        private static HandCardCategory ToCategory(global::Card.CardClass cardClass)
        {
            switch (cardClass)
            {
                case global::Card.CardClass.AttackLight:
                case global::Card.CardClass.AttackSteal:
                    return HandCardCategory.Attack;

                case global::Card.CardClass.Defence:
                    return HandCardCategory.Defence;

                case global::Card.CardClass.Sin:
                    return HandCardCategory.Sin;

                default:
                    return HandCardCategory.Util;
            }
        }
    }
}
