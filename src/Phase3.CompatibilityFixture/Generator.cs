using System.Collections.Generic;
using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.Utilities.Helpers;

namespace Phase3Extensions
{
    public sealed class Generator : IBrokeredMessageGenerator
    {
        public IEnumerable<BrokeredMessage> GenerateBrokeredMessageCollection(int count, WriteToLogDelegate log = null)
        {
            for (int i = 0; i < count; i++)
                yield return new BrokeredMessage("generated") { MessageId = "phase3-extension-" + i };
        }
    }
}
