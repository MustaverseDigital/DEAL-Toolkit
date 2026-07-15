using System;
using System.Threading;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Helper
{
    /// <summary>
    /// Helper class for manipulating tiles.
    /// </summary>
    public static class TileHelper
    {
        /// <summary>
        /// Provides a thread-safe random number generator.
        /// </summary>
        public static class ThreadSafeRandom
        {
            [ThreadStatic] private static Random Local;

            /// <summary>
            /// Gets the random number generator instance for the current thread.
            /// </summary>
            public static Random ThisThreadsRandom
            {
                get { return Local ?? (Local = new Random(unchecked(Environment.TickCount * 31 + Thread.CurrentThread.ManagedThreadId))); }
            }
        }

        public static void Shuffle<T>(this IList<T> list)
        {
            int n = list.Count;
            while (n > 1)
            {
                n--;
                int k = ThreadSafeRandom.ThisThreadsRandom.Next(n + 1);
                T value = list[k];
                list[k] = list[n];
                list[n] = value;
            }
        }
        
        public static void ShuffleCards<T>(this IList<T> list) where T : BaseCard
        {  
            int n = list.Count;  
            while (n > 1) {  
                n--;  
                int k = ThreadSafeRandom.ThisThreadsRandom.Next(n + 1);
                T value = list[k];  
                list[k] = list[n];  
                list[n] = value;  
            }  
        }
    }
}