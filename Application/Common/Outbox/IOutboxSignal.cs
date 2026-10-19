namespace Application.Common.Outbox;

/// <summary>
/// The handshake between whoever queues a message and the pump that drains the queue. The poll
/// interval stays as a backstop; a pulse is what makes delivery follow the commit rather than
/// a timer.
/// </summary>
public interface IOutboxSignal
{
    /// <summary>
    /// Asks the pump to drain the queue now. Safe to call when nothing is pending or when the
    /// pump is already running — a pulse is a hint, never a guarantee about what will be found.
    /// </summary>
    void Pulse();

    /// <summary>
    /// Completes when the pump is pulsed, or when <paramref name="timeout"/> elapses — whichever
    /// comes first. The timeout exists so a lost pulse degrades to the old polling behaviour
    /// instead of stalling the queue.
    /// </summary>
    Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct = default);
}
