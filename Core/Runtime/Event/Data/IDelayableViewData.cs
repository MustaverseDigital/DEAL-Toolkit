namespace Mustaverse.DEAL
{
    public interface IDelayableViewData
    {
        public bool PlayImmediate { get; }
        public bool WaitForCompletion { get; }
        public float PlaybackDelay { get; }
    }
}