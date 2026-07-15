using System.Linq;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL
{
    public class DealConfig : ScriptableObject
    {
        private static DealConfig _instance;
        public static DealConfig Instance
        {
            get
            {
                if (_instance is null)
                {
                    // Try to load from Resources any existing instance of DealConfig type
                    _instance = Resources.FindObjectsOfTypeAll<DealConfig>().FirstOrDefault();
                    if (_instance is null)
                    {
                        Debug.LogError("DEALConfigSettings not found in Resources. Please create it.");
                    }
                    else
                    {
                        // Initialize the logger with the config settings
                        DealLogger.Config = _instance.logConfig;
                    }
                }
                return _instance;
            }
        }

        [Header("Trait Settings")]
        [SerializeField]
        private TraitSettings[] traits;
        public TraitSettings[] Traits => traits;

        [Header("Logging Configuration")]
        [Tooltip("Configure which log categories are enabled and logging behavior")]
        [SerializeField]
        private DealLogConfig logConfig = new DealLogConfig();
        
        /// <summary>
        /// Gets the logging configuration. Changes to this config affect DealLogger behavior.
        /// </summary>
        public DealLogConfig LogConfig => logConfig;

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Assets/Create/DEAL Config")]
        public static void CreateAsset()
        {
            var path = UnityEditor.EditorUtility.SaveFilePanelInProject("Save Config", "DEALConfigSettings", "asset", string.Empty);
            if (string.IsNullOrEmpty(path))
                return;

            var configObject = CreateInstance<DealConfig>();
            configObject.traits = configObject._defaultTraits.Select(t => 
            {
                var trait = new TraitSettings
                {
                    name = t.name,
                    isUnique = t.isUnique,
                    isDefault = t.isDefault
                };
                return trait;
            }).ToArray();
            UnityEditor.AssetDatabase.CreateAsset(configObject, path);

            // Add the config asset to the build
            var preloadedAssets = UnityEditor.PlayerSettings.GetPreloadedAssets().ToList();
            preloadedAssets.Add(configObject);
            UnityEditor.PlayerSettings.SetPreloadedAssets(preloadedAssets.ToArray());
        }
#endif
        
        private readonly TraitSettings[] _defaultTraits = 
        {
            new TraitSettings { name = "Modifier", isUnique = false, isDefault = true },
            new TraitSettings { name = "Suit", isUnique = true, isDefault = true },
            new TraitSettings { name = "Number", isUnique = true, isDefault = true },
            new TraitSettings { name = "Card Front", isUnique = false, isDefault = true },
            new TraitSettings { name = "Card Back", isUnique = false, isDefault = true }
        };
        
    }
}