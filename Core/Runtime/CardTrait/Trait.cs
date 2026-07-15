using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// LocalizedString now lives in the DEAL namespace (Generic/LocalizedString.cs)
// and no longer requires the Localization submodule.

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public abstract class Trait
    {
        [SerializeField] 
        protected LocalizedString description;
        public string Description => description;
        [SerializeField] 
        protected bool isStatic;
        public bool IsStatic => isStatic;
    }

    [Serializable]
    public class TraitInfoEntry
    {
        public string name;
        public TraitInfo traitInfo;
    }
    
    [Serializable]
    public abstract class TraitInfo : ScriptableObject
    {
        public abstract object BaseValue { get; }
    }

    [Serializable]
    public abstract class TraitInfo<T> : TraitInfo where T : Trait
    {
        [SerializeField]
        protected T trait;
        public T Trait => trait;
        public override object BaseValue => trait;
    }
    
    [Serializable]
    public class TraitInfoArray
    {
        [SerializeField]
        public List<TraitInfoEntry> props;

        public TraitInfo FirstOrDefault(Func<TraitInfo, bool> func)
        {
            return props?.Select(e => e.traitInfo).FirstOrDefault(func);
        }

        public TraitInfo GetByName(string name)
        {
            return props?.FirstOrDefault(e => e.name == name)?.traitInfo;
        }
    }
}