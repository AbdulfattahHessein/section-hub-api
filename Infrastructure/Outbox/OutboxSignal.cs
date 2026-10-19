using Application.Common.Outbox;

namespace Infrastructure.Outbox;

/// <summary>
/// An in-process doorbell for the outbox pump.
/// </summary>
/// <remarks>
/// A single permit is deliberate: pulses are cheap and can arrive in bursts (a bulk import
/// committing a thousand messages), but the pump drains everything pending on the pass it is
/// already making, so a second pending wake-up would only buy a redundant query.
/// </remarks>
public sealed class OutboxSignal : IOutboxSignal
{
    private readonly SemaphoreSlim _permit = new(initialCount: 0, maxCount: 1);

    public void Pulse()
    {
        try
        {
            _permit.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already signalled; one pending wake-up is enough.
        }
    }

    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct = default) =>
        _permit.WaitAsync(timeout, ct);
}
