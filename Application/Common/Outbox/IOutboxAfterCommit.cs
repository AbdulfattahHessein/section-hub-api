namespace Application.Common.Outbox;

/// <summary>
/// Work that must not start until the batch that produced it has been committed. SignalR
/// pushes and emails belong here: they leave the process, they cannot be rolled back, and
/// running one early means announcing something a failed commit could still undo.
/// </summary>
/// <remarks>
/// Implementations are scoped and accumulate as handlers run; the pump flushes every hook once
/// its batch is durable. A scope that saves nothing — or whose save throws — is simply dropped,
/// so its staged work is discarded with it.
/// </remarks>
public interface IOutboxAfterCommit
{
    /// <summary>
    /// Where the staged work ends right now. A caller that runs several units of work in one scope
    /// — the outbox pump, one message at a time — takes this before each of them so a failure can
    /// hand back only what that one added.
    /// </summary>
    int Checkpoint();

    /// <summary>Drops everything staged after <paramref name="checkpoint"/>.</summary>
    void Rollback(int checkpoint);

    /// <summary>Carries out the staged work. Losing it is safe: the database is the authority.</summary>
    Task FlushAsync(CancellationToken ct = default);
}
