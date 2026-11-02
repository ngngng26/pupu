using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace TaskPupu.Core.Services
{
    public static class DataSerializer
    {
        public static string Serialize<T>(T value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        public static T Deserialize<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new InvalidDataException("JSON 内容为空。");
            }

            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var result = serializer.ReadObject(stream);
                if (result == null)
                {
                    throw new InvalidDataException("JSON 内容无效。");
                }

                return (T)result;
            }
        }

        public static T Clone<T>(T value)
        {
            return Deserialize<T>(Serialize(value));
        }
    }
}
