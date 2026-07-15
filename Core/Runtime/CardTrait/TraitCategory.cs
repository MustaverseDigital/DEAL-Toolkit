using System;
using System.Linq;
using UnityEngine;
using Object = System.Object;

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public class TraitSettings
    {
        public string name;
        public bool isUnique;
        // [NonSerialized]
        public bool isDefault;
    }
}