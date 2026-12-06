using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// Drives the _Progress property of a material using two independent sources:
/// a continuous sine oscillation and one-shot sine pulses. Both can run at the
/// same time; the visible value is the greatest active contribution.
/// </summary>
public class ProgressShaderController : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private CustomPassVolume customPassVolume;
    [SerializeField] private int materialIndex;
    [SerializeField] private string progressProperty = "_Progress";

    [Header("Continuous Sine")]
    [SerializeField, Min(0f)] private float continuousMaximumProgress = 1f;
    [SerializeField, Min(0.01f)] private float continuousPeriod = 1f;

    [Header("One-Shot Sine")]
    [SerializeField, Min(0f)] private float oneShotMaximumProgress = 1f;
    [SerializeField, Min(0.01f)] private float oneShotPeriod = 1f;

    [Header("Animation")]
    [SerializeField] private bool playContinuousOnEnable;
    [SerializeField] private bool useUnscaledTime;

    private static readonly int DefaultProgressId = Shader.PropertyToID("_Progress");

    private Material materialInstance;
    private int progressPropertyId;
    private float continuousElapsed;
    private float oneShotElapsed;
    private bool continuousPlaying;
    private bool oneShotPlaying;

    public float ContinuousMaximumProgress
    {
        get => continuousMaximumProgress;
        set => continuousMaximumProgress = Mathf.Max(0f, value);
    }

    public float ContinuousPeriod
    {
        get => continuousPeriod;
        set => continuousPeriod = Mathf.Max(0.01f, value);
    }

    public float OneShotMaximumProgress
    {
        get => oneShotMaximumProgress;
        set => oneShotMaximumProgress = Mathf.Max(0f, value);
    }

    public float OneShotPeriod
    {
        get => oneShotPeriod;
        set => oneShotPeriod = Mathf.Max(0.01f, value);
    }

    public bool IsContinuousPlaying =>
        continuousPlaying;

    public bool IsOneShotPlaying =>
        oneShotPlaying;

    public float Progress =>
        materialInstance != null && materialInstance.HasProperty(progressPropertyId)
            ? materialInstance.GetFloat(progressPropertyId)
            : 0f;

    private void Awake()
    {
        ResolveTarget();
    }

    private void OnEnable()
    {
        ResolveTarget();

        if (playContinuousOnEnable)
            StartContinuous();
        else
            SetProgress(0f);
    }

    private void Update()
    {
        if (materialInstance == null ||
            (!continuousPlaying && !oneShotPlaying))
        {
            return;
        }

        float deltaTime = useUnscaledTime
            ? Time.unscaledDeltaTime
            : Time.deltaTime;

        if (continuousPlaying)
            continuousElapsed += deltaTime;

        if (oneShotPlaying)
        {
            oneShotElapsed += deltaTime;

            if (oneShotElapsed >= Mathf.Max(0.01f, oneShotPeriod))
                oneShotPlaying = false;
        }

        float continuousValue = continuousPlaying
            ? EvaluateContinuousSine()
            : 0f;

        float oneShotValue = oneShotPlaying
            ? EvaluateOneShotSine()
            : 0f;

        SetProgress(Mathf.Max(continuousValue, oneShotValue));

        if (!continuousPlaying && !oneShotPlaying)
            SetProgress(0f);
    }

    /// <summary>
    /// Starts the independent continuous sine source.
    /// </summary>
    public void StartContinuous()
    {
        ResolveTarget();

        Debug.Log(
            $"[ProgressShaderController] StartContinuous object={name} material={(materialInstance != null ? materialInstance.name : "NULL")} hasProperty={(materialInstance != null && materialInstance.HasProperty(progressPropertyId))} period={continuousPeriod} max={continuousMaximumProgress}",
            this);
        continuousElapsed = 0f;
        continuousPlaying = true;
    }

    /// <summary>
    /// Stops only the continuous source. A running one-shot pulse is preserved.
    /// </summary>
    public void StopContinuous()
    {
        continuousPlaying = false;
        continuousElapsed = 0f;

        if (!oneShotPlaying)
            SetProgress(0f);
    }

    /// <summary>
    /// Starts or restarts an independent one-shot sine pulse. It does not stop
    /// the continuous source if it is currently active.
    /// </summary>
    public void PlayOneShot()
    {
        ResolveTarget();
        oneShotElapsed = 0f;
        oneShotPlaying = true;
    }

    /// <summary>
    /// Stops only the current one-shot pulse. A running continuous source is preserved.
    /// </summary>
    public void StopOneShot()
    {
        oneShotPlaying = false;
        oneShotElapsed = 0f;

        if (!continuousPlaying)
            SetProgress(0f);
    }

    /// <summary>
    /// Starts both sources. Useful for callers that want the two effects active together.
    /// </summary>
    public void SetProgressImmediate(float value)
    {
        continuousPlaying = false;
        oneShotPlaying = false;
        continuousElapsed = 0f;
        oneShotElapsed = 0f;
        SetProgress(value);
    }

    public void Play()
    {
        StartContinuous();
        PlayOneShot();
    }

    /// <summary>
    /// Stops both animation sources and resets _Progress to zero.
    /// </summary>
    public void Stop()
    {
        continuousPlaying = false;
        oneShotPlaying = false;
        continuousElapsed = 0f;
        oneShotElapsed = 0f;
        SetProgress(0f);
    }

    private float EvaluateContinuousSine()
    {
        float normalizedTime =
            continuousElapsed / Mathf.Max(0.01f, continuousPeriod);

        return (Mathf.Sin(normalizedTime * Mathf.PI * 2f) * 0.5f + 0.5f) *
               Mathf.Max(0f, continuousMaximumProgress);
    }

    private float EvaluateOneShotSine()
    {
        return EvaluateSine(
            oneShotElapsed,
            oneShotPeriod,
            oneShotMaximumProgress);
    }

    private float EvaluateSine(
        float time,
        float sourcePeriod,
        float sourceMaximum)
    {
        float normalizedTime = Mathf.Clamp01(
            time / Mathf.Max(0.01f, sourcePeriod));

        return Mathf.Sin(normalizedTime * Mathf.PI) *
               Mathf.Max(0f, sourceMaximum);
    }

    private void ResolveTarget()
    {
        if (materialInstance != null)
            return;

        if (customPassVolume == null)
            customPassVolume = GetComponent<CustomPassVolume>();

        if (customPassVolume != null &&
            customPassVolume.customPasses != null)
        {
            foreach (CustomPass customPass in customPassVolume.customPasses)
            {
                if (customPass is FullScreenCustomPass fullScreenPass &&
                    fullScreenPass.fullscreenPassMaterial != null)
                {
                    materialInstance =
                        new Material(fullScreenPass.fullscreenPassMaterial)
                        {
                            name = fullScreenPass.fullscreenPassMaterial.name + " (Runtime)"
                        };

                    fullScreenPass.fullscreenPassMaterial =
                        materialInstance;
                    break;
                }
            }
        }

        if (materialInstance == null)
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();

            if (targetRenderer != null)
            {
                Material[] materials = targetRenderer.materials;

                if (materialIndex >= 0 &&
                    materialIndex < materials.Length)
                {
                    materialInstance = materials[materialIndex];
                }
            }
        }

        progressPropertyId = string.IsNullOrEmpty(progressProperty)
            ? DefaultProgressId
            : Shader.PropertyToID(progressProperty);

        if (materialInstance == null)
        {
            Debug.LogWarning(
                $"{nameof(ProgressShaderController)} on {name}: no target material was found. Assign CustomPassVolume or Renderer.",
                this);
            return;
        }

        if (!materialInstance.HasProperty(progressPropertyId))
        {
            Debug.LogWarning(
                $"{nameof(ProgressShaderController)} on {name}: material {materialInstance.name} has no property {progressProperty}.",
                this);
        }
    }

    private void SetProgress(float value)
    {
        if (materialInstance == null ||
            !materialInstance.HasProperty(progressPropertyId))
        {
            return;
        }

        materialInstance.SetFloat(
            progressPropertyId,
            Mathf.Clamp(
                value,
                0f,
                Mathf.Max(
                    continuousMaximumProgress,
                    oneShotMaximumProgress)));
    }
}
