using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class TargetEventController : MonoBehaviour
{
    [Serializable]
    private class EventBinding
    {
        [SerializeField] private GameObject target;
        [SerializeField] private TargetEventType eventType;
        [SerializeField] private TargetActionType action;
        [SerializeField] private List<MonoBehaviour> receivers = new();

        public GameObject Target => target;
        public TargetEventType EventType => eventType;
        public TargetActionType Action => action;
        public List<MonoBehaviour> Receivers => receivers;
    }

    [Header("References")]
    [SerializeField] private List<EventBinding> bindings = new();

    [Header("Debug")]
    [SerializeField] private bool debugEvents = true;
    [SerializeField] private bool debugBindings = true;
    [SerializeField] private bool debugReceivers = true;

    private readonly List<RaycastResult> hits = new();
    private GameObject hoveredTarget;

    private void Update()
    {
        EventSystem events = EventSystem.current;
        Mouse mouse = Mouse.current;

        if (events == null || mouse == null || bindings.Count == 0)
            return;

        PointerEventData pointer = new PointerEventData(events)
        {
            position = Cursor.lockState == CursorLockMode.Locked
                ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                : mouse.position.ReadValue()
        };

        events.RaycastAll(pointer, hits);
        GameObject nextTarget = hits.Count > 0 ? hits[0].gameObject : null;

        if (nextTarget != hoveredTarget)
        {
            if (hoveredTarget != null)
                HandleTargetEvent(hoveredTarget, TargetEventType.HoverExit);

            hoveredTarget = nextTarget;

            if (hoveredTarget != null)
                HandleTargetEvent(hoveredTarget, TargetEventType.HoverEnter);
        }

        if (hoveredTarget != null && mouse.leftButton.wasPressedThisFrame)
            HandleTargetEvent(hoveredTarget, TargetEventType.Click);
    }

    private void OnDisable()
    {
        hoveredTarget = null;
    }

    private void HandleTargetEvent(
        GameObject target,
        TargetEventType eventType)
    {
        if (debugEvents)
        {
            Debug.Log(
                $"[TargetEventController] EVENT RECEIVED | " +
                $"Target: {(target != null ? target.name : "NULL")} | " +
                $"Event: {eventType}",
                this);
        }

        if (target == null)
        {
            Debug.LogWarning(
                "[TargetEventController] Received event with NULL target.",
                this);
            return;
        }

        bool bindingFound = false;

        foreach (EventBinding binding in bindings)
        {
            if (binding.Target == null)
            {
                if (debugBindings)
                {
                    Debug.LogWarning(
                        "[TargetEventController] Binding has no target assigned.",
                        this);
                }

                continue;
            }

            bool isTarget =
                target == binding.Target ||
                target.transform.IsChildOf(binding.Target.transform);

            bool isEvent = binding.EventType == eventType;

            if (debugBindings)
            {
                Debug.Log(
                    $"[TargetEventController] CHECK BINDING | " +
                    $"Target: {binding.Target.name} | " +
                    $"TargetMatch: {isTarget} | " +
                    $"Event: {binding.EventType} | " +
                    $"EventMatch: {isEvent} | " +
                    $"Action: {binding.Action}",
                    this);
            }

            if (!isTarget || !isEvent)
                continue;

            bindingFound = true;

            if (debugBindings)
            {
                Debug.Log(
                    $"[TargetEventController] BINDING MATCHED | " +
                    $"{binding.Target.name} -> {binding.Action}",
                    this);
            }

            foreach (MonoBehaviour receiver in binding.Receivers)
            {
                if (receiver == null)
                {
                    Debug.LogWarning(
                        "[TargetEventController] Receiver is NULL. " +
                        "Check the Receivers list in Inspector.",
                        this);
                    continue;
                }

                if (receiver is ITargetEventAction actionReceiver)
                {
                    if (debugReceivers)
                    {
                        Debug.Log(
                            $"[TargetEventController] EXECUTE | " +
                            $"Receiver: {receiver.GetType().Name} | " +
                            $"Action: {binding.Action}",
                            receiver);
                    }

                    actionReceiver.Execute(binding.Action);
                }
                else
                {
                    Debug.LogWarning(
                        $"[TargetEventController] Receiver " +
                        $"{receiver.GetType().Name} does NOT implement " +
                        $"ITargetEventAction!",
                        receiver);
                }
            }
        }

        if (!bindingFound && debugBindings)
        {
            Debug.LogWarning(
                $"[TargetEventController] NO MATCHING BINDING | " +
                $"Target: {target.name} | Event: {eventType}",
                this);
        }
    }
}