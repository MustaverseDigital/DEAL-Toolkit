using System.Collections.Generic;
using Mustaverse.DEAL.Command;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>
    /// Orchestrates ordered score stages: BaseScore → Modifiers → Statuses → Final.
    /// Collects all GameCommands produced by stages and batch-executes them.
    /// </summary>
    [CreateAssetMenu(fileName = "ScorePipeline", menuName = "DEAL/Scoring/Score Pipeline")]
    public class ScorePipeline : ScriptableObject
    {
        [SerializeField] private ScoreStage[] stages;

        // Reusable command buffer
        private readonly List<GameCommand> _commandBuffer = new List<GameCommand>();

        /// <summary>
        /// Run the full pipeline. Each stage produces commands that are batch-executed.
        /// </summary>
        public void Execute(ScoreContext context)
        {
            _commandBuffer.Clear();

            if (stages == null) return;

            foreach (var stage in stages)
            {
                if (stage != null)
                {
                    stage.Execute(context, _commandBuffer);
                }
            }

            // Batch-execute all produced commands
            if (CommandProcessor.Instance != null && _commandBuffer.Count > 0)
            {
                CommandProcessor.Instance.ExecuteAll(_commandBuffer);
            }

            DealLogger.Log(LogCategory.GameLogic,
                $"ScorePipeline: {stages.Length} stages, {_commandBuffer.Count} commands, final={context.FinalScore}");
        }
    }
}
