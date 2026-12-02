// Programmatic companion to the two desktop runs. Use the local test namespace only.
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Helpers;

const string connectionString = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
const string queue = "p3-pilot";
const string topic = "p3-pilot-topic";
const string subscription = "p3-sub";
const string sessions = "p3-pilot-sessions";
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
var token = timeout.Token;
await using var connection = new DesktopServiceBusConnection(connectionString);
await using var verifier = new ServiceBusClient(connectionString);
var run = Guid.NewGuid().ToString("N");
bool failed = false;
await Check("Discover queues, topics and subscriptions", async () =>
{
    Require((await connection.GetQueuesAsync(token)).Contains(queue), queue);
    Require((await connection.GetTopicsAsync(token)).Contains(topic), topic);
    Require((await connection.GetSubscriptionsAsync(topic, token)).Contains(subscription), subscription);
});
await Check("Queue send, peek, abandon, complete", () => CheckEntity(queue, null));
await Check("Topic send, subscription peek, abandon, complete", () => CheckEntity(topic, subscription));
await Check("Browse sessions while independent receiver holds a lock", async () =>
{
    var message = NewMessage(sessions);
    message.SessionId = run;
    await connection.SendAsync(sessions, message, token);
    await using var owner = await verifier.AcceptSessionAsync(sessions, run, cancellationToken: token);
    var locked = await owner.ReceiveMessageAsync(TimeSpan.FromSeconds(5), token);
    Require(locked?.MessageId == message.MessageId, "External receiver did not acquire its message");
    try
    {
        var ids = await connection.BrowseSessionsAsync(sessions, null, token);
        Require(ids.Contains(run), "The held session was missing from the discovery result");
    }
    finally
    {
        await owner.RenewSessionLockAsync(token);
        await owner.CompleteMessageAsync(locked, token);
        Console.WriteLine("Independent receiver renewed its session lock and completed its original delivery.");
    }
});
await Check("Explicit session receive records a disposition", async () =>
{
    var message = NewMessage("explicit-session");
    message.SessionId = run;
    await connection.SendAsync(sessions, message, token);
    Require(await connection.ReceiveAndSettleAsync(sessions, null, run, m =>
    {
        Require(m.MessageId == message.MessageId && m.SessionId == run, "Unexpected session delivery");
        return Task.FromResult(true);
    }, token), "Session did not deliver the message");
});
return failed ? 1 : 0;

DesktopMessage NewMessage(string entity)
{
    var m = new ServiceBusMessage(BinaryData.FromBytes(new byte[] { 0, 255, 17 })) { MessageId = run + entity, CorrelationId = run };
    m.ApplicationProperties["phase"] = 3;
    return new DesktopMessage(m);
}

async Task CheckEntity(string entity, string sub)
{
    var source = NewMessage(entity);
    await connection.SendAsync(entity, source, token);
    var limit = DateTime.UtcNow.AddSeconds(10);
    IReadOnlyList<DesktopMessage> peek;
    do
    {
        peek = await connection.PeekMessagesAsync(entity, sub, 20, token);
        if (peek.Any(m => m.MessageId == source.MessageId)) break;
        await Task.Delay(250, token);
    } while (DateTime.UtcNow < limit);
    Require(peek.Any(m => m.MessageId == source.MessageId), "Peek returned no matching marker");
    bool abandoned = false;
    bool completed = false;
    for (var attempt = 0; attempt < 30; attempt++)
    {
        var current = false;
        var received = await connection.ReceiveAndSettleAsync(entity, sub, null, m =>
        {
            // Recover this dedicated fixture after an interrupted run. Do not touch other deliveries.
            if (m.MessageId != source.MessageId)
            {
                Require(Guid.TryParseExact(m.CorrelationId, "N", out _) && m.MessageId == m.CorrelationId + entity &&
                    m.Properties.TryGetValue("phase", out var phase) && Equals(phase, 3) &&
                    m.ToServiceBusMessage().Body.ToArray().SequenceEqual(new byte[] { 0, 255, 17 }),
                    "Unexpected delivery; leaving it unsettled");
                Console.WriteLine("Completed a leftover marker from a previous fixture run.");
                return Task.FromResult(true);
            }
            current = true;
            Require(m.CorrelationId == run, "AMQP correlation ID changed");
            Require((int)m.Properties["phase"] == 3 && m.ToServiceBusMessage().Body.ToArray().SequenceEqual(new byte[] { 0, 255, 17 }),
                "AMQP body or application properties changed");
            return Task.FromResult(abandoned);
        }, token);
        Require(received, "No delivery for the requested disposition");
        if (!current) continue;
        if (abandoned) { completed = true; break; }
        abandoned = true;
    }
    Require(completed, "Did not observe redelivery and completion of this run's marker");
    await using var receiver = sub == null ? verifier.CreateReceiver(entity) : verifier.CreateReceiver(entity, sub);
    var after = await receiver.PeekMessagesAsync(20, cancellationToken: token);
    Require(after.All(m => m.MessageId != source.MessageId), "Completed message remained visible");
}

async Task Check(string name, Func<Task> action)
{
    try { await action(); Console.WriteLine("Passed: " + name); }
    catch (Exception e) { failed = true; Console.WriteLine($"Failed: {name}: {e.GetType().Name}: {e.Message}"); }
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
