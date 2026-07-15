using System;
using System.Globalization;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL
{
    [Serializable]
    public class GenericProperty
    {
        public GlobalEnum.PropertyType type;
        public object value;

        public override string ToString()
        {
            return type switch
            {
                GlobalEnum.PropertyType.Void => "",
                GlobalEnum.PropertyType.Int => ((int)value).ToString(),
                GlobalEnum.PropertyType.Float => ((float)value).ToString(CultureInfo.InvariantCulture),
                GlobalEnum.PropertyType.String => (string)value,
                GlobalEnum.PropertyType.Bool => ((bool)value).ToString(),
                GlobalEnum.PropertyType.Vector2 => ((Vector2)value).ToString(),
                GlobalEnum.PropertyType.Vector3 => ((Vector3)value).ToString(),
                GlobalEnum.PropertyType.Vector4 => ((Vector4)value).ToString(),
                GlobalEnum.PropertyType.Color => ((Color)value).ToString(),
                GlobalEnum.PropertyType.Object => ((UnityEngine.Object)value).ToString(),
                GlobalEnum.PropertyType.ActorArgs => ((ActorArgs)value).ToString(),
                GlobalEnum.PropertyType.CardSO => ((CardSOJsonData)value).ToString(),
                _ => value.ToString()
            };
        }

        public int ToInt()
        {
            switch (type)
            {
                case GlobalEnum.PropertyType.Int:
                    return (int)value;
                case GlobalEnum.PropertyType.Float:
                    return Convert.ToInt32((float)value);
                case GlobalEnum.PropertyType.String:
                    if (int.TryParse((string)value, out int intValue))
                    {
                        return intValue;
                    }
                    throw new InvalidCastException($"Cannot convert string '{value}' to int.");
                case GlobalEnum.PropertyType.Bool:
                    return (bool)value ? 1 : 0;
                default:
                    throw new InvalidCastException($"Cannot convert type '{type}' to int.");
            }
        }
    }
}