using System.Collections;
using System.Collections.Generic;
using CardCarouselUI;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class SlotRewardView : MonoBehaviour
{
    [Header("Cards")]
    [SerializeField] private Material emptyDissolveMaterial;
    [SerializeField] private Texture2D blankCardTexture;
    [SerializeField] private Shader cardShader;
    [SerializeField] private Sprite trashIcon;
    [SerializeField, Min(0f)] private float cardBrightness = 1.5f;
    [SerializeField, Min(0f)] private float lookBelowHole = 0.2f;
    [SerializeField, Range(0.1f, 0.4f)] private float rewardHeight = 0.273f;
    [SerializeField, Range(0.1f, 0.3f)] private float spacing = 0.16f;
    [SerializeField, Range(0.5f, 0.9f)] private float rowY = 0.735f;
    [SerializeField, Range(0f, 20f)] private float rewardPitch = 12f;
    [SerializeField] private float pitch = 12f;
    [SerializeField, Min(0.1f)] private float cardDepth = 0.6f;
    [SerializeField, Min(0.01f)] private float appearanceTime = 0.28f;
    [SerializeField, Min(0.01f)] private float burnTime = 0.85f;
    [SerializeField, Min(0.01f)] private float followSpeed = 20f;
    [SerializeField, Min(0.01f)] private float recenterSpeed = 13f;

    [Header("Drag and replacement")]
    [SerializeField] private Vector2 emptyHandDropSize = new Vector2(0.16f, 0.25f);
    [SerializeField, Min(0f)] private float firstScrollDelay = 0.2f;
    [SerializeField, Min(0.01f)] private float scrollRepeat = 0.32f;
    [SerializeField] private Vector3 trashOffset = new Vector3(0f, -0.025f, 0f);
    [SerializeField, Min(0.01f)] private float trashCardHeight = 0.12f;
    [SerializeField, Min(0.01f)] private float tornadoDuration = 0.8f;
    [SerializeField, Min(0.01f)] private float tornadoDepth = 0.55f;
    [SerializeField, Min(0.01f)] private float tornadoRadius = 0.14f;
    [SerializeField, Min(0f)] private float tornadoTurns = 3f;
    [SerializeField] private AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private const float CardAspect = 0.7086f;
    private const float PayoutDepthStep = 0.004f;

    private sealed class DisplayCard
    {
        public int Index;
        public CardData Data;
        public Transform Transform;
        public Material Material;
    }

    private enum Interaction
    {
        Closed,
        Offer,
        Spinning,
        Revealing,
        Ready,
        AwaitingClaim,
        Disposing,
        Finished
    }

    private readonly List<DisplayCard> rewards = new();
    private readonly Vector3[] centerCorners = new Vector3[4];
    private SlotRewardStage stage;
    private HandCarouselInstaller installer;
    private CameraLook look;
    private Interactor interactor;
    private Camera viewCamera;
    private CursorLockMode previousLock;
    private bool previousCursorVisible;
    private uint round;
    private Interaction interaction;
    private DisplayCard dragged;
    private DisplayCard discarded;
    private RectTransform previewView;
    private CanvasGroup previewGroup;
    private float originalAlpha;
    private bool isOverCenter;
    private bool returningPreview;
    private uint replacementId;
    private Vector2 pointerOffset;
    private int scrollDirection;
    private float scrollAt;
    private Mesh cardMesh;
    private Canvas overlay;
    private Button spinButton;
    private Button nextButton;
    private RectTransform trash;
    private RectTransform emptyDropArea;
    private Coroutine animation;

    public bool IsConfigured => cardShader != null && emptyDissolveMaterial != null;

    private Quaternion RewardFacing => viewCamera.transform.rotation * Quaternion.Euler(rewardPitch, 0f, 0f);

    private CardCarouselController Carousel => installer.Hand.Carousel;

    public void Offer(SlotRewardStage owner, uint requestRound)
    {
        Close();

        Player player = Player.LocalPlayer;
        installer = FindAnyObjectByType<HandCarouselInstaller>();
        viewCamera = Camera.main;
        if (!IsConfigured || player == null || installer == null || installer.Hand == null || viewCamera == null)
        {
            owner.CmdFinish(requestRound);
            return;
        }

        stage = owner;
        round = requestRound;
        look = player.cameraController;
        interactor = player.GetComponentInChildren<Interactor>();
        installer.BeginSlot();
        if (interactor != null)
            interactor.SlotInput = true;
        if (look != null)
        {
            look.SlotLookVerticalOffset = -lookBelowHole;
            look.SlotLookTarget = stage.TableHole;
        }

        previousLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        BuildOverlay();
        overlay.gameObject.SetActive(true);
        spinButton.gameObject.SetActive(true);
        nextButton.gameObject.SetActive(true);
        interaction = Interaction.Offer;
    }

    private void StartSpin()
    {
        if (interaction != Interaction.Offer)
            return;

        interaction = Interaction.Spinning;
        spinButton.gameObject.SetActive(false);
        nextButton.interactable = false;
        stage.CmdSpin(round);
    }

    public void Reveal(uint requestRound, CardData[] cards, Vector3 payoutPosition, float loweringTime)
    {
        if (round != requestRound || interaction != Interaction.Spinning)
            return;

        interaction = Interaction.Revealing;
        animation = StartCoroutine(RevealCards(cards, payoutPosition, loweringTime));
    }

    private IEnumerator RevealCards(CardData[] cards, Vector3 payoutPosition, float loweringTime)
    {
        for (int i = 0; i < cards.Length; i++)
        {
            DisplayCard card = CreateCard(i, cards[i]);
            rewards.Add(card);
        }

        float flightTime = loweringTime + appearanceTime;
        for (float elapsed = 0f; elapsed < flightTime; elapsed += Time.deltaTime)
        {
            LayoutPayout(payoutPosition, elapsed / flightTime);
            yield return null;
        }
        LayoutRewards(1f);

        bool hasEmpty = rewards.Exists(card => card.Data == null);
        if (hasEmpty)
        {
            for (float t = 0f; t < burnTime; t += Time.unscaledDeltaTime)
            {
                foreach (DisplayCard card in rewards)
                {
                    if (card.Data == null)
                        card.Material.SetFloat("_DissolveProgress", 1f - Mathf.Clamp01(t / burnTime));
                }

                yield return null;
            }
        }

        for (int i = rewards.Count - 1; i >= 0; i--)
        {
            if (rewards[i].Data != null)
                continue;

            DestroyCard(rewards[i]);
            rewards.RemoveAt(i);
        }

        animation = null;
        ContinueOrFinish();
    }

    private void LateUpdate()
    {
        if (interaction != Interaction.Ready && interaction != Interaction.AwaitingClaim &&
            interaction != Interaction.Disposing)
        {
            return;
        }

        float amount = 1f - Mathf.Exp(-recenterSpeed * Time.unscaledDeltaTime);
        LayoutRewards(amount);
        if (interaction == Interaction.Disposing)
            return;

        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        Vector2 pointer = mouse.position.ReadValue();
        if (interaction == Interaction.Ready)
        {
            if (dragged == null && mouse.leftButton.wasPressedThisFrame)
                Grab(pointer);

            if (dragged != null)
            {
                if (mouse.rightButton.wasPressedThisFrame ||
                    (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
                {
                    CancelDrag();
                }
                else
                {
                    UpdateDrag(pointer);
                    if (mouse.leftButton.wasReleasedThisFrame)
                        Drop();
                    else if (!mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame)
                        CancelDrag();
                }
            }
        }

        if (dragged != null)
            UpdateDraggedPose(pointer, 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));

        UpdatePreview(amount);

        bool showEmptyDrop = dragged != null && Carousel.CenterView == null;
        emptyDropArea.gameObject.SetActive(showEmptyDrop);
        if (showEmptyDrop)
        {
            emptyDropArea.position = Carousel.CenterPoint(viewCamera);
            emptyDropArea.sizeDelta = Vector2.Scale(emptyHandDropSize,
                new Vector2(Screen.width, Screen.height)) / overlay.scaleFactor;
        }
    }

    private float DragApproach(Vector2 pointer)
    {
        float distance = Vector2.Distance(pointer, Carousel.CenterPoint(viewCamera)) / Screen.height;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, CenterHeight() * 0.25f, distance));
    }

    private Quaternion CenterFacing()
    {
        Quaternion facing = viewCamera.transform.rotation;
        RectTransform center = Carousel.CenterView;
        if (center != null &&
            Vector3.Dot(center.forward, viewCamera.transform.forward) > 0f &&
            Vector3.Dot(center.up, viewCamera.transform.up) > 0f)
        {
            return center.rotation;
        }

        return facing;
    }

    private void UpdateDraggedPose(Vector2 pointer, float amount)
    {
        Vector2 center = Carousel.CenterPoint(viewCamera);
        bool awaitingClaim = interaction == Interaction.AwaitingClaim;
        float approach = awaitingClaim ? 1f : DragApproach(pointer);
        float centerHeight = CenterHeight();
        float height = Mathf.Lerp(Mathf.Min(rewardHeight, centerHeight * 0.85f), centerHeight, approach);
        Vector2 destination = isOverCenter || awaitingClaim ? center : pointer + pointerOffset;

        Transform card = dragged.Transform;
        Vector3 screen = viewCamera.WorldToScreenPoint(card.position);
        float previousHeight = screen.z > 0f
            ? card.localScale.y / WorldHeight(screen.z)
            : rewardHeight;
        float depth = Mathf.Lerp(screen.z, Mathf.Min(cardDepth, viewCamera.nearClipPlane + 0.055f), amount);
        Quaternion facing = Quaternion.Slerp(viewCamera.transform.rotation * Quaternion.Euler(pitch, 0f, 0f),
            CenterFacing(), approach);

        SetPose(dragged, Vector2.Lerp(screen, destination, amount), Mathf.Lerp(previousHeight, height, amount),
            depth, 1f, Quaternion.Slerp(card.rotation, facing, amount));
    }

    private void Grab(Vector2 pointer)
    {
        foreach (DisplayCard card in rewards)
        {
            Ray ray = viewCamera.ScreenPointToRay(pointer);
            Transform root = card.Transform;
            Plane plane = new Plane(root.forward, root.position);
            if (!plane.Raycast(ray, out float distance))
                continue;

            Vector3 local = root.InverseTransformPoint(ray.GetPoint(distance));
            if (Mathf.Abs(local.x) > 0.5f || Mathf.Abs(local.y) > 0.5f)
                continue;

            dragged = card;
            pointerOffset = (Vector2)viewCamera.WorldToScreenPoint(root.position) - pointer;
            return;
        }
    }

    private void UpdateDrag(Vector2 pointer)
    {
        RectTransform center = Carousel.CenterView;
        Vector2 centerPoint = Carousel.CenterPoint(viewCamera);
        Vector2 delta = pointer - centerPoint;
        bool isCenter = center != null
            ? RectTransformUtility.RectangleContainsScreenPoint(center, pointer, viewCamera)
            : Mathf.Abs(delta.x) <= emptyHandDropSize.x * Screen.width * 0.5f &&
              Mathf.Abs(delta.y) <= emptyHandDropSize.y * Screen.height * 0.5f;

        isOverCenter = isCenter && !Carousel.IsMoving;
        if (Carousel.Cards.Count < 5 && discarded == null)
        {
            if (isOverCenter && center != null && previewView == null)
                ShadeCenter(center, 0.28f);
            else if (!isOverCenter && previewView != null)
                ClearPreview();
        }

        bool showReplacement = isOverCenter && Carousel.Cards.Count >= 5;
        uint currentId = showReplacement ? installer.Hand.SlotCenterId : 0;
        if (currentId != replacementId || (currentId != 0 && returningPreview))
        {
            if (currentId == 0)
                BeginReturn();
            else
                PreviewReplacement(currentId);
        }

        if (Carousel.IsMoving)
            return;

        int side = isOverCenter ? 0 : Carousel.SideAt(pointer, viewCamera);
        if (side != scrollDirection)
        {
            scrollDirection = side;
            scrollAt = Time.unscaledTime + firstScrollDelay;
        }

        if (side != 0 && Time.unscaledTime >= scrollAt && !Carousel.IsMoving)
        {
            Carousel.ScrollSlotHand(side);
            scrollAt = Time.unscaledTime + scrollRepeat;
        }
    }

    private void PreviewReplacement(uint currentId)
    {
        if (returningPreview && currentId == replacementId && discarded != null)
        {
            returningPreview = false;
            return;
        }

        ClearPreview();
        if (!NetworkClient.spawned.TryGetValue(currentId, out NetworkIdentity identity) ||
            !identity.TryGetComponent(out Card card) || card.Data == null)
        {
            return;
        }

        replacementId = currentId;
        ShadeCenter(Carousel.CenterView, 0f);
        discarded = CreateCard(-1, card.Data);
        SetPose(discarded, ScreenCenter(previewView), CenterHeight(), cardDepth, 1f);
    }

    private void ShadeCenter(RectTransform view, float alpha)
    {
        previewView = view;
        if (!previewView.TryGetComponent(out previewGroup))
            previewGroup = previewView.gameObject.AddComponent<CanvasGroup>();

        originalAlpha = previewGroup.alpha;
        previewGroup.alpha = alpha;
    }

    private void BeginReturn()
    {
        if (discarded != null)
            returningPreview = true;
        else
            ClearPreview();
    }

    private void UpdatePreview(float amount)
    {
        if (discarded == null)
            return;

        if (returningPreview)
        {
            if (previewView == null)
            {
                ClearPreview();
                return;
            }

            Vector2 point = ScreenCenter(previewView);
            SetPose(discarded, point, ScreenHeightOf(previewView), cardDepth, amount);
            Vector2 actual = viewCamera.WorldToScreenPoint(discarded.Transform.position);
            if ((actual - point).sqrMagnitude < 4f)
                ClearPreview();

            trash.gameObject.SetActive(false);
            return;
        }

        Vector3 world = TrashPosition();
        Vector3 screen = viewCamera.WorldToScreenPoint(world);
        if (screen.z <= 0f)
            return;

        Vector2 previewPoint = (Vector2)screen - Vector2.up * (Screen.height * trashCardHeight * 0.28f);
        float previewDepth = Mathf.Max(viewCamera.nearClipPlane + 0.1f, screen.z - 0.08f);
        SetPose(discarded, previewPoint, trashCardHeight, previewDepth, amount);
        trash.gameObject.SetActive(true);
        trash.position = screen;
    }

    private void Drop()
    {
        uint selected = Carousel.Cards.Count >= 5 ? installer.Hand.SlotCenterId : 0;
        if (!isOverCenter || (Carousel.Cards.Count >= 5 && (selected == 0 || replacementId != selected)))
        {
            CancelDrag();
            return;
        }

        interaction = Interaction.AwaitingClaim;
        nextButton.interactable = false;
        stage.CmdClaim(round, dragged.Index, selected);
    }

    public void Claimed(uint requestRound, int rewardIndex, uint addedId)
    {
        if (round != requestRound || interaction != Interaction.AwaitingClaim ||
            dragged == null || dragged.Index != rewardIndex)
        {
            return;
        }

        if (addedId == 0)
        {
            CancelDrag();
            installer.Hand.RefreshSlotHand(replacementId);
            ClearPreview();
            ContinueOrFinish();
            return;
        }

        rewards.Remove(dragged);
        dragged.Transform.gameObject.SetActive(false);
        DestroyCard(dragged);
        dragged = null;
        isOverCenter = false;

        DisplayCard old = discarded;
        discarded = null;
        if (previewView != null)
            previewView.gameObject.SetActive(false);

        ClearPreview();
        installer.Hand.RefreshSlotHand(addedId);
        if (old == null)
        {
            ContinueOrFinish();
            return;
        }

        interaction = Interaction.Disposing;
        discarded = old;
        animation = StartCoroutine(DisposeCard(old));
    }

    private IEnumerator DisposeCard(DisplayCard card)
    {
        Vector3 start = card.Transform.position;
        Vector3 hole = stage.TableHole.position;
        Vector3 radial = Vector3.ProjectOnPlane(start - hole, Vector3.up);
        Vector3 radialDirection = radial.sqrMagnitude < 0.0001f
            ? viewCamera.transform.right
            : radial.normalized;

        Quaternion facing = card.Transform.rotation;
        Vector3 scale = card.Transform.localScale;
        for (float elapsed = 0f; elapsed < tornadoDuration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / tornadoDuration;
            float angle = 360f * tornadoTurns * t * (0.22f + 0.78f * t);
            Quaternion spin = Quaternion.AngleAxis(angle, Vector3.up);
            Vector3 offset = Vector3.Lerp(radial, radialDirection * tornadoRadius,
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 4f)));
            float depth = Mathf.Lerp(start.y - hole.y, -tornadoDepth, t * t);
            float lift = 0.045f * Mathf.Sin(Mathf.PI * t) * (1f - t);
            card.Transform.position = hole + spin * offset * (1f - t * t) + Vector3.up * (depth + lift);
            card.Transform.rotation = spin * facing * Quaternion.Euler(68f * t, 0f, 38f * t);
            card.Transform.localScale = scale * (1f - Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        DestroyCard(card);
        discarded = null;
        animation = null;
        ContinueOrFinish();
    }

    private void ContinueOrFinish()
    {
        interaction = Interaction.Ready;
        if (rewards.Count == 0)
        {
            animation = StartCoroutine(FinishAfterSettle());
            return;
        }

        nextButton.interactable = true;
    }

    private IEnumerator FinishAfterSettle()
    {
        yield return new WaitForSecondsRealtime(0.45f);
        animation = null;
        FinishLocal();
    }

    private void FinishLocal()
    {
        if (interaction == Interaction.Finished || interaction == Interaction.AwaitingClaim)
            return;

        interaction = Interaction.Finished;
        nextButton.interactable = false;
        stage.CmdFinish(round);
    }

    private void LayoutPayout(Vector3 payoutPosition, float progress)
    {
        Vector3 origin = viewCamera.WorldToScreenPoint(payoutPosition);
        float nearDepth = viewCamera.nearClipPlane + 0.1f;
        float startDepth = origin.z > nearDepth ? origin.z : cardDepth;
        Vector2 originPoint = origin.z > nearDepth
            ? (Vector2)origin
            : (Vector2)viewCamera.WorldToScreenPoint(stage.TableHole.position);
        float travel = ease.Evaluate(Mathf.InverseLerp(0.16f, 1f, progress));
        float growth = ease.Evaluate(progress);
        Rect rowCard = RewardCardScreenRect();
        float height = rowCard.height / Screen.height * Mathf.Lerp(0.22f, 1f, growth);

        for (int i = 0; i < rewards.Count; i++)
        {
            float side = i - (rewards.Count - 1) * 0.5f;
            Vector2 start = originPoint + Vector2.right * (side * Screen.height * 0.025f);
            Vector2 position = Vector2.Lerp(start, RewardPoint(i, rewards.Count, rowCard), travel);
            float depth = Mathf.Lerp(startDepth, cardDepth, travel) + i * PayoutDepthStep;
            SetPose(rewards[i], position, height, depth, 1f, RewardFacing);
        }
    }

    private void LayoutRewards(float amount)
    {
        int count = rewards.Count - (dragged != null ? 1 : 0);
        Rect rowCard = RewardCardScreenRect();
        int i = 0;
        foreach (DisplayCard card in rewards)
        {
            if (card == dragged)
                continue;

            SetPose(card, RewardPoint(i, count, rowCard), rowCard.height / Screen.height, cardDepth,
                amount, RewardFacing);
            i++;
        }
    }

    private Rect RewardCardScreenRect()
    {
        RectTransform center = Carousel.CenterView;
        if (center != null)
        {
            center.GetWorldCorners(centerCorners);
            Vector2 min = viewCamera.WorldToScreenPoint(centerCorners[0]);
            Vector2 max = min;
            for (int i = 1; i < centerCorners.Length; i++)
            {
                Vector2 point = viewCamera.WorldToScreenPoint(centerCorners[i]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            float projectedHeight = max.y - min.y;
            if (projectedHeight > 0f)
            {
                float projectedWidth = projectedHeight * CardAspect;
                float centerX = (min.x + max.x) * 0.5f;
                return new Rect(centerX - projectedWidth * 0.5f, min.y, projectedWidth, projectedHeight);
            }
        }

        float height = rewardHeight * Screen.height;
        float width = height * CardAspect;
        return new Rect(Carousel.CenterPoint(viewCamera) - new Vector2(width, height) * 0.5f,
            new Vector2(width, height));
    }

    private Vector2 RewardPoint(int index, int count, Rect rowCard)
    {
        float side = index - (count - 1) * 0.5f;
        float gap = Mathf.Min(Screen.width * spacing * 0.2f, Screen.height * 0.045f);
        float rowTop = Screen.height * (rowY + rewardHeight * 0.5f);
        return new Vector2(rowCard.center.x + side * (rowCard.width + gap), rowTop - rowCard.height * 0.5f);
    }

    private float WorldHeight(float depth)
    {
        Vector3 bottom = viewCamera.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
        Vector3 top = viewCamera.ViewportToWorldPoint(new Vector3(0f, 1f, depth));
        return Vector3.Distance(bottom, top);
    }

    private void SetPose(DisplayCard card, Vector2 screen, float height, float depth, float amount,
        Quaternion? facing = null)
    {
        Vector3 point = viewCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
        float worldHeight = height * WorldHeight(depth);
        Quaternion rotation = facing ?? viewCamera.transform.rotation * Quaternion.Euler(pitch, 0f, 0f);
        Transform root = card.Transform;
        root.SetPositionAndRotation(Vector3.Lerp(root.position, point, amount),
            Quaternion.Slerp(root.rotation, rotation, amount));
        root.localScale = Vector3.Lerp(root.localScale, new Vector3(worldHeight * CardAspect, worldHeight, 1f), amount);
    }

    private Vector2 ScreenCenter(RectTransform rect)
    {
        return RectTransformUtility.WorldToScreenPoint(viewCamera, rect.TransformPoint(rect.rect.center));
    }

    private float ScreenHeightOf(RectTransform rect)
    {
        Vector2 top = RectTransformUtility.WorldToScreenPoint(viewCamera,
            rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMax)));
        Vector2 bottom = RectTransformUtility.WorldToScreenPoint(viewCamera,
            rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMin)));
        return Vector2.Distance(top, bottom) / Screen.height;
    }

    private float CenterHeight()
    {
        RectTransform center = Carousel.CenterView;
        return center != null ? ScreenHeightOf(center) : emptyHandDropSize.y;
    }

    private Vector3 TrashPosition()
    {
        return stage.TableHole.position + viewCamera.transform.rotation * trashOffset;
    }

    private DisplayCard CreateCard(int index, CardData data)
    {
        bool blank = data == null;
        Material material = blank && emptyDissolveMaterial != null
            ? new Material(emptyDissolveMaterial)
            : new Material(cardShader);

        if (blank && emptyDissolveMaterial != null)
        {
            material.SetTexture("_Texture2D", blankCardTexture);
            material.SetFloat("_DissolveProgress", 1f);
            material.SetFloat("_DissolveProgressDuration", 1f);
            material.SetFloat("_DissolveProgressDelay", 0f);
            material.SetFloat("_NoiseScale", 35f);
            material.SetFloat("_DissolveThickness", 4f);
        }
        else
        {
            Texture2D face = data != null && data.texture != null ? data.texture : blankCardTexture;
            material.SetTexture("_UnlitColorMap", face);
            material.SetColor("_UnlitColor", new Color(cardBrightness, cardBrightness, cardBrightness, 1f));
            material.SetFloat("_AlphaCutoffEnable", 1f);
            material.SetFloat("_AlphaCutoff", 0.25f);
            material.EnableKeyword("_ALPHATEST_ON");
        }

        GameObject instance = new GameObject(blank ? "Blank Reward" : data.CardName,
            typeof(MeshFilter), typeof(MeshRenderer));
        instance.layer = viewCamera.gameObject.layer;
        instance.GetComponent<MeshFilter>().sharedMesh = GetCardMesh();
        MeshRenderer renderer = instance.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return new DisplayCard { Index = index, Data = data, Transform = instance.transform, Material = material };
    }

    private Mesh GetCardMesh()
    {
        if (cardMesh != null)
            return cardMesh;

        cardMesh = new Mesh { name = "Slot Reward Card" };
        cardMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f),
            new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f)
        };
        cardMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        cardMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        cardMesh.RecalculateNormals();
        cardMesh.RecalculateTangents();
        return cardMesh;
    }

    private static void DestroyCard(DisplayCard card)
    {
        if (card == null)
            return;

        Destroy(card.Material);
        if (card.Transform != null)
            Destroy(card.Transform.gameObject);
    }

    private void BuildOverlay()
    {
        if (overlay != null)
            return;

        GameObject root = new GameObject("Slot Reward Controls", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        overlay = root.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 80;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        spinButton = CreateButton("SPIN", new Vector2(0.5f, 0.58f), StartSpin);
        nextButton = CreateButton("NEXT", new Vector2(0.76f, 0.42f), FinishLocal);

        GameObject icon = new GameObject("Trash", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(root.transform, false);
        trash = (RectTransform)icon.transform;
        trash.sizeDelta = new Vector2(66f, 66f);
        Image image = icon.GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = trashIcon;
        image.preserveAspect = true;
        image.enabled = trashIcon != null;
        trash.gameObject.SetActive(false);

        GameObject drop = new GameObject("Empty Hand Drop Area", typeof(RectTransform),
            typeof(Image), typeof(Outline));
        emptyDropArea = (RectTransform)drop.transform;
        emptyDropArea.SetParent(root.transform, false);
        Image fill = drop.GetComponent<Image>();
        fill.color = new Color(0.78f, 0.69f, 0.51f, 0.12f);
        fill.raycastTarget = false;
        Outline rim = drop.GetComponent<Outline>();
        rim.useGraphicAlpha = false;
        rim.effectColor = new Color(0.78f, 0.69f, 0.51f, 0.22f);
        emptyDropArea.gameObject.SetActive(false);
    }

    private Button CreateButton(string label, Vector2 anchor, UnityEngine.Events.UnityAction action)
    {
        GameObject obj = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = (RectTransform)obj.transform;
        rect.SetParent(overlay.transform, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(140f, 48f);

        Image background = obj.GetComponent<Image>();
        background.color = new Color(0.17f, 0.14f, 0.10f, 0.91f);
        Button button = obj.GetComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(action);

        GameObject title = new GameObject("Label", typeof(TextMeshProUGUI));
        title.transform.SetParent(rect, false);
        TextMeshProUGUI text = title.GetComponent<TextMeshProUGUI>();
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 25;
        text.text = label;
        text.raycastTarget = false;
        return button;
    }

    private void CancelDrag()
    {
        dragged = null;
        isOverCenter = false;
        scrollDirection = 0;
        BeginReturn();
    }

    private void ClearPreview()
    {
        if (previewGroup != null)
            previewGroup.alpha = originalAlpha;

        DestroyCard(discarded);
        discarded = null;
        previewView = null;
        previewGroup = null;
        replacementId = 0;
        returningPreview = false;
        if (trash != null)
            trash.gameObject.SetActive(false);
    }

    public void Close(uint requestRound)
    {
        if (round == requestRound)
            Close();
    }

    public void Close()
    {
        if (interaction == Interaction.Closed)
            return;

        interaction = Interaction.Closed;
        if (animation != null)
            StopCoroutine(animation);

        animation = null;
        CancelDrag();
        ClearPreview();
        foreach (DisplayCard card in rewards)
            DestroyCard(card);

        rewards.Clear();
        if (emptyDropArea != null)
            emptyDropArea.gameObject.SetActive(false);
        if (overlay != null)
            overlay.gameObject.SetActive(false);

        if (look != null)
            look.SlotLookTarget = null;
        if (interactor != null)
            interactor.SlotInput = false;
        if (installer != null)
            installer.EndSlot();

        Cursor.lockState = previousLock;
        Cursor.visible = previousCursorVisible;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && interaction == Interaction.Ready)
            CancelDrag();
    }

    private void OnDisable()
    {
        Close();
    }

    private void OnDestroy()
    {
        if (cardMesh != null)
            Destroy(cardMesh);
    }
}
