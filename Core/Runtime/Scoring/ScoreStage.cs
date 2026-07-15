using System.Collections.Generic;
using Mustaverse.DEAL.Command;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>
    /// Abstract base for a stage in the score pipeline.
    /// Each stage reads the ScoreContext, produces GameCommands, and optionally modifies context.
    /// </summary>
    public abstract class ScoreStage : ScriptableObject
    {
        /// <summary>
        /// Execute this stage. Read from context, produce commands.
        /// Commands are collected by ScorePipeline and batch-executed.
        /// </summary>
        public abstract void Execute(ScoreContext context, List<GameCommand> commands);
    }
}
