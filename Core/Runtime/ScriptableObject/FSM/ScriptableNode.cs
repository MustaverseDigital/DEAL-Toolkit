using System;
using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    public class ScriptableNode : ScriptableObject
    {
        public string Guid = "";
        public Rect Pos = new Rect();
        public bool Expanded = true;
        public event Action<ScriptableNode> OnNodeValueChanged;

        public void OnValidate()
        {
            OnNodeValueChanged?.Invoke(this);
        }
    }
}