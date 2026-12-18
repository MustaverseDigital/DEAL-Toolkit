using System;
using UnityEditor;

namespace Mustaverse.DEAL.EditorTools.PlanCard
{
    /// <summary> Which edition of the framework a block comes with. </summary>
    public enum DealBlockEdition
    {
        /// <summary> Ships with the open edition. </summary>
        Open,
        /// <summary> Only in the paid edition. </summary>
        Paid,
        /// <summary> Not part of the framework: the game's own block. </summary>
        GameOwn,
        /// <summary> Its script could not be found, so its place cannot be told. </summary>
        Unknown,
    }

    /// <summary>
    /// Which blocks belong to the paid edition. The plan card asks <see cref="Lookup"/>; when nothing in the
    /// project has set it, the card says it cannot tell rather than guess.
    /// </summary>
    public static class DealBlockEditions
    {
        /// <summary> Why the editions cannot be told. </summary>
        public enum Unknown
        {
            None,
            /// <summary> Nothing in this project says which blocks are paid. </summary>
            NoList,
            /// <summary> A block's script could not be found, so it cannot be looked up. </summary>
            ScriptNotFound,
        }

        /// <summary>
        /// The edition of the block declared in a script (a project path). Set by whatever in the project knows;
        /// null when nothing does.
        /// </summary>
        public static Func<string, DealBlockEdition> Lookup;

        /// <summary> The project folder that holds the framework (the one with Core/Runtime/Mustaverse.DEAL.Runtime.asmdef), or null. </summary>
        public static string FrameworkRoot()
        {
            foreach (string guid in AssetDatabase.FindAssets("Mustaverse.DEAL.Runtime t:AssemblyDefinitionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                const string tail = "/Core/Runtime/Mustaverse.DEAL.Runtime.asmdef";
                if (path.EndsWith(tail, StringComparison.Ordinal)) return path.Substring(0, path.Length - tail.Length);
            }
            return null;
        }
    }
}
