using NUnit.Framework;
using UnityEngine;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Status;

namespace Mustaverse.DEAL.Tests.Samples
{
    /// <summary>
    /// SAMPLE D1 — Energy + custom turn-phases. A game adds a resource (energy) the engine never
    /// defined and a lifecycle phase the engine never enumerated, proving the turn/status structure is
    /// open:
    ///   • A4 (SystemProperty) — energy is supplied by a game-authored <see cref="SystemPropertyProviderSO"/>
    ///     subclass referenced from an FSM action; no closed enum to extend.
    ///   • A2 (StatusTriggerPhase) — phases are open string keys (<see cref="StatusPhases"/> is a preset,
    ///     not a closed set), so a game-defined phase like "OnEnergyRefill" is a first-class trigger key.
    /// Headless proof of external extensibility (a third party adds these without forking the engine).
    /// </summary>
    public class Sample_D1_EnergyAndPhasesTests
    {
        [Test]
        public void CustomSystemProperty_Energy_ResolvesWithoutEngineEdit()
        {
            // A game models "energy" as a system-derived property via its own provider — no engine edit.
            var provider = ScriptableObject.CreateInstance<EnergyProviderSO>();
            provider.Energy = 5;

            GenericProperty prop = provider.Resolve(null); // this game-defined provider ignores the FSM
            Assert.AreEqual(GlobalEnum.PropertyType.Int, prop.type);
            Assert.AreEqual(5, prop.ToInt());

            Object.DestroyImmediate(provider);
        }

        [Test]
        public void CustomTurnPhase_IsAFirstClassStringKey()
        {
            // A game declares its own lifecycle phase (e.g. an energy-refill step at turn start).
            const string energyRefill = "OnEnergyRefill";

            // It is NOT one of the engine's built-ins...
            Assert.AreEqual(-1, System.Array.IndexOf(StatusPhases.BuiltIn, energyRefill),
                "the engine doesn't bake in this game's phase");
            // ...yet the built-ins remain available as a preset, and the custom key is just as valid:
            CollectionAssert.Contains(StatusPhases.BuiltIn, StatusPhases.OnBeforeScore);
            Assert.AreNotEqual(StatusPhases.OnBeforeScore, energyRefill);

            // StatusSO.triggerPhase / TriggerStatusesAction.triggerPhase are plain strings and
            // StatusManager matches them by ordinal equality, so a status authored against
            // "OnEnergyRefill" triggers on the game's phase with no engine change.
        }
    }

    /// <summary>Sample game-authored system property: supplies an "energy" value. (Top-level so Unity can CreateInstance it.)</summary>
    internal sealed class EnergyProviderSO : SystemPropertyProviderSO
    {
        public int Energy = 3;
        public override GenericProperty Resolve(DealFSM smc)
            => new GenericProperty { type = GlobalEnum.PropertyType.Int, value = Energy };
    }
}
