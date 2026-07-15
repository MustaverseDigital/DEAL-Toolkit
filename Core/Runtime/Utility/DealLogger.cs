using System;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// ========================================================================
    /// DEAL LOGGING SYSTEM - GUIDELINES FOR AI AGENTS AND DEVELOPERS
    /// ========================================================================
    /// 
    /// This is the centralized logging utility for the DEAL framework.
    /// ALL debug logging in DEAL and game-specific code MUST use this class
    /// instead of direct Debug.Log calls.
    /// 
    /// USAGE:
    /// - DealLogger.Log(LogCategory.UI, "Dialog opened");
    /// - DealLogger.LogWarning(LogCategory.FSM, "State not found");
    /// - DealLogger.LogError(LogCategory.Card, "Card data is null");
    /// 
    /// RULES FOR AI AGENTS:
    /// 1. NEVER use Debug.Log/LogWarning/LogError directly in DEAL code
    /// 2. ALWAYS use DealLogger with an appropriate LogCategory
    /// 3. Choose the most specific category for your log message
    /// 4. Use LogError only for actual errors, LogWarning for recoverable issues
    /// 5. Keep log messages concise but informative
    /// 6. Include relevant context (e.g., object names, state names)
    /// 
    /// ADDING NEW CATEGORIES:
    /// If you need a new category, add it to the LogCategory enum with [Flags]
    /// attribute value as the next power of 2, and update LogCategoryExtensions.
    /// ========================================================================
    /// </summary>
    public static class DealLogger
    {
        private static DealLogConfig _config;
        private static bool _configInitialized;
        
        /// <summary>
        /// Gets or sets the logging configuration.
        /// On first access, attempts to load from DealConfig asset automatically.
        /// Falls back to default settings only if DealConfig is unavailable.
        /// </summary>
        public static DealLogConfig Config
        {
            get
            {
                if (_config == null && !_configInitialized)
                {
                    _configInitialized = true;
                    // Force DealConfig to load, which sets _config via the setter
                    _ = DealConfig.Instance;
                }
                return _config ?? DealLogConfig.Default;
            }
            set
            {
                _config = value;
                _configInitialized = true;
            }
        }

        /// <summary>
        /// Check if a category is enabled BEFORE constructing expensive log messages.
        /// Use this to guard allocations:
        ///   if (DealLogger.IsEnabled(LogCategory.GameLogic))
        ///       DealLogger.Log(LogCategory.GameLogic, $"expensive {string.Join(...)}");
        /// </summary>
        public static bool IsEnabled(LogCategory category)
        {
            #if UNITY_EDITOR || DEVELOPMENT_BUILD || DEAL_LOGGING
            return Config.IsEnabled(category);
            #else
            return false;
            #endif
        }

        /// <summary>
        /// Logs a message with the specified category.
        /// Message will only be logged if the category is enabled in config.
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("DEAL_LOGGING")]
        public static void Log(LogCategory category, string message)
        {
            if (!Config.IsEnabled(category)) return;
            Debug.Log(FormatMessage(category, message));
        }

        /// <summary>
        /// Logs a message with the specified category and context object.
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("DEAL_LOGGING")]
        public static void Log(LogCategory category, string message, UnityEngine.Object context)
        {
            if (!Config.IsEnabled(category)) return;
            Debug.Log(FormatMessage(category, message), context);
        }

        /// <summary>
        /// Logs a warning message. Warnings are always logged regardless of category settings
        /// unless explicitly disabled.
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("DEAL_LOGGING")]
        public static void LogWarning(LogCategory category, string message)
        {
            if (!Config.EnableWarnings || !Config.IsEnabled(category)) return;
            Debug.LogWarning(FormatMessage(category, message));
        }

        /// <summary>
        /// Logs a warning message with context.
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("DEAL_LOGGING")]
        public static void LogWarning(LogCategory category, string message, UnityEngine.Object context)
        {
            if (!Config.EnableWarnings || !Config.IsEnabled(category)) return;
            Debug.LogWarning(FormatMessage(category, message), context);
        }

        /// <summary>
        /// Logs an error message. Errors are always logged unless explicitly disabled.
        /// Use this for actual errors that need attention.
        /// </summary>
        public static void LogError(LogCategory category, string message)
        {
            if (!Config.EnableErrors) return;
            Debug.LogError(FormatMessage(category, message));
        }

        /// <summary>
        /// Logs an error message with context.
        /// </summary>
        public static void LogError(LogCategory category, string message, UnityEngine.Object context)
        {
            if (!Config.EnableErrors) return;
            Debug.LogError(FormatMessage(category, message), context);
        }

        /// <summary>
        /// Logs an exception with category context.
        /// </summary>
        public static void LogException(LogCategory category, Exception exception)
        {
            if (!Config.EnableErrors) return;
            Debug.LogError(FormatMessage(category, $"Exception: {exception.Message}\n{exception.StackTrace}"));
        }

        private static string FormatMessage(LogCategory category, string message)
        {
            var color = category.ToColor();
            var tag = $"<color={color}>[{category.ToShortString()}]</color>";
            return Config.ShowTimestamp 
                ? $"[{DateTime.Now:HH:mm:ss.fff}]{tag} {message}"
                : $"{tag} {message}";
        }
    }

    /// <summary>
    /// Log categories for filtering debug output.
    /// Uses [Flags] to allow combining multiple categories.
    /// 
    /// AI AGENTS: When adding a new category:
    /// 1. Use the next available power of 2
    /// 2. Add a short string representation in LogCategoryExtensions
    /// 3. Document what the category covers
    /// </summary>
    [Flags]
    public enum LogCategory
    {
        /// <summary>No logging</summary>
        None = 0,
        
        /// <summary>UI-related logs: dialogs, views, buttons, masks</summary>
        UI = 1 << 0,           // 1
        
        /// <summary>Finite State Machine: state transitions, actions, conditions</summary>
        FSM = 1 << 1,          // 2
        
        /// <summary>Card operations: creation, modification, traits</summary>
        Card = 1 << 2,         // 4
        
        /// <summary>Deck operations: shuffling, drawing, discarding</summary>
        Deck = 1 << 3,         // 8
        
        /// <summary>Avatar/Player-related operations</summary>
        Avatar = 1 << 4,       // 16
        
        /// <summary>Event system: event firing, handling</summary>
        Event = 1 << 5,        // 32
        
        /// <summary>Animation and feedback systems</summary>
        Animation = 1 << 6,    // 64
        
        /// <summary>Network and multiplayer operations</summary>
        Network = 1 << 7,      // 128
        
        /// <summary>Data serialization: JSON, save/load</summary>
        Serialization = 1 << 8, // 256
        
        /// <summary>Game logic and rules</summary>
        GameLogic = 1 << 9,    // 512
        
        /// <summary>Input handling</summary>
        Input = 1 << 10,       // 1024
        
        /// <summary>Audio and sound effects</summary>
        Audio = 1 << 11,       // 2048
        
        /// <summary>Localization and text</summary>
        Localization = 1 << 12, // 4096
        
        /// <summary>Tutorial system</summary>
        Tutorial = 1 << 13,    // 8192
        
        /// <summary>Performance and profiling</summary>
        Performance = 1 << 14, // 16384
        
        /// <summary>All categories enabled</summary>
        All = ~0
    }

    /// <summary>
    /// Extension methods for LogCategory enum.
    /// </summary>
    public static class LogCategoryExtensions
    {
        /// <summary>
        /// Returns a short string representation for log formatting.
        /// </summary>
        public static string ToShortString(this LogCategory category)
        {
            return category switch
            {
                LogCategory.UI => "UI",
                LogCategory.FSM => "FSM",
                LogCategory.Card => "CARD",
                LogCategory.Deck => "DECK",
                LogCategory.Avatar => "AVATAR",
                LogCategory.Event => "EVENT",
                LogCategory.Animation => "ANIM",
                LogCategory.Network => "NET",
                LogCategory.Serialization => "DATA",
                LogCategory.GameLogic => "LOGIC",
                LogCategory.Input => "INPUT",
                LogCategory.Audio => "AUDIO",
                LogCategory.Localization => "L10N",
                LogCategory.Tutorial => "TUTOR",
                LogCategory.Performance => "PERF",
                _ => category.ToString().ToUpper()
            };
        }

        /// <summary>
        /// Returns a hex color string for rich-text log coloring in the Unity Console.
        /// </summary>
        public static string ToColor(this LogCategory category)
        {
            return category switch
            {
                LogCategory.UI            => "#5BC0EB", // sky blue
                LogCategory.FSM           => "#FDE74C", // yellow
                LogCategory.Card          => "#9BC53D", // green
                LogCategory.Deck          => "#2E8B57", // sea green
                LogCategory.Avatar        => "#E55934", // orange-red
                LogCategory.Event         => "#C77DFF", // lavender
                LogCategory.Animation     => "#FF6F91", // pink
                LogCategory.Network       => "#FF9F1C", // orange
                LogCategory.Serialization => "#48BFE3", // cyan
                LogCategory.GameLogic     => "#72DDF7", // light blue
                LogCategory.Input         => "#F4845F", // salmon
                LogCategory.Audio         => "#7B2D8E", // purple
                LogCategory.Localization  => "#0EAD69", // emerald
                LogCategory.Tutorial      => "#FFD166", // gold
                LogCategory.Performance   => "#EF476F", // red-pink
                _                         => "#CCCCCC"  // grey
            };
        }
    }

    /// <summary>
    /// Configuration for the DEAL logging system.
    /// Can be created as a ScriptableObject or used programmatically.
    /// </summary>
    [Serializable]
    public class DealLogConfig
    {
        [Tooltip("Enabled log categories (uses flags, can combine multiple)")]
        [SerializeField] private LogCategory enabledCategories = LogCategory.All;
        
        [Tooltip("Show timestamp in log messages")]
        [SerializeField] private bool showTimestamp = false;
        
        [Tooltip("Enable warning messages")]
        [SerializeField] private bool enableWarnings = true;
        
        [Tooltip("Enable error messages")]
        [SerializeField] private bool enableErrors = true;

        /// <summary>Enabled log categories</summary>
        public LogCategory EnabledCategories
        {
            get => enabledCategories;
            set => enabledCategories = value;
        }

        /// <summary>Whether to show timestamps in messages</summary>
        public bool ShowTimestamp
        {
            get => showTimestamp;
            set => showTimestamp = value;
        }

        /// <summary>Whether warnings are enabled</summary>
        public bool EnableWarnings
        {
            get => enableWarnings;
            set => enableWarnings = value;
        }

        /// <summary>Whether errors are enabled</summary>
        public bool EnableErrors
        {
            get => enableErrors;
            set => enableErrors = value;
        }

        /// <summary>
        /// Checks if a category is enabled.
        /// </summary>
        public bool IsEnabled(LogCategory category)
        {
            return (enabledCategories & category) != 0;
        }

        /// <summary>
        /// Default configuration with all categories enabled.
        /// </summary>
        public static DealLogConfig Default { get; } = new DealLogConfig();

        /// <summary>
        /// Creates a config with only errors and warnings (minimal logging).
        /// </summary>
        public static DealLogConfig Minimal => new DealLogConfig
        {
            enabledCategories = LogCategory.None,
            enableWarnings = true,
            enableErrors = true
        };

        /// <summary>
        /// Creates a config with specific categories enabled.
        /// </summary>
        public static DealLogConfig WithCategories(LogCategory categories) => new DealLogConfig
        {
            enabledCategories = categories
        };
    }
}
