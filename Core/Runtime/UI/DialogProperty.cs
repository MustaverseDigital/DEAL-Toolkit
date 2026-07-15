using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mustaverse.DEAL.UI
{
    [Serializable]
    public class DialogProperty
    {
        public GlobalEnum.PropertyType propertyType;
        [SerializeReference]
        public DialogPropertyItem property;
    }
    
    [Serializable]
    public class DialogPropertyArray
    {
        [SerializeField]
        public List<DialogProperty> props;
    }
    
    [Serializable]
    public abstract class DialogPropertyItem : ScriptableObject
    {
        // public string name;
        public abstract object BaseValue { get; }
    }
    
    [Serializable]
    public abstract class DialogPropertyItem<T> : DialogPropertyItem
    {
        public T value;
        public override object BaseValue => value;
    }
}