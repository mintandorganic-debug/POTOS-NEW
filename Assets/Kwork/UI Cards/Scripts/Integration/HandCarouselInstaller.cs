using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CardCarouselUI
{
    public class HandCarouselInstaller : MonoBehaviour
    {
        [Serializable]
        private class CategoryTemplate
        {
            public HandCardCategory category;
            public RectTransform template;
        }

        [Header("Prefabs")]
        [SerializeField] private GameObject carouselPrefab;
        [SerializeField] private RectTransform defaultCardTemplate;
        [SerializeField] private List<CategoryTemplate> categoryTemplates = new();

        [Header("Canvas")]
        [SerializeField] private int sortingOrder = 50;
        [SerializeField] private float planeDistance = 0.1f;
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);

        [Header("Look")]
        [SerializeField, Range(0f, 90f)] private float tiltBackDegrees = 18f;
        [SerializeField, Range(0.1f, 2f)] private float carouselScale = 0.55f;
        [SerializeField] private float verticalOffset = -261f;

        [SerializeField] private Texture exchangeCardBack;

        private CardExchangeWindow exchangeWindow;
        private global::Player exchangePlayer;

        private void Update()
        {
            global::Player local = global::Player.LocalPlayer;
            if (controller.Carousel.SlotInput || local == null || local == exchangePlayer || exchangeCardBack == null ||
                !local.CardExchange.IsSwapOpen || global::RouletteRotator.Instance == null)
                return;

            Camera camera = local.GetComponentInChildren<Camera>();
            if (camera == null)
                return;

            if (exchangeWindow != null)
                Destroy(exchangeWindow.transform.parent.gameObject);

            exchangePlayer = local;
            exchangeWindow = CardExchangeOverlay.Create(this, local, camera, global::RouletteRotator.Instance.transform, exchangeCardBack);
        }
        public CardCarouselController Carousel => controller.Carousel;
        public BottomSlidePopup Popup => slotPopup;
        public TemplateHandCardFactory CardFactory { get; private set; }

        public void SetGazeInputEnabled(bool value) => gazeInput.enabled = value;

        private HandCarouselController controller;
        private IHandInput input;
        private BottomSlidePopup slotPopup;
        private CardGazeHandInput gazeInput;
        private GraphicRaycaster handRaycaster;

        public HandCarouselController Hand => controller;

        public void BeginSlot()
        {
            controller.Close();
            gazeInput.enabled = false;
            handRaycaster.enabled = false;
            controller.Carousel.SlotInput = true;
            controller.RefreshSlotHand(0);
            slotPopup.Show();
        }

        public void EndSlot()
        {
            slotPopup.Hide();
            controller.EndSlotHand();
            controller.Carousel.SlotInput = false;
            handRaycaster.enabled = true;
            gazeInput.enabled = true;
        }

        private void Awake()
        {
            global::GameLog.Write(
                "HandCarouselInstaller",
                $"Awake object={name} carouselPrefab={(carouselPrefab != null ? carouselPrefab.name : "NULL")} defaultCardTemplate={(defaultCardTemplate != null ? defaultCardTemplate.name : "NULL")} categoryTemplates={(categoryTemplates != null ? categoryTemplates.Count : 0)}");

            Canvas canvas = CreateCanvas();
            CanvasGroup group = CreateContentGroup(canvas.transform);
            handRaycaster = canvas.GetComponent<GraphicRaycaster>();

            GameObject carouselInstance = Instantiate(carouselPrefab, group.transform);
            FitToScreenCanvas((RectTransform)carouselInstance.transform, carouselScale, verticalOffset);

            CardCarouselController carousel =
                carouselInstance.GetComponentInChildren<CardCarouselController>(true);

            global::GameLog.Write(
                "HandCarouselInstaller",
                $"Awake carousel instantiated instance={carouselInstance.name} carouselController={(carousel != null ? carousel.name : "NULL")}");

            RectTransform content = (RectTransform)group.transform;
            content.localRotation = Quaternion.Euler(tiltBackDegrees, 0f, 0f);

            BottomSlidePopup popup = canvas.gameObject.AddComponent<BottomSlidePopup>();
            popup.Initialize(group, content);
            slotPopup = popup;

            CardGazeHandInput gaze = canvas.gameObject.AddComponent<CardGazeHandInput>();
            gaze.SetPointerArea((RectTransform)carouselInstance.transform);
            gaze.SetOpenStateProbe(() => popup.IsVisible);
            input = gaze;
            gazeInput = gaze;

            CardFactory = new TemplateHandCardFactory(BuildTemplateMap(), defaultCardTemplate);
            controller = new HandCarouselController(
                new LocalPlayerHandSource(),
                CardFactory,
                carousel,
                (RectTransform)carousel.transform,
                new MouseModePopup(popup, new HandCameraSnap(gaze.Zone)));

            canvas.gameObject.AddComponent<HandHoverZoneGizmos>();

            global::GameLog.Write(
                "HandCarouselInstaller",
                "Awake hand carousel built (popup, gaze input, controller, gizmos)");
        }

        private void OnEnable()
        {
            global::GameLog.Write(
                "HandCarouselInstaller",
                $"OnEnable object={name} hasInput={input != null} hasController={controller != null}");

            input.ShowRequested += controller.Open;
            input.HideRequested += controller.Close;
        }

        private void OnDisable()
        {
            global::GameLog.Write(
                "HandCarouselInstaller",
                $"OnDisable object={name} hasInput={input != null} hasController={controller != null}");

            input.ShowRequested -= controller.Open;
            input.HideRequested -= controller.Close;
        }

        private Canvas CreateCanvas()
        {
            global::GameLog.Write(
                "HandCarouselInstaller",
                $"CreateCanvas sortingOrder={sortingOrder} planeDistance={planeDistance} referenceResolution={referenceResolution}");

            GameObject canvasObject = new GameObject(
                "Hand Carousel Canvas",
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.planeDistance = planeDistance;
            canvas.sortingOrder = sortingOrder;

            canvasObject.AddComponent<CanvasCameraBinder>();

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        private static void FitToScreenCanvas(RectTransform root, float scale, float offsetY)
        {
            global::GameLog.Write(
                "HandCarouselInstaller",
                $"FitToScreenCanvas root={(root != null ? root.name : "NULL")} scale={scale} offsetY={offsetY}");

            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * scale;
            root.anchoredPosition3D = new Vector3(0f, offsetY, 0f);
        }

        private static CanvasGroup CreateContentGroup(Transform canvasTransform)
        {
            global::GameLog.Write(
                "HandCarouselInstaller",
                $"CreateContentGroup canvasTransform={(canvasTransform != null ? canvasTransform.name : "NULL")}");

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
            content.transform.SetParent(canvasTransform, false);

            RectTransform rect = (RectTransform)content.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            return content.GetComponent<CanvasGroup>();
        }

        private Dictionary<HandCardCategory, RectTransform> BuildTemplateMap()
        {
            global::GameLog.Write(
                "HandCarouselInstaller",
                $"BuildTemplateMap entries={(categoryTemplates != null ? categoryTemplates.Count : 0)}");

            Dictionary<HandCardCategory, RectTransform> map =
                new Dictionary<HandCardCategory, RectTransform>();

            foreach (CategoryTemplate entry in categoryTemplates)
                map[entry.category] = entry.template;

            return map;
        }
    }
}
