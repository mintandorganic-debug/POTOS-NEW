using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SlotMachine : MonoBehaviour, ISpinController, ITargetEventAction
{
    [System.Serializable]
    private class Carousel
    {
        [Header("UI")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform cardsContainer;

        [Header("Cards")]
        [SerializeField] private List<RectTransform> cards = new();

        [Header("Timing")]
        [SerializeField] private float startDelay;
        [SerializeField] private float stopDelay;

        public ScrollRect ScrollRect => scrollRect;
        public RectTransform Viewport => viewport;
        public RectTransform CardsContainer => cardsContainer;
        public List<RectTransform> Cards => cards;
        public float StartDelay => startDelay;
        public float StopDelay => stopDelay;
        public Image Result { get; set; }
    }

    [Header("Table presentation")]
    [SerializeField] private Transform model;
    [SerializeField] private GameObject demoHand;
    [SerializeField] private Renderer payoutTray;

    public Vector3 PayoutPosition => payoutTray != null
        ? payoutTray.bounds.center - transform.root.forward * 0.04f + Vector3.up * 0.02f
        : transform.position;

    [Header("Carousels")]
    [SerializeField] private List<Carousel> carousels = new();

    [Header("Spin Settings")]
    [SerializeField] private float spinDuration = 2f;
    [SerializeField] private float spinSpeed = 300f;

    [Header("Acceleration")]
    [SerializeField] private float accelerationDuration = 0.5f;
    [SerializeField] private AnimationCurve accelerationCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Deceleration")]
    [SerializeField] private float decelerationDuration = 0.7f;
    [SerializeField] private AnimationCurve decelerationCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private bool _isSpinning;
    private bool _stopRequested;
    
    public bool IsSpinning => _isSpinning;

    public Bounds PrepareForTable()
    {
        if (demoHand != null)
            demoHand.SetActive(false);

        MeshRenderer[] parts = (model != null ? model : transform).GetComponentsInChildren<MeshRenderer>();
        if (parts.Length == 0)
            return new Bounds(transform.position, Vector3.one);

        Bounds housing = parts[0].bounds;
        for (int i = 1; i < parts.Length; i++)
            housing.Encapsulate(parts[i].bounds);

        return housing;
    }

    public float MaximumSpinDuration
    {
        get
        {
            float duration = spinDuration;
            foreach (Carousel carousel in carousels)
                duration = Mathf.Max(duration, Mathf.Max(spinDuration, carousel.StartDelay) + carousel.StopDelay);

            return duration + decelerationDuration;
        }
    }

    private Sprite[] resultSprites;

    public void Spin(Sprite[] faces)
    {
        if (_isSpinning)
            return;

        resultSprites = faces;
        for (int i = 0; i < carousels.Count; i++)
        {
            Carousel reel = carousels[i];
            reel.CardsContainer.gameObject.SetActive(true);
            if (reel.Result != null)
                reel.Result.gameObject.SetActive(false);
        }

        StartCoroutine(SpinRoutine());
    }

    public void Spin()
    {
        Spin(null);
    }

    public void Execute(TargetActionType action)
    {
        switch (action)
        {
            case TargetActionType.Spin:
                Spin();
                break;

            case TargetActionType.StopSpin:
                StopSpin();
                break;
        }
    }
    
    private IEnumerator SpinRoutine()
    {
        Debug.Log("[SlotMachine] SpinRoutine STARTED", this);
        
        _isSpinning = true;
        _stopRequested = false;

        Coroutine spinning =
            StartCoroutine(SpinCarousels());

        float elapsed = 0f;

        while (!_stopRequested && elapsed < spinDuration)
        {
            elapsed += Time.deltaTime;

            yield return null;
        }

        _stopRequested = true;

        yield return spinning;

        _isSpinning = false;
    }

    public void StopSpin()
    {
        if (!_isSpinning)
            return;

        _stopRequested = true;
    }

    private IEnumerator SpinCarousels()
    {
        List<Coroutine> spinningCarousels = new();

        for (int i = 0; i < carousels.Count; i++)
        {
            spinningCarousels.Add(
                StartCoroutine(
                    SpinCarousel(carousels[i], i)
                )
            );
        }

        foreach (Coroutine coroutine in spinningCarousels)
        {
            yield return coroutine;
        }
    }

    private IEnumerator SpinCarousel(Carousel carousel, int reelIndex)
    {
        Canvas.ForceUpdateCanvases();

        LayoutRebuilder.ForceRebuildLayoutImmediate(
            carousel.CardsContainer
        );

        VerticalLayoutGroup layout =
            carousel.CardsContainer
                .GetComponent<VerticalLayoutGroup>();

        if (layout == null)
            yield break;

        if (carousel.Cards.Count == 0)
            yield break;

        float cardHeight =
            carousel.Cards[0].rect.height;

        float step =
            cardHeight + layout.spacing;

        // Индивидуальная задержка перед стартом
        if (carousel.StartDelay > 0f)
        {
            yield return new WaitForSeconds(
                carousel.StartDelay
            );
        }

        // ACCELERATION
        float accelerationElapsed = 0f;

        while (
            accelerationElapsed < accelerationDuration &&
            !_stopRequested
        )
        {
            accelerationElapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(
                    accelerationElapsed /
                    accelerationDuration
                );

            float speedMultiplier =
                accelerationCurve.Evaluate(progress);

            MoveCarousel(
                carousel,
                step,
                speedMultiplier
            );

            yield return null;
        }

        // FULL SPEED
        while (!_stopRequested)
        {
            MoveCarousel(
                carousel,
                step,
                1f
            );

            yield return null;
        }

        // INDIVIDUAL STOP DELAY
        float stopDelayElapsed = 0f;

        while (
            stopDelayElapsed <
            carousel.StopDelay
        )
        {
            stopDelayElapsed += Time.deltaTime;

            MoveCarousel(
                carousel,
                step,
                1f
            );

            yield return null;
        }

        // DECELERATION
        float decelerationElapsed = 0f;

        while (
            decelerationElapsed <
            decelerationDuration
        )
        {
            decelerationElapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(
                    decelerationElapsed /
                    decelerationDuration
                );

            float speedMultiplier =
                decelerationCurve.Evaluate(progress);

            MoveCarousel(
                carousel,
                step,
                speedMultiplier
            );

            yield return null;
        }
        if (resultSprites != null && reelIndex < resultSprites.Length)
            DisplayResult(carousel, resultSprites[reelIndex]);
    }

    private static void DisplayResult(Carousel carousel, Sprite face)
    {
        if (carousel.Result == null)
        {
            GameObject result = new GameObject("Spin Result", typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)result.transform;
            result.layer = carousel.Viewport.gameObject.layer;
            rect.SetParent(carousel.Viewport, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            carousel.Result = result.GetComponent<Image>();
            carousel.Result.raycastTarget = false;
            carousel.Result.preserveAspect = true;
        }

        carousel.Result.sprite = face;
        carousel.Result.color = face != null ? Color.white : new Color(0.76f, 0.7f, 0.59f);
        carousel.Result.gameObject.SetActive(true);
        carousel.CardsContainer.gameObject.SetActive(false);
    }

    private void MoveCarousel(
        Carousel carousel,
        float step,
        float speedMultiplier,
        bool allowRecycle = true)
    {
        float movement =
            spinSpeed *
            speedMultiplier *
            Time.deltaTime;

        carousel.CardsContainer.anchoredPosition +=
            Vector2.up * movement;

        if (!allowRecycle) return;

        RectTransform firstCard =
            carousel.Cards[0];

        Vector3 cardPosition =
            carousel.Viewport.InverseTransformPoint(
                firstCard.position
            );

        float cardHeightHalf =
            firstCard.rect.height * 0.5f;

        float viewportTop =
            carousel.Viewport.rect.height * 0.5f;

        if (cardPosition.y - cardHeightHalf > viewportTop)
        {
            RecycleCard(
                carousel,
                step
            );
        }
    }


    private void RecycleCard(
        Carousel carousel,
        float step)
    {
        RectTransform firstCard =
            carousel.Cards[0];

        // Перемещаем объект из начала списка в конец.
        carousel.Cards.RemoveAt(0);
        carousel.Cards.Add(firstCard);

        // Меняем sibling order.
        firstCard.SetAsLastSibling();

        // Компенсируем движение контейнера.
        carousel.CardsContainer.anchoredPosition -=
            Vector2.up * step;
    }
}