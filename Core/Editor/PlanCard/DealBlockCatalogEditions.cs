using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools.PlanCard
{
    /// <summary>
    /// Tells paid blocks from open ones with nothing but the block catalogue that ships with the framework
    /// (<c>Documentation/Catalog/blocks.json</c>). In the open edition the catalogue keeps a one-line entry,
    /// marked <c>"edition": "pro"</c>, for each block only the paid edition has; every other block whose script
    /// lies in the framework's folder is open, and a block whose script lies elsewhere is the game's own.
    /// The plan card uses this when nothing more exact (<see cref="DealBlockEditions.Lookup"/>) has been set.
    /// </summary>
    public sealed class DealBlockCatalogEditions
    {
        /// <summary> The catalogue's place, from the framework's folder. </summary>
        public const string CataloguePath = "Documentation/Catalog/blocks.json";

        [Serializable] private class Entry { public string type = ""; public string edition = ""; }
        [Serializable] private class File { public Entry[] blocks = Array.Empty<Entry>(); }

        private readonly string _root;
        private readonly HashSet<string> _paid = new HashSet<string>(StringComparer.Ordinal);

        /// <summary> The paid block types the catalogue names. </summary>
        public IReadOnlyCollection<string> PaidTypes => _paid;

        /// <summary> A reading of <paramref name="catalogueJson"/> for a framework installed at <paramref name="root"/> (a project path). </summary>
        public DealBlockCatalogEditions(string root, string catalogueJson)
        {
            _root = (root ?? "").Replace('\\', '/').TrimEnd('/');
            File file = null;
            try { file = JsonUtility.FromJson<File>(catalogueJson ?? ""); }
            catch (ArgumentException) { }
            if (file?.blocks == null) return;
            foreach (var entry in file.blocks)
                if (entry != null && entry.edition == "pro" && !string.IsNullOrEmpty(entry.type)) _paid.Add(entry.type);
        }

        /// <summary> The catalogue of the framework in this project, or null when it cannot be found. </summary>
        public static DealBlockCatalogEditions ForThisProject()
        {
            string root = DealBlockEditions.FrameworkRoot();
            if (root == null) return null;
            // An installed package lives at a virtual "Packages/…" path; GetFullPath turns it into the real folder
            string path = System.IO.Path.GetFullPath(root + "/" + CataloguePath);
            return System.IO.File.Exists(path) ? new DealBlockCatalogEditions(root, System.IO.File.ReadAllText(path)) : null;
        }

        /// <summary> True when the catalogue lists <paramref name="type"/> as a paid-edition block. </summary>
        public bool IsPaid(string type) => !string.IsNullOrEmpty(type) && _paid.Contains(type);

        /// <summary> The edition of block <paramref name="type"/>, whose script is at <paramref name="scriptPath"/> (a project path, or null). </summary>
        public DealBlockEdition EditionOf(string type, string scriptPath)
        {
            if (IsPaid(type)) return DealBlockEdition.Paid;
            if (string.IsNullOrEmpty(scriptPath)) return DealBlockEdition.Unknown;
            string path = scriptPath.Replace('\\', '/');
            return _root.Length > 0 && path.StartsWith(_root + "/", StringComparison.Ordinal) ? DealBlockEdition.Open : DealBlockEdition.GameOwn;
        }
    }
}
