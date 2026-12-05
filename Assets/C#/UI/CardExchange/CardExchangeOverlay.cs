using CardCarouselUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class CardExchangeOverlay
{
    public static CardExchangeWindow Create(HandCarouselInstaller installer, Player local, Camera camera, Transform hole, Texture back)
    {
        var root = new GameObject("Card Exchange", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(installer.transform, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 540);
        RectTransform canvasRect = (RectTransform)root.transform;

        var carousel = root.AddComponent<CardExchangeCarousel>();

        RectTransform overlay = Rect(canvasRect, "Exchange", Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.gameObject.SetActive(false);
        var group = overlay.gameObject.AddComponent<CanvasGroup>();
        var window = overlay.gameObject.AddComponent<CardExchangeWindow>();
        RectTransform row = Rect(overlay, "Offered cards", new Vector2(0.5f, 1), new Vector2(0, -135), new Vector2(680, 110));
        RectTransform artRect = Rect(overlay, "Card template", Vector2.one * 0.5f, Vector2.zero, new Vector2(75, 105));
        var art = artRect.gameObject.AddComponent<RawImage>();
        art.raycastTarget = false;
        var template = artRect.gameObject.AddComponent<CardExchangeCard>();
        template.Configure(art, back);
        artRect.gameObject.SetActive(false);

        var timer = Label(overlay, "Timer", "", new Vector2(0.5f, 1), new Vector2(0, -47), new Vector2(150, 28));
        var counter = Label(overlay, "Counter", "", new Vector2(0, 1), new Vector2(135, -59), new Vector2(250, 58));
        var cancelRect = Rect(overlay, "Cancel", new Vector2(1, 1), new Vector2(-65, -24), new Vector2(105, 32));
        cancelRect.gameObject.AddComponent<Image>().color = new Color(0.18f, 0.12f, 0.1f, 0.9f);
        var cancel = cancelRect.gameObject.AddComponent<Button>();
        Label(cancelRect, "Label", "CLOSE", Vector2.one * 0.5f, Vector2.zero, cancelRect.sizeDelta);
        window.Configure(group, row, template, cancel, timer, counter, hole, back);
        carousel.Configure(installer, local.CardExchange, window, camera);
        overlay.gameObject.SetActive(true);
        window.Initialize(local, local.CardExchange, carousel, camera);
        return window;
    }

    private static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static TMP_Text Label(RectTransform parent, string name, string text, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var label = Rect(parent, name, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = 17;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

}
