using System.IO;
using System.Runtime.Serialization.Formatters.Binary;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Provides methods for converting objects to byte arrays and vice versa.
    /// </summary>
    public static class ByteConvert
    {
        /// <summary>
        /// Converts an object to a byte array.
        /// </summary>
        /// <param name="obj">The object to convert.</param>
        /// <returns>A byte array representation of the object.</returns>
        public static byte[] ObjectToByteArray(object obj)
        {
            BinaryFormatter bf = new BinaryFormatter();
            using (var ms = new MemoryStream())
            {
                bf.Serialize(ms, obj);
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Converts a byte array to an object.
        /// </summary>
        /// <param name="byteArray">The byte array to convert.</param>
        /// <returns>The deserialized object.</returns>
        public static object ByteArrayToObject(byte[] byteArray)
        {
            using (var ms = new MemoryStream())
            {
                var bf = new BinaryFormatter();
                ms.Write(byteArray, 0, byteArray.Length);
                ms.Seek(0, SeekOrigin.Begin);
                var obj = bf.Deserialize(ms);
                return obj;
            }
        }
    }
}