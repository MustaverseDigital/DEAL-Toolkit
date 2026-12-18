using System.Collections.Generic;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.EditorTools
{
    /// <summary>
    /// The places on the Design Board where an add-on can draw controls of its own.
    ///
    /// The board only shows a game. Something that wants to change the game from inside the board
    /// derives from this class, draws in the places it cares about and registers itself once (for
    /// example from a static constructor marked [InitializeOnLoad]). Several add-ons can be registered;
    /// each place draws them one after another, sorted by <see cref="Order"/> and then by type name, so
    /// the order does not depend on which one the editor happened to load first. With none registered
    /// the places stay empty.
    ///
    /// Every method is called while the board is drawing, so it can use GUILayout directly.
    /// </summary>
    public abstract class DealDesignBoardAddOn
    {
        private static readonly List<DealDesignBoardAddOn> _all = new List<DealDesignBoardAddOn>();

        /// <summary> The registered add-ons, in the order the board draws them. </summary>
        public static IReadOnlyList<DealDesignBoardAddOn> All => _all;

        /// <summary> Adds an add-on. A second one of the same type takes the place of the first. </summary>
        public static void Register(DealDesignBoardAddOn addOn)
        {
            if (addOn == null) return;
            _all.RemoveAll(a => a.GetType() == addOn.GetType());
            _all.Add(addOn);
            _all.Sort((a, b) => a.Order != b.Order
                ? a.Order.CompareTo(b.Order)
                : string.CompareOrdinal(a.GetType().FullName, b.GetType().FullName));
        }

        /// <summary> Takes an add-on away again. </summary>
        public static void Unregister(DealDesignBoardAddOn addOn) => _all.Remove(addOn);

        /// <summary> Where this add-on is drawn among the others: lower comes first. </summary>
        public virtual int Order => 0;

        /// <summary> On a step's own line, after its sentence. Only for the steps a state runs on entry. </summary>
        /// <param name="list">The state's field the steps are in.</param>
        /// <param name="index">Which step this is, from 0.</param>
        /// <param name="count">How many steps the list has.</param>
        public virtual void BesideStep(DealDesignBoardWindow board, ScriptableState state, string list, int index, int count) { }

        /// <summary> Under the steps a state runs on entry. </summary>
        public virtual void UnderSteps(DealDesignBoardWindow board, ScriptableState state, string list) { }

        /// <summary> At the top of the Blocks page, above the filters and the list. </summary>
        public virtual void AboveBlocks(DealDesignBoardWindow board) { }

        /// <summary> On a block's card, at the right end of its title line. </summary>
        public virtual void OnBlockCard(DealDesignBoardWindow board, DealBlockEntry block) { }
    }
}
