using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ServiceBusExplorer.Helpers
{
    // The names and types are the JSON contract of the original Event Hubs Lease.
    public sealed class PartitionCheckpoint
    {
        public string PartitionId { get; set; }
        public string Owner { get; set; }
        public string Token { get; set; }
        public long Epoch { get; set; }
        public string Offset { get; set; }
        public long SequenceNumber { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> AdditionalProperties { get; set; }
    }
}
