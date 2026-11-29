using System.Collections;
using UnityEngine;

public class TransformSpinController : MonoBehaviour, ISpinController, ITargetEventAction
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Rotation")]
    [SerializeField] private Vector3 rotationAxis = Vector3.up;
    [SerializeField] private float maxRotationSpeed = 720f;

    [Header("Timing")]
    [SerializeField] private float spinDuration = 3f;
    [SerializeField] private float accelerationDuration = 0.5f;
    [SerializeField] private float decelerationDuration = 1f;

    [Header("Curves")]
    [SerializeField] private AnimationCurve accelerationCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [SerializeField] private AnimationCurve decelerationCurve =
        AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    private Coroutine _spinCoroutine;
    private bool _stopRequested;

    public bool IsSpinning => _spinCoroutine != null;

    private void Awake()
    {
        if (target == null)
            target = transform;

        if (rotationAxis.sqrMagnitude > 0f)
            rotationAxis.Normalize();
        else
            rotationAxis = Vector3.up;
    }

    public void Spin()
    {
        Debug.Log($"[{name}] Spin() called!", this);

        if (IsSpinning)
        {
            Debug.Log($"[{name}] Already spinning. Ignoring request.", this);
            return;
        }

        _stopRequested = false;
        _spinCoroutine = StartCoroutine(SpinRoutine());

        Debug.Log($"[{name}] Spin coroutine started.", this);
    }

    public void StopSpin()
    {
        if (!IsSpinning)
            return;

        _stopRequested = true;
    }

    private IEnumerator SpinRoutine()
    {
        Debug.Log($"[{name}] SpinRoutine started. Target: {target.name}", this);
        
        float elapsed = 0f;
        float currentSpeed = 0f;

        float accelerationTime = Mathf.Max(0f, accelerationDuration);
        float decelerationTime = Mathf.Max(0f, decelerationDuration);
        float totalDuration = Mathf.Max(0f, spinDuration);

        // Не допускаем отрицательной продолжительности.
        float constantSpeedDuration = Mathf.Max(
            0f,
            totalDuration - accelerationTime - decelerationTime
        );

        while (elapsed < totalDuration || _stopRequested)
        {
            if (_stopRequested)
                break;

            float deltaTime = Time.deltaTime;
            elapsed += deltaTime;

            if (accelerationTime > 0f && elapsed < accelerationTime)
            {
                float t = elapsed / accelerationTime;
                currentSpeed = maxRotationSpeed *
                    accelerationCurve.Evaluate(t);
            }
            else if (elapsed < accelerationTime + constantSpeedDuration)
            {
                currentSpeed = maxRotationSpeed;
            }
            else if (decelerationTime > 0f)
            {
                float t = Mathf.Clamp01(
                    (elapsed - accelerationTime - constantSpeedDuration)
                    / decelerationTime
                );

                currentSpeed = maxRotationSpeed *
                    decelerationCurve.Evaluate(t);
            }
            else
            {
                currentSpeed = 0f;
            }

            target.Rotate(
                rotationAxis,
                currentSpeed * deltaTime,
                Space.Self
            );

            yield return null;
        }

        Debug.Log($"[{name}] SpinRoutine finished.", this);
        
        _spinCoroutine = null;
        _stopRequested = false;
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
}