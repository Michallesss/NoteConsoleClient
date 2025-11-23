using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace ClientTest.Modules
{
    internal class Note
    {
        [JsonPropertyName("title")] public string Title { get; set; }
        [JsonPropertyName("created")] public string Created { get; set; }
        [JsonPropertyName("encrypted")] public bool Encrypted { get; set; }
        [JsonPropertyName("body")] public string Body { get; set; }
        [JsonPropertyName("tags")] public List<string> Tags { get; set; }
        [JsonPropertyName("version")] public int Version { get; set; }
    }
}
