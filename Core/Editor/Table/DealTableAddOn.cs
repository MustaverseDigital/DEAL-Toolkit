using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.Table
{
    /// <summary>
    /// The places in the table window where an add-on can add something of its own: a panel under the
    /// table, and another way to draw the table itself.
    ///
    /// The window only shows the table as a list. Something that wants to add to it derives from this class
    /// and registers itself once (for example from a static constructor marked [InitializeOnLoad]). Several
    /// add-ons can be registered; the window uses them in a fixed order, by <see cref="Order"/> and then by
    /// type name, so the order does not depend on which one the editor happened to load first. With none
    /// registered the window shows one locked row instead.
    ///
    /// Through the window an add-on can show a table of its own in place of the live one
    /// (<see cref="DealTableWindow.ShowTable"/>), mark what just changed on it, and hand the view back
    /// (<see cref="DealTableWindow.ShowLive"/>).
    /// </summary>
    public abstract class DealTableAddOn
    {
        private static readonly List<DealTableAddOn> _all = new List<DealTableAddOn>();

        /// <summary>The registered add-ons, in the order the window uses them.</summary>
        public static IReadOnlyList<DealTableAddOn> All => _all;

        /// <summary>Adds an add-on. A second one of the same type takes the place of the first.</summary>
        public static void Register(DealTableAddOn addOn)
        {
            if (addOn == null) return;
            _all.RemoveAll(a => a.GetType() == addOn.GetType());
            _all.Add(addOn);
            _all.Sort((a, b) => a.Order != b.Order
                ? a.Order.CompareTo(b.Order)
                : string.CompareOrdinal(a.GetType().FullName, b.GetType().FullName));
        }

        /// <summary>Takes an add-on away again.</summary>
        public static void Unregister(DealTableAddOn addOn) => _all.Remove(addOn);

        /// <summary>The first registered add-on that draws the table its own way, or null.</summary>
        public static DealTableAddOn TableView
        {
            get
            {
                foreach (var a in _all)
                    if (a.DrawsTable) return a;
                return null;
            }
        }

        /// <summary>Where this add-on comes among the others: lower comes first.</summary>
        public virtual int Order => 0;

        /// <summary>
        /// The panel under the table, or null for none. Called whenever the window builds itself again
        /// (opening, a change of language), so keep state outside the panel.
        /// </summary>
        public virtual VisualElement CreatePanel(DealTableWindow window) => null;

        /// <summary>True when this add-on can draw the table in place of the list (see <see cref="DrawTable"/>).</summary>
        public virtual bool DrawsTable => false;

        /// <summary>The name of that way of drawing, for the switch in the window's top bar ("Graphic").</summary>
        public virtual string TableViewName(DealTableWindow window) => null;

        /// <summary>
        /// Draws <paramref name="table"/> in place of the list, with <paramref name="marks"/> marked as just
        /// changed. Called with exactly what the list would get, as often as the list would be drawn, and
        /// again when the space for it changes (<see cref="DealTableWindow.TableArea"/>).
        /// </summary>
        public virtual VisualElement DrawTable(DealTableWindow window, DealTable table, DealTableMarks marks) => null;

        /// <summary>A control of this add-on for the window's top bar (a switch, say), or null for none.</summary>
        public virtual VisualElement TopBar(DealTableWindow window) => null;

        /// <summary>Called a few times a second while the window is open, after the live table was read.</summary>
        public virtual void Update(DealTableWindow window) { }

        /// <summary>The user pressed the window's own "back to live" button.</summary>
        public virtual void ReturnedToLive(DealTableWindow window) { }

        /// <summary>The window is closing.</summary>
        public virtual void Closed(DealTableWindow window) { }
    }
}
