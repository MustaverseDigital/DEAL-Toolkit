using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// A utility class to convert objects to and from JSON strings.
    /// </summary>
    public static class JsonConverter
    {
        private const string JsonTypeStrSeparator = "##";

        /// <summary>
        /// Converts an object to its JSON representation.
        /// </summary>
        /// <param name="obj">The object to convert.</param>
        /// <returns>The JSON representation of the object.</returns>
        public static string ToJson(object obj)
        {
            if (obj is Array array)
            {
                var elementType = array.GetType().GetElementType();
                return ToJsonArray(array, elementType);
            }
            else if (obj is IDictionary dict)
            {
                var elementTypes = dict.GetType().GetGenericArguments();
                var keyType = elementTypes[0];
                var valueType = elementTypes[1];
                return ToJsonDict(dict, keyType, valueType);
            }
            return InternalToJson(obj);
        }

        /// <summary>
        /// Converts a JSON string to an object of the specified type.
        /// </summary>
        /// <param name="json">The JSON string to convert.</param>
        /// <param name="type">The type of the object to convert to.</param>
        /// <returns>The converted object.</returns>
        public static object FromJson(string json, System.Type type)
        {
            DealLogger.Log(LogCategory.Serialization, "FromJson:" + json);
            if (type.IsPrimitive)
            {
                return Convert.ChangeType(json, type);
            }
            var payload = JsonUtility.FromJson(json, type);
            InternalFromJson(ref payload, type);
            return payload;
        }

        private static string InternalToJson(object obj)
        {
            var type = obj.GetType();
            var basicTypes = new[] { typeof(int), typeof(float), typeof(double), typeof(string), typeof(bool) };
            if (type.IsPrimitive)
            {
                return obj.ToString();
            }
            // get all fields that cannot be serialized by Unity
            var fields = type.GetRuntimeFields()
                .Where(f => f.FieldType.IsArray || !basicTypes.Contains(f.FieldType))
                .ToArray();
            foreach (var f in fields)
            {
                var fName = f.Name;
                var d = type.GetRuntimeField("_json_" + fName);
                if (d != null)
                {
                    var fValue = f.GetValue(obj);
                    if (fValue != null)
                    {
                        var json = ToJson(fValue);
                        var typeStr = fValue.GetType().AssemblyQualifiedName;
                        // set field f of obj to combination of json and typeStr
                        d.SetValue(obj, json + JsonTypeStrSeparator + typeStr);
                    }
                }
            }
            return JsonUtility.ToJson(obj);
        }

        private static void InternalFromJson<T>(ref T instance)
        {
            var type = typeof(T);
            var fields = type.GetRuntimeFields()
                .Where(f => f.Name.StartsWith("_json_") && type.GetRuntimeField(f.Name[6..]) != null)
                .ToArray();
            foreach (var f in fields)
            {
                var fName = f.Name[6..];
                var d = type.GetRuntimeField(fName);
                var fValue = f.GetValue(instance);
                if (fValue != null)
                {
                    var rawStr = (string)fValue;
                    if (rawStr == "")
                    {
                        continue;
                    }
                    // cut off the type string
                    var json = rawStr[..rawStr.LastIndexOf(JsonTypeStrSeparator)];
                    var dTypeStr = rawStr[(rawStr.LastIndexOf(JsonTypeStrSeparator) + 11)..];
                    var dType = System.Type.GetType(dTypeStr);
                    var obj = dType.IsArray ? FromJsonArray(json, dType.GetElementType()) : FromJson(json, dType);
                    d.SetValue(instance, obj);
                }
            }
        }

        private static void InternalFromJson(ref object instance, System.Type type)
        {
            var fields = type.GetRuntimeFields()
                .Where(f => f.Name.StartsWith("_json_") && type.GetRuntimeField(f.Name[6..]) != null)
                .ToArray();
            foreach (var f in fields)
            {
                var fName = f.Name[6..];
                var d = type.GetRuntimeField(fName);
                var fValue = f.GetValue(instance);
                if (fValue != null)
                {
                    var rawStr = (string)fValue;
                    if (rawStr == "")
                    {
                        continue;
                    }
                    // cut off the type string
                    var json = rawStr[..rawStr.LastIndexOf(JsonTypeStrSeparator)];
                    var dTypeStr = rawStr[(rawStr.LastIndexOf(JsonTypeStrSeparator) + JsonTypeStrSeparator.Length)..];
                    var dType = Type.GetType(dTypeStr);
                    object obj;
                    if (dType.IsArray)
                    {
                        obj = FromJsonArray(json, dType.GetElementType());
                    }
                    else if (IsDict(dType))
                    {
                        var keyType = dType.GetGenericArguments()[0];
                        var valueType = dType.GetGenericArguments()[1];
                        obj = FromJsonDict(json, keyType, valueType);
                    }
                    else
                    {
                        obj = FromJson(json, dType);
                    }
                    d.SetValue(instance, obj);
                }
            }
        }

        private static string ToJsonArray(object array, System.Type type)
        {
            var arr = (Array)array;
            var fields = type.GetRuntimeFields()
                .Where(f => f.FieldType.IsArray)
                .ToArray();
            for (var i = 0; i < arr.Length; i++)
            {
                foreach (var field in fields)
                {
                    var fieldType = field.FieldType.GetElementType();
                    var fieldValue = field.GetValue(arr.GetValue(i));
                    if (fieldValue != null)
                    {
                        var json = ToJsonArray(fieldValue, fieldType);
                        type.GetRuntimeField($"_json_{field.Name}").SetValue(arr.GetValue(i), json);
                    }
                }
            }

            var wrapperType = typeof(Wrapper<>).MakeGenericType(type);
            var wrapper = Activator.CreateInstance(wrapperType);
            wrapperType.GetRuntimeField("Items").SetValue(wrapper, arr);

            return ToJson(wrapper);
        }
        
        private static string ToJsonDict(object dict, Type keyType, Type valueType)
        {
            var dictType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);
            var wrapperType = typeof(Wrapper<,>).MakeGenericType(keyType, valueType);
            var wrapper = Activator.CreateInstance(wrapperType);
            var d = (IDictionary)dict;
            var keyArray = Array.CreateInstance(keyType, d.Count);
            var valueArray = Array.CreateInstance(valueType, d.Count);
            for (var i = 0; i < d.Count; i++)
            {
                keyArray.SetValue(d.Keys.Cast<object>().ToArray()[i], i);
                valueArray.SetValue(d.Values.Cast<object>().ToArray()[i], i);
            }
            wrapperType.GetRuntimeField("Keys").SetValue(wrapper, keyArray);
            wrapperType.GetRuntimeField("Values").SetValue(wrapper, valueArray);
            return ToJson(wrapper);
        }
        

        /// <summary>
        /// Converts a JSON string to an array of objects of type T.
        /// </summary>
        /// <typeparam name="T">The type of the objects in the array.</typeparam>
        /// <param name="json">The JSON string to convert.</param>
        /// <returns>The converted array of objects.</returns>
        public static T[] FromJsonArray<T>(string json)
        {
            var wrapper = JsonUtility.FromJson<Wrapper<T>>(json);
            return wrapper.Items;
        }

        /// <summary>
        /// Converts a JSON string to an array of objects of the specified type.
        /// </summary>
        /// <param name="json">The JSON string to convert.</param>
        /// <param name="type">The type of the objects in the array.</param>
        /// <returns>The converted array of objects.</returns>
        public static object FromJsonArray(string json, System.Type type)
        {
            var wrapperType = typeof(Wrapper<>).MakeGenericType(type);
            var wrapper = Activator.CreateInstance(wrapperType);
            JsonUtility.FromJsonOverwrite(json, wrapper);
            var items = wrapperType.GetRuntimeField("Items").GetValue(wrapper);
            if (type == typeof(CardSOJsonData))
            {
                var cardDataArray = (CardSOJsonData[])items;
                for (var i = 0; i < cardDataArray.Length; i++)
                {
                    InternalFromJson<CardSOJsonData>(ref cardDataArray[i]);
                }
            }
            return items;
        }

        /// <summary>
        /// Converts a JSON string to a dictionary object with specified key and value types.
        /// </summary>
        /// <param name="json">The JSON string to convert.</param>
        /// <param name="keyType">The type of the dictionary keys.</param>
        /// <param name="valueType">The type of the dictionary values.</param>
        /// <returns>The converted dictionary object.</returns>
        public static object FromJsonDict(string json, Type keyType, Type valueType)
        {
            var wrapperType = typeof(Wrapper<,>).MakeGenericType(keyType, valueType);
            var wrapper = Activator.CreateInstance(wrapperType);
            JsonUtility.FromJsonOverwrite(json, wrapper);
            var keys = wrapperType.GetRuntimeField("Keys").GetValue(wrapper);
            var values = wrapperType.GetRuntimeField("Values").GetValue(wrapper);
            var dictType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);
            var dict = Activator.CreateInstance(dictType);
            var addMethod = dictType.GetMethod("Add");
            var keyArray = (Array)keys;
            var valueArray = (Array)values;
            for (var i = 0; i < keyArray.Length; i++)
            {
                addMethod.Invoke(dict, new[] {keyArray.GetValue(i), valueArray.GetValue(i)});
            }
            return dict;
        }

        [Serializable]
        private class Wrapper<T>
        {
            public T[] Items;
        }
        
        [Serializable]
        private class Wrapper<K, V>
        {
            public K[] Keys;
            public V[] Values;
        }

        public static void UsedOnlyForAOTCodeGeneration()
        {
            new Wrapper<string>();
            new Wrapper<Mustaverse.DEAL.FSM.CardData>();
            new Wrapper<Mustaverse.DEAL.FSM.CardData[]>();
            new Wrapper<CardSOJsonData>();
            new Wrapper<CardSOJsonData[]>();

            throw new InvalidOperationException(@"This method is used for AOT code generation only. Do not call it at runtime.");
        }

        private static bool IsDict(Type t)
        {
            return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>);
        }
    }
}