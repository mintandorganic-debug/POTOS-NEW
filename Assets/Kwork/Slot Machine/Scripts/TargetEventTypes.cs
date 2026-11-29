public enum TargetEventType
{
    Click,
    HoverEnter,
    HoverExit
}

public enum TargetActionType
{
    Spin,
    StopSpin
}

public interface ITargetEventAction
{
    void Execute(TargetActionType action);
}