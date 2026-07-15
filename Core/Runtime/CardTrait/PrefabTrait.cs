using System;
using UnityEngine;

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public class PrefabTrait : Trait
    {
        [SerializeField]
        protected GameObject prefab;
        public GameObject Prefab => prefab;
        
        public PrefabTrait(GameObject prefab)
        {
            this.prefab = prefab;
        }
    }
}