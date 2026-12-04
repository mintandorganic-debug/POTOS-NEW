using System.Collections.Generic;
using System.Linq;
using CardCarouselUI;
using UnityEngine;

public sealed class CardExchangeCarousel : MonoBehaviour
{
    private readonly Vector3[] corners = new Vector3[4];
    private readonly List<CanvasGroup> groups = new();
    private List<Card> cards = new();
    private HandCarouselInstaller installer;
    private CardExchangeHand hand;
    private CardExchangeWindow window;
    private Camera viewCamera;
    private Card hiddenCard;
    private bool opened;

    private CardCarouselController Carousel => installer.Carousel;
    public bool IsOpen => opened;
    public Card CenterCard => cards.Count == 0 ? null : cards[Carousel.CurrentIndex];

    public void Configure(HandCarouselInstaller source, CardExchangeHand playerHand, CardExchangeWindow exchange, Camera camera)
    {
        installer = source;
        hand = playerHand;
        window = exchange;
        viewCamera = camera;
    }

    public void Show(Card focus)
    {
        installer.SetGazeInputEnabled(false);
        opened = true;
        Rebuild(hand.Cards(), focus);
        installer.Popup.Show();
    }

    public void Hide()
    {
        if (!opened)
            return;

        opened = false;
        Carousel.NavigationPaused = false;
        installer.Popup.Hide();
        installer.SetGazeInputEnabled(true);
    }

    public void SetExchangeHiddenCard(Card card)
    {
        hiddenCard = card;
        UpdateCardOpacity();
    }

    public void Focus(Card card)
    {
        List<Card> current = hand.Cards();
        if (!current.SequenceEqual(cards))
            Rebuild(current, card != null ? card : CenterCard);
        else if (card != null)
            Carousel.SelectCard(cards.IndexOf(card));
    }

    public bool TryGetCenterScreenRect(out Rect bounds) => TryGetBounds(Carousel.CurrentIndex, out bounds);

    public bool TryGetCardAtPointer(Vector2 pointer, out Card card, out Rect bounds)
    {
        int center = Carousel.CurrentIndex;
        if (TryGetBounds(center, out bounds) && bounds.Contains(pointer))
        {
            card = cards[center];
            return true;
        }

        for (int i = cards.Count - 1; i >= 0; i--)
        {
            if (i != center && TryGetBounds(i, out bounds) && bounds.Contains(pointer))
            {
                card = cards[i];
                return true;
            }
        }

        bounds = default;
        card = null;
        return false;
    }

    public int GetDragScrollDirection(Vector2 pointer)
    {
        if (Carousel.IsMoving || !TryGetCenterScreenRect(out Rect center) || center.Contains(pointer))
            return 0;

        int direction = pointer.x < center.center.x ? -1 : 1;
        return TryGetSideScreenRect(direction, out Rect side) && side.Contains(pointer) ? direction : 0;
    }

    public void ScrollDuringExchange(int direction) => Carousel.ScrollDuringDrag(direction);

    public bool TryGetSideScreenRect(int direction, out Rect bounds)
    {
        bounds = default;
        if (cards.Count < 2 || !TryGetCenterScreenRect(out Rect center))
            return false;

        int index = (Carousel.CurrentIndex + direction + cards.Count) % cards.Count;
        return TryGetBounds(index, out bounds) && (bounds.center.x - center.center.x) * direction > 0f;
    }

    private bool TryGetBounds(int index, out Rect bounds)
    {
        bounds = default;
        if (!opened || index < 0 || index >= cards.Count)
            return false;

        RectTransform view = Carousel.Cards[index];
        if (!view.gameObject.activeInHierarchy)
            return false;

        view.GetWorldCorners(corners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(viewCamera, corners[0]);
        Vector2 max = min;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(viewCamera, corners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    private void LateUpdate()
    {
        if (!opened)
            return;

        Carousel.NavigationPaused = window.IsBusy;
        if (!window.IsBusy)
            Focus(null);
    }

    private void Rebuild(List<Card> current, Card focus)
    {
        cards = current;
        var views = new List<RectTransform>(cards.Count);
        groups.Clear();
        foreach (Card card in cards)
        {
            var data = card.Data;
            var category = data.CardClass switch
            {
                Card.CardClass.AttackLight or Card.CardClass.AttackSteal => HandCardCategory.Attack,
                Card.CardClass.Defence => HandCardCategory.Defence,
                Card.CardClass.Sin => HandCardCategory.Sin,
                _ => HandCardCategory.Util
            };
            var info = new HandCardInfo(data.CardName, data.Sprite, data.Description, category, null, null);
            RectTransform view = installer.CardFactory.CreatePreview(info, (RectTransform)Carousel.transform, Carousel);
            views.Add(view);
            var group = view.GetComponent<CanvasGroup>();
            groups.Add(group != null ? group : view.gameObject.AddComponent<CanvasGroup>());
        }

        Carousel.SetCards(views, cards.IndexOf(focus));
        UpdateCardOpacity();
    }

    private void UpdateCardOpacity()
    {
        for (int i = 0; i < groups.Count; i++)
        {
            groups[i].alpha = cards[i] == hiddenCard ? 0f : hand.CanGiveInSwap(cards[i]) ? 1f : 0.45f;
        }
    }
}
