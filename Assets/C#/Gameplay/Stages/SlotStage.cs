using System;

public class SlotStage : ITurnStage
{
    private readonly SlotRewardStage rewards;

    public SlotStage(SlotRewardStage rewards)
    {
        this.rewards = rewards;
    }

    public TurnStage Id => TurnStage.Slot;

    public bool CanSkip => true;

    public void Begin(Player player, Action onFinished)
    {
        if (rewards == null || !rewards.Begin(player, onFinished))
            onFinished();
    }
}
