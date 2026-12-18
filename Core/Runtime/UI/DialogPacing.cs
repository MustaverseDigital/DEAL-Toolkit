using UnityEngine;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Opt-in pacing and placement for the dialogs of a <see cref="DialogManager"/> on the same object, for
    /// games where the table must stay readable while the player decides (the samples, the default table).
    /// Without this component dialogs open at once, centred, over a dimmed screen, as before.
    ///
    /// With it a dialog waits until the cards have finished gliding to their places and then a short pause,
    /// so the player sees what was just dealt (also before a result such as a bust or a showdown); it opens
    /// smaller, in a corner of the screen, over a light dim that still shows the table. Rules and the order of
    /// play do not change: the flow already waits for the answer.
    /// </summary>
    [AddComponentMenu("DEAL/UI/Dialog Pacing")]
    public class DialogPacing : MonoBehaviour
    {
        [Header("Timing")]
        [Tooltip("Wait until no card is gliding to its place before opening a dialog.")]
        [SerializeField] private bool waitForCards = true;

        [Tooltip("Seconds between the cards coming to rest and the dialog opening (real time).")]
        [Min(0f)]
        [SerializeField] private float pauseBeforeDialog = 0.8f;

        [Header("Placement")]
        [Tooltip("Size of the dialog's panel compared with its prefab (1 = unchanged).")]
        [Range(0.3f, 1f)]
        [SerializeField] private float scale = 0.5f;

        [Tooltip("Which corner of the screen the panel sits in (0,0 = bottom left, 1,0 = bottom right).")]
        [SerializeField] private Vector2 corner = new Vector2(1f, 0f);

        [Tooltip("Distance from that corner, in canvas units.")]
        [SerializeField] private Vector2 margin = new Vector2(24f, 24f);

        [Tooltip("How dark the screen behind a dialog gets (0 = not at all). The dim also keeps the table from being clicked.")]
        [Range(0f, 1f)]
        [SerializeField] private float dim = 0.12f;

        [Tooltip("Name of the dialog prefab's panel child that is moved and scaled; when there is none, the first child.")]
        [SerializeField] private string panelName = "pivot";

        public bool WaitForCards { get => waitForCards; set => waitForCards = value; }
        public float PauseBeforeDialog { get => pauseBeforeDialog; set => pauseBeforeDialog = Mathf.Max(0f, value); }
        public float Scale { get => scale; set => scale = Mathf.Clamp(value, 0.3f, 1f); }
        public Vector2 Corner { get => corner; set => corner = value; }
        public Vector2 Margin { get => margin; set => margin = value; }
        public float Dim { get => dim; set => dim = Mathf.Clamp01(value); }

        /// <summary>
        /// Moves a dialog's panel into its corner and shrinks the dialog. Called once per dialog when it is created.
        /// The dialog's root is scaled about the same corner, not the panel: a dialog's open animation sets the
        /// panel's own scale.
        /// </summary>
        public void Place(DialogBase dialog)
        {
            if (dialog == null) return;
            var panel = (!string.IsNullOrEmpty(panelName) ? dialog.transform.Find(panelName) : null) as RectTransform;
            if (panel == null && dialog.transform.childCount > 0) panel = dialog.transform.GetChild(0) as RectTransform;
            if (panel == null) return;
            if (dialog.transform is RectTransform root)
            {
                root.pivot = corner;
                root.localScale = Vector3.one * scale;
            }
            panel.anchorMin = panel.anchorMax = corner;
            panel.pivot = corner;
            // The root is scaled, so the margin inside it is divided by the same factor to stay the same on screen
            panel.anchoredPosition = new Vector2(corner.x >= 0.5f ? -margin.x : margin.x, corner.y >= 0.5f ? -margin.y : margin.y) / scale;
        }
    }
}
