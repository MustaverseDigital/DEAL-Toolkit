using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Represents a view that displays game information.
    /// </summary>
    public class GameInfoView : MonoBehaviour
    {
        void Update()
        {
            Quaternion lookRotation = Camera.main.transform.rotation;
            var fixedRotation = Quaternion.Euler(0, lookRotation.eulerAngles.y, 0);
            transform.rotation = fixedRotation;
        }
    }
}
