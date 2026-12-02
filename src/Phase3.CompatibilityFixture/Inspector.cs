using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer.Helpers;

namespace Phase3Extensions
{
    public sealed class Inspector : IBrokeredMessageInspector
    {
        public BrokeredMessage BeforeSendMessage(BrokeredMessage value)
        {
            value.Properties.Add("before-send", 41);
            return value;
        }

        public BrokeredMessage AfterReceiveMessage(BrokeredMessage value)
        {
            value.Properties.Add("after-receive", 42);
            return value;
        }
    }
}
