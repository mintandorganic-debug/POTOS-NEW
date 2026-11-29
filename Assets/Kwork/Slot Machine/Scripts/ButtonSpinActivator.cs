using UnityEngine;
using UnityEngine.UI;

public class ButtonSpinActivator : MonoBehaviour
{
    [Header("Activation")]
    [SerializeField] private Button button;

    [SerializeField] private MonoBehaviour targetBehaviour;

    [Header("Optional Animation")]
    [SerializeField] private ButtonAnimator buttonAnimator;

    private ISpinController _spinController;

    private void Awake()
    {
        _spinController = targetBehaviour as ISpinController;

        if (_spinController == null)
        {
            Debug.LogError(
                "Target must implement ISpinController.",
                this
            );

            enabled = false;
            return;
        }

        if (button == null)
        {
            Debug.LogError("Button is not assigned.", this);
            enabled = false;
            return;
        }

        button.onClick.AddListener(Activate);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(Activate);
    }

    private void Activate()
    {
        if (_spinController.IsSpinning)
            return;

        buttonAnimator?.Play();

        _spinController.Spin();
    }
}