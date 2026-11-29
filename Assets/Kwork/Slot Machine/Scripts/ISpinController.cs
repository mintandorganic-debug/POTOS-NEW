public interface ISpinController
{
    bool IsSpinning { get; }

    void Spin();

    void StopSpin();
}