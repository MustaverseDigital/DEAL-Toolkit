using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mustaverse.DEAL
{
    public class EnumNamedArrayAttribute : PropertyAttribute
    {
        public string[] names;
        public EnumNamedArrayAttribute(Type names_enum_type)
        {
            names = Enum.GetNames(names_enum_type);
        }
    }
}
