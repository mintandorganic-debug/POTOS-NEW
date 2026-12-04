using System.Collections.Generic;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class CardExchangeWindow : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform targetRow;
    [SerializeField] private CardExchangeCard cardTemplate;
    [SerializeField] private Button cancelButton;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text counterText;
    [SerializeField] private Transform discardHole;

    [Header("Visual")]
    [SerializeField] private Texture cardBack;
    [SerializeField, Min(1f)] private float offeredCardScale = 1.25f;
    [SerializeField, Min(1f)] private float discardZoneRadius = 35f;
    [SerializeField, Min(0.01f)] private float spreadDuration = 0.32f;
    [SerializeField, Min(0.01f)] private float flightDuration = 0.28f;

    private const float DragScrollDelay = 0.45f;

    private sealed class Offer
    {
        public int Slot;
        public CardExchangeCard View;
        public uint DisplayedId;
        public Vector2 Position;
        public bool Available;
        public bool Used;
        public Texture ReturnedFace;
        public bool Occupied => Available || ReturnedFace != null;
        public bool Seen;
    }

    private readonly List<Offer> offers = new();
    private Player player;
    private CardExchangeHand hand;
    private CardExchangeHand target;
    private CardExchangeCarousel carousel;
    private Camera playerCamera;
    private RectTransform overlay;
    private Quaternion cameraRotation;
    private TMP_Text discardIndicator;
    private uint session;
    private uint dismissedSession;
    private uint dropRequest;
    private bool carouselWasOpen;
    private float spread;
    private Offer sourceOffer;
    private Card ownSource;
    private Vector2 ownPress;
    private Rect ownPressBounds;
    private CardExchangeCard carried;
    private CardExchangeCard outgoing;
    private bool waiting;
    private bool animating;
    private bool accepted;
    private bool discarding;
    private float sentAt;
    private float flightStart;
    private int dragScrollDirection;
    private float dragScrollElapsed;
    private Vector2 grabOffset;
    private Vector2 flightFrom;
    private Vector2 flightTo;
    private Vector2 outgoingFrom;
    private Vector2 outgoingSize;
    private uint focusAfterDrop;

    public bool IsOpen => target != null;
    public bool IsBusy => carried != null || ownSource != null;

    public void Configure(CanvasGroup group, RectTransform row, CardExchangeCard template,
        Button cancel, TMP_Text timer, TMP_Text counter, Transform hole, Texture back)
    {
        canvasGroup = group;
        targetRow = row;
        cardTemplate = template;
        cancelButton = cancel;
        timerText = timer;
        counterText = counter;
        discardHole = hole;
        cardBack = back;
    }

    private void Awake()
    {
        overlay = (RectTransform)transform;
        cardTemplate.gameObject.SetActive(false);
        cancelButton.onClick.AddListener(Cancel);
        SetVisible(false);

        discardIndicator = Instantiate(counterText, transform);
        discardIndicator.text = "DISCARD";
        discardIndicator.textWrappingMode = TextWrappingModes.NoWrap;
        discardIndicator.color = new Color(1f, 0.65f, 0.42f);
        discardIndicator.raycastTarget = false;
        discardIndicator.rectTransform.anchorMin = discardIndicator.rectTransform.anchorMax = overlay.pivot;
        AddBinPart(new Vector2(0f, 27f), new Vector2(12f, 13f));
        AddBinPart(new Vector2(0f, 36f), new Vector2(17f, 3f));
        AddBinPart(new Vector2(0f, 39f), new Vector2(5f, 3f));
        discardIndicator.gameObject.SetActive(false);
    }

    public void Initialize(Player owner, CardExchangeHand sessionHand, CardExchangeCarousel handCarousel, Camera camera)
    {
        Close();
        if (hand != null)
            hand.SwapDropResolved -= OnDropResolved;

        player = owner;
        hand = sessionHand;
        carousel = handCarousel;
        playerCamera = camera;
        dismissedSession = 0;

        if (hand != null)
            hand.SwapDropResolved += OnDropResolved;
    }

    private void OnDestroy()
    {
        if (hand != null)
            hand.SwapDropResolved -= OnDropResolved;
    }

    private void Update()
    {
        if (hand == null || carousel == null)
            return;

        if (hand.IsSwapOpen && hand.SwapSession != dismissedSession && hand.TryGetSwapTarget(out CardExchangeHand victim))
        {
            if (target != victim || session != hand.SwapSession)
                Open(victim);
        }
        else if (!waiting && !animating)
        {
            Close();
            return;
        }

        if (target == null)
        {
            Close();
            return;
        }

        timerText.text = Mathf.Max(0, Mathf.CeilToInt((float)(hand.SwapEndTime - NetworkTime.time))).ToString();
        counterText.text = $"Swaps left  {hand.SwapRemaining}\nClick or scroll to choose";
        RefreshOffers();
        LayoutOffers();

        if (animating)
        {
            AnimateDrop();
            return;
        }

        if (waiting)
        {
            if (Time.unscaledTime - sentAt > 4f)
                StartFlight(false);

            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsBusy)
                ClearDrag();
            else
                Cancel();

            return;
        }

        UpdatePointer();
    }

    private void Open(CardExchangeHand victim)
    {
        Close();
        target = victim;
        session = hand.SwapSession;
        spread = 0f;
        carouselWasOpen = carousel.IsOpen;
        carousel.Show(null);
        player.cameraController.enabled = false;
        cameraRotation = playerCamera.transform.localRotation;
        playerCamera.transform.LookAt(discardHole.position);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SetVisible(true);

        for (int slot = 0; slot < victim.SlotCount; slot++)
        {
            if (hand.GetOfferedCardId(slot) == 0)
                continue;

            offers.Add(new Offer { Slot = slot, View = CreateCard(targetRow, cardBack) });
        }
    }

    private void Close()
    {
        if (ReferenceEquals(target, null))
            return;

        ClearDrag();
        foreach (Offer offer in offers)
            Destroy(offer.View.gameObject);

        offers.Clear();
        target = null;
        SetVisible(false);
        if (!carouselWasOpen)
            carousel.Hide();

        if (player != null)
        {
            playerCamera.transform.localRotation = cameraRotation;
            player.cameraController.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Cancel()
    {
        if (!IsOpen || IsBusy)
            return;

        dismissedSession = session;
        hand.CmdCancelSwap(session);
        Close();
    }

    private void LayoutOffers()
    {
        spread = Mathf.MoveTowards(spread, 1f, Time.unscaledDeltaTime / spreadDuration);
        float eased = Mathf.SmoothStep(0f, 1f, spread);
        const float gap = 13f;
        float width = cardTemplate.Rect.rect.width;
        float usableWidth = Mathf.Min(targetRow.rect.width, overlay.rect.width * 0.88f);
        int count = 0;
        foreach (Offer offer in offers)
            if (offer.Occupied || offer == sourceOffer)
                count++;

        float scale = Mathf.Min(offeredCardScale, usableWidth / Mathf.Max(width, count * (width + gap)));
        float step = (width + gap) * scale;
        int index = 0;
        foreach (Offer offer in offers)
        {
            if (!offer.Occupied && offer != sourceOffer)
                continue;

            offer.Position = Vector2.right * ((index++ - (count - 1) * 0.5f) * step);
            RectTransform rect = offer.View.Rect;
            rect.anchoredPosition = spread < 1f
                ? offer.Position * eased
                : Vector2.Lerp(rect.anchoredPosition, offer.Position, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
            rect.localScale = Vector3.one * scale;
        }
    }

    private void RefreshOffers()
    {
        foreach (Offer offer in offers)
        {
            if (offer.ReturnedFace != null)
            {
                offer.View.gameObject.SetActive(offer != sourceOffer);
                continue;
            }

            Card card = target.GetCardAt(offer.Slot);
            uint id = card != null && !card.IsInRoulette ? card.netId : 0;
            offer.Available = !offer.Used && id != 0 && id == hand.GetOfferedCardId(offer.Slot);
            if (offer.DisplayedId != id)
            {
                offer.DisplayedId = id;
                offer.Seen = false;
                offer.View.Show(offer.Available && hand.CanRevealOffer(offer.Slot) && !hand.SwapRevealOnHover
                    ? GetFace(card) ?? cardBack
                    : cardBack);
            }

            offer.View.gameObject.SetActive(offer.Available && offer != sourceOffer);
        }
    }

    private void UpdatePointer()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        Vector2 pointer = mouse.position.ReadValue();
        Vector2 position = InOverlay(pointer);
        if (carried != null)
        {
            carried.Rect.anchoredPosition = position + grabOffset;
            bool canDiscard = sourceOffer != null ? hand.SwapDiscardTarget : hand.SwapDiscardOwn;
            bool holeOnScreen = TryGetHole(out Vector2 hole);
            bool atHole = canDiscard && holeOnScreen &&
                (carried.Rect.anchoredPosition - hole).sqrMagnitude <= discardZoneRadius * discardZoneRadius;
            discardIndicator.gameObject.SetActive(atHole);
            if (atHole)
            {
                discardIndicator.rectTransform.anchoredPosition = hole + Vector2.up * 32f;
                discardIndicator.transform.SetAsLastSibling();
            }

            if (mouse.leftButton.wasReleasedThisFrame)
                Drop(pointer, atHole);
            else if (!mouse.leftButton.isPressed)
                ClearDrag();
            else
                UpdateDragScroll(pointer, !atHole && sourceOffer != null && hand.SwapRemaining > 0);

            return;
        }

        if (ownSource != null)
        {
            if (!mouse.leftButton.isPressed)
            {
                carousel.Focus(ownSource);
                ownSource = null;
            }
            else if (hand.SwapDiscardOwn && (position - ownPress).sqrMagnitude >= 36f)
            {
                Vector2 origin = InOverlay(ownPressBounds.center);
                StartDrag(GetFace(ownSource) ?? cardBack, origin, ownPress, InOverlaySize(ownPressBounds));
                carried.Rect.anchoredPosition = position + grabOffset;
                carousel.SetExchangeHiddenCard(ownSource);
            }

            return;
        }

        for (int i = offers.Count - 1; i >= 0; i--)
        {
            Offer offer = offers[i];
            if (!offer.View.gameObject.activeSelf || !offer.Available ||
                !RectTransformUtility.RectangleContainsScreenPoint(offer.View.Rect, pointer))
                continue;

            if (!offer.Seen && hand.SwapRevealOnHover && hand.CanRevealOffer(offer.Slot))
            {
                Texture face = GetFace(target.GetCardAt(offer.Slot));
                if (face != null)
                {
                    offer.Seen = true;
                    offer.View.Reveal(face);
                }
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                sourceOffer = offer;
                Vector2 origin = InOverlay(RectTransformUtility.WorldToScreenPoint(null, offer.View.Rect.position));
                StartDrag(offer.View.Texture, origin, position, offer.View.Rect.rect.size * offer.View.Rect.localScale.x);
                offer.View.gameObject.SetActive(false);
            }
            return;
        }

        if (mouse.leftButton.wasPressedThisFrame &&
            carousel.TryGetCardAtPointer(pointer, out Card card, out Rect bounds) && !card.IsInRoulette)
        {
            ownSource = card;
            ownPress = position;
            ownPressBounds = bounds;
        }
    }

    private void UpdateDragScroll(Vector2 pointer, bool canScroll)
    {
        int direction = canScroll ? carousel.GetDragScrollDirection(pointer) : 0;
        if (direction != dragScrollDirection)
        {
            dragScrollDirection = direction;
            dragScrollElapsed = 0f;
        }

        if (direction == 0)
            return;

        dragScrollElapsed += Time.unscaledDeltaTime;
        if (dragScrollElapsed < DragScrollDelay)
            return;

        dragScrollElapsed = 0f;
        carousel.ScrollDuringExchange(direction);
    }

    private void StartDrag(Texture texture, Vector2 origin, Vector2 pointer, Vector2 size)
    {
        carried = CreateCard(overlay, texture);
        carried.Rect.sizeDelta = size;
        carried.Rect.anchoredPosition = origin;
        grabOffset = origin - pointer;
    }

    private void Drop(Vector2 pointer, bool atHole)
    {
        discardIndicator.gameObject.SetActive(false);
        Card center = carousel.CenterCard;
        bool hasCenter = carousel.TryGetCenterScreenRect(out Rect centerBounds);
        bool overCenter = !atHole && hasCenter && centerBounds.Contains(pointer);
        bool exchange = overCenter && sourceOffer != null && hand.SwapRemaining > 0 && hand.CanGiveInSwap(center);

        flightFrom = carried.Rect.anchoredPosition;
        discarding = atHole;
        if (overCenter && ownSource != null)
        {
            flightTo = InOverlay(centerBounds.center);
            focusAfterDrop = ownSource.netId;
            StartFlight(true);
            return;
        }

        if (!atHole && !exchange)
        {
            StartFlight(false);
            return;
        }

        uint sourceId = sourceOffer != null ? hand.GetOfferedCardId(sourceOffer.Slot) : ownSource.netId;
        if (atHole)
        {
            TryGetHole(out flightTo);
        }
        else if (carousel.TryGetCenterScreenRect(out Rect bounds))
        {
            flightTo = InOverlay(bounds.center);
            outgoingFrom = flightTo;
            outgoing = CreateCard(overlay, GetFace(center) ?? cardBack);
            outgoingSize = InOverlaySize(bounds);
            outgoing.Rect.sizeDelta = outgoingSize;
            outgoing.Rect.anchoredPosition = outgoingFrom;
            carousel.SetExchangeHiddenCard(center);
            focusAfterDrop = sourceId;
        }

        waiting = true;
        sentAt = Time.unscaledTime;
        hand.CmdDropSwapCard(session, ++dropRequest, sourceId, exchange ? center.netId : 0,
            sourceOffer?.Slot ?? -1, atHole);
    }

    private void OnDropResolved(uint resolvedSession, uint request, bool succeeded)
    {
        if (waiting && resolvedSession == session && request == dropRequest)
            StartFlight(succeeded);
    }

    private void StartFlight(bool succeeded)
    {
        waiting = false;
        accepted = succeeded;
        if (succeeded && sourceOffer != null)
        {
            sourceOffer.Used = true;
            sourceOffer.Available = false;
            if (outgoing != null)
            {
                sourceOffer.ReturnedFace = outgoing.Texture;
                sourceOffer.View.Show(sourceOffer.ReturnedFace);
                sourceOffer.View.SetLocked();
            }
        }
        flightStart = Time.unscaledTime;
        animating = true;
        if (!succeeded)
        {
            if (outgoing != null)
                Destroy(outgoing.gameObject);

            outgoing = null;
            flightTo = sourceOffer != null
                ? GetOfferPosition(sourceOffer)
                : InOverlay(ownPressBounds.center);
        }
    }

    private void AnimateDrop()
    {
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - flightStart) / flightDuration));
        carried.Rect.anchoredPosition = Vector2.Lerp(flightFrom, flightTo, t);

        if (accepted && discarding)
            carried.Rect.localScale = Vector3.one * (1f - t);

        if (outgoing != null)
        {
            outgoing.Rect.anchoredPosition = Vector2.Lerp(outgoingFrom, GetOfferPosition(sourceOffer), t);
            outgoing.Rect.sizeDelta = Vector2.Lerp(outgoingSize,
                sourceOffer.View.Rect.rect.size * sourceOffer.View.Rect.localScale.x, t);
        }

        if (t < 1f)
            return;

        if (accepted && focusAfterDrop != 0)
        {
            Card received = hand.GetCardById(focusAfterDrop);
            if (received == null && Time.unscaledTime - flightStart < 2f)
                return;

            carousel.Focus(received);
        }

        ClearDrag();
        RefreshOffers();
    }

    private void ClearDrag()
    {
        if (carried != null)
        {
            carried.gameObject.SetActive(false);
            Destroy(carried.gameObject);
        }
        if (outgoing != null)
        {
            outgoing.gameObject.SetActive(false);
            Destroy(outgoing.gameObject);
        }

        sourceOffer = null;
        ownSource = null;
        dragScrollDirection = 0;
        dragScrollElapsed = 0f;
        carried = null;
        outgoing = null;
        waiting = false;
        animating = false;
        focusAfterDrop = 0;
        carousel.SetExchangeHiddenCard(null);
        discardIndicator.gameObject.SetActive(false);
    }

    private CardExchangeCard CreateCard(RectTransform parent, Texture texture)
    {
        CardExchangeCard view = Instantiate(cardTemplate, parent);
        view.Rect.anchorMin = view.Rect.anchorMax = parent.pivot;
        view.Setup(texture);
        view.gameObject.SetActive(true);
        return view;
    }

    private Vector2 GetOfferPosition(Offer offer)
    {
        return InOverlay(RectTransformUtility.WorldToScreenPoint(null, offer.View.Rect.position));
    }

    private bool TryGetHole(out Vector2 hole)
    {
        hole = default;
        if (discardHole == null || playerCamera == null)
            return false;

        Vector3 screenPoint = playerCamera.WorldToScreenPoint(discardHole.position);
        if (screenPoint.z <= 0f || !playerCamera.pixelRect.Contains(screenPoint))
            return false;

        hole = InOverlay(screenPoint);
        return true;
    }

    private Vector2 InOverlay(Vector2 screenPoint)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, screenPoint, null, out Vector2 position);
        return position;
    }

    private Vector2 InOverlaySize(Rect screenBounds)
    {
        return InOverlay(screenBounds.max) - InOverlay(screenBounds.min);
    }

    private static Texture GetFace(Card card)
    {
        return card != null && card.Data != null ? card.Data.texture : null;
    }

    private void AddBinPart(Vector2 position, Vector2 size)
    {
        var part = new GameObject("Bin Mark", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var rect = (RectTransform)part.transform;
        rect.SetParent(discardIndicator.transform, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = part.GetComponent<UnityEngine.UI.Image>();
        image.color = discardIndicator.color;
        image.raycastTarget = false;
    }

    private void SetVisible(bool visible)
    {
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }
}
