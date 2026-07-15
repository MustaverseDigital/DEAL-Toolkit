using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Assembly-level setup for the EditMode tests.
    ///
    /// Several runtime paths (DealLogger, RNGProvider) lazily resolve
    /// <see cref="Mustaverse.DEAL.DealConfig"/>.Instance via Resources.FindObjectsOfTypeAll. In a headless
    /// test / CI environment there is no DEALConfigSettings asset, so that resolution logs
    /// <c>Debug.LogError("DEALConfigSettings not found in Resources...")</c> — which the Unity
    /// Test Framework treats as an unexpected error and fails the test (it was sinking
    /// RNGProvider_DeterministicAcrossInit).
    ///
    /// Providing an in-memory DealConfig before any test runs makes the lazy resolution succeed
    /// cleanly without touching production behavior. Guarded so only one is ever created.
    /// </summary>
    [SetUpFixture]
    public class TestEnvironmentSetup
    {
        [OneTimeSetUp]
        public void EnsureDealConfig()
        {
            if (!Resources.FindObjectsOfTypeAll<DealConfig>().Any())
            {
                ScriptableObject.CreateInstance<DealConfig>();
            }
        }
    }
}
