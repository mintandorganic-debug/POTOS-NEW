using UnityEngine;
using UnityEngine.UI;

public class CardExchangeCard : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private RawImage image;
    [SerializeField] private GameObject selectedMark;
    [SerializeField] private RectTransform visualRoot;
    [SerializeField, Min(0.01f)] private float flipDuration = 0.22f;

    // The card back has transparent margins in its source texture.
    private static readonly Rect BackUv = new Rect(100f / 961f, 87f / 1218f, 744f / 961f, 1051f / 1218f);
    private static readonly Rect FullUv = new Rect(0f, 0f, 1f, 1f);

    [SerializeField, HideInInspector] private Texture cardBack;
    private Texture face;
    private float flipTime;
    private bool flipping;

    public RectTransform Rect => (RectTransform)transform;
    public Texture Texture => image.texture;

    public void Setup(Texture texture)
    {
        if (button != null)
            button.enabled = false;

        if (selectedMark != null)
            selectedMark.SetActive(false);

        Show(texture);
    }

    public void Show(Texture texture)
    {
        flipping = false;
        face = null;
        ApplyTexture(texture);
        visualRoot.localScale = Vector3.one;
    }

    public void SetLocked() => image.color = new Color(0.65f, 0.65f, 0.65f, 1f);

    public void Reveal(Texture texture)
    {
        if (texture == null || image.texture == texture || flipping)
            return;

        face = texture;
        flipTime = 0f;
        flipping = true;
    }

    private void ApplyTexture(Texture texture)
    {
        image.texture = texture;
        image.uvRect = texture != null && texture == cardBack ? BackUv : FullUv;
    }

    public void Configure(RawImage art, Texture back)
    {
        image = art;
        cardBack = back;
        visualRoot = art.rectTransform;
    }

    private void Update()
    {
        if (!flipping)
            return;

        flipTime += Time.unscaledDeltaTime;
        float progress = Mathf.Clamp01(flipTime / flipDuration);
        if (progress >= 0.5f)
            ApplyTexture(face);

        visualRoot.localScale = new Vector3(Mathf.Abs(Mathf.Cos(progress * Mathf.PI)), 1f, 1f);
        if (progress >= 1f)
            flipping = false;
    }
}
