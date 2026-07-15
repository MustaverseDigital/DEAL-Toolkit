using System;
using UnityEngine;

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public class NumberTrait : Trait
    {
        [SerializeField]
        protected int number;
        public int Number => number;

        public NumberTrait(int number)
        {
            this.number = number;
        }
        
        public override string ToString()
        {
            return $"NumberTrait: {number}";
        }
        
        public override bool Equals(object obj)
        {
            if (obj is NumberTrait other)
            {
                return number == other.number;
            }
            return false;
        }
    }

    
}