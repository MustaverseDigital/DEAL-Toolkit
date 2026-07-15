using System.Collections.Generic;

namespace Mustaverse.DEAL.Command
{
    /// <summary>
    /// Interface for anything that produces GameCommands (effects, statuses, score stages).
    /// Implementing this signals that the class produces auditable state mutations.
    /// </summary>
    public interface ICommandProducer
    {
        /// <summary>
        /// Produce commands describing the state mutations this producer wants to make.
        /// Commands are not applied yet — they are submitted to CommandProcessor for execution.
        /// </summary>
        IEnumerable<GameCommand> ProduceCommands();
    }
}
