using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ButtonAnimator : MonoBehaviour
{
    [Header("Button")]
    [SerializeField] private Button button;

    [Header("Scale Animation")]
    [SerializeField] private float pressScale = 1.1f;
    [SerializeField] private float scaleUpDuration = 0.08f;
    [SerializeField] private float scaleDownDuration = 0.12f;

    [Header("Image Tint")]
    [SerializeField] private Image targetImage;
    [SerializeField] private Color targetTint = Color.white;

    [Header("Image Alpha")]
    [SerializeField, Range(0f, 1f)] private float targetAlpha = 1f;

    [Header("Color Animation")]
    [SerializeField] private float colorAnimationDuration = 0.08f;

    private Vector3 _originalScale;
    private Color _originalColor;
    private Coroutine _animationCoroutine;

    private void Awake()
    {
        if (button == null)
            button = GetComponent<Button>();

        _originalScale = transform.localScale;

        if (targetImage != null)
            _originalColor = targetImage.color;

        button.onClick.AddListener(Play);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(Play);
    }

    public void Play()
    {
        if (_animationCoroutine != null)
            StopCoroutine(_animationCoroutine);

        _animationCoroutine = StartCoroutine(PlayAnimation());
    }

    private IEnumerator PlayAnimation()
    {
        yield return Scale(
            _originalScale,
            _originalScale * pressScale,
            scaleUpDuration
        );

        yield return ChangeColor(
            targetImage != null ? targetImage.color : Color.white,
            GetTargetColor(),
            colorAnimationDuration
        );

        yield return Scale(
            transform.localScale,
            _originalScale,
            scaleDownDuration
        );

        if (targetImage != null)
            targetImage.color = _originalColor;

        transform.localScale = _originalScale;

        _animationCoroutine = null;
    }

    private IEnumerator Scale(
        Vector3 from,
        Vector3 to,
        float duration)
    {
        if (duration <= 0f)
        {
            transform.localScale = to;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsed / duration
            );

            progress = SmoothStep(progress);

            transform.localScale = Vector3.Lerp(
                from,
                to,
                progress
            );

            yield return null;
        }

        transform.localScale = to;
    }

    private IEnumerator ChangeColor(
        Color from,
        Color to,
        float duration)
    {
        if (targetImage == null)
            yield break;

        if (duration <= 0f)
        {
            targetImage.color = to;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsed / duration
            );

            progress = SmoothStep(progress);

            targetImage.color = Color.Lerp(
                from,
                to,
                progress
            );

            yield return null;
        }

        targetImage.color = to;
    }

    private Color GetTargetColor()
    {
        Color color = targetTint;
        color.a = targetAlpha;

        return color;
    }

    private float SmoothStep(float value)
    {
        return value * value * (3f - 2f * value);
    }
}