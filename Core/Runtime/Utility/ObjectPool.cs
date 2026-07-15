using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Utility
{
    /// <summary>
    /// Generic object pool to reduce GC allocations for frequently created objects.
    /// Usage:
    ///   var obj = ObjectPool&lt;MyClass&gt;.Rent();
    ///   // use obj...
    ///   ObjectPool&lt;MyClass&gt;.Return(obj);
    /// </summary>
    public static class ObjectPool<T> where T : class, new()
    {
        private static readonly Stack<T> _pool = new Stack<T>(8);

        /// <summary>Get an instance from the pool, or create a new one if empty.</summary>
        public static T Rent()
        {
            return _pool.Count > 0 ? _pool.Pop() : new T();
        }

        /// <summary>Return an instance to the pool for reuse.</summary>
        public static void Return(T obj)
        {
            if (obj == null) return;
            _pool.Push(obj);
        }

        /// <summary>Clear all pooled instances.</summary>
        public static void Clear()
        {
            _pool.Clear();
        }
    }
}
