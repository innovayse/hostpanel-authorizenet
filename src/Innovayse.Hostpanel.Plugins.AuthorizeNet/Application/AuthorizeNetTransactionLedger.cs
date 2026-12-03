using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;

/// <summary>
/// The captured transaction of each payment, kept in the host's plugin store under the payment reference. Authorize.Net
/// can
/// only be searched through its transaction lists, which reach back thirty days of settlements, while the host may
/// refund a
/// payment much later; the host only ever asks for a refund after a status read has reported the payment paid, and that
/// read
/// writes here. A payment paid before the plugin saw it is found through the lists as long as they reach.
///
/// An entry is never removed, and it never has to be: it only points at the transaction, and the transaction id of a
/// payment does not change. The state is not kept, so a status read always asks Authorize.Net for the details of the
/// kept transaction. An entry also says that the host was told the payment was paid, so a kept payment that
/// Authorize.Net later voids, returns or fails to settle is reported as reversed, which asks the host to take the
/// payment back; a payment that was never reported paid is declined or pending, as before. The one void the host
/// itself asks for, as the full refund of an unsettled payment, is marked before it is sent, so the host's own refund
/// is never read back as a reversal. A refund reads the details too, so it never acts on the entry alone.
/// </summary>
internal sealed class AuthorizeNetTransactionLedger
{
    /// <summary>The prefix of the store key under which the transaction of a payment is kept.</summary>
    private const string KeyPrefix = "authorizenet:transaction:";

    /// <summary>The prefix of the store key that marks a payment the host itself asked to void.</summary>
    private const string VoidedKeyPrefix = "authorizenet:voided:";

    /// <summary>The value of a mark; the key says everything, the value only has to be there.</summary>
    private const string Marked = "1";

    /// <summary>The plugin-wide store the host provides.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the ledger.</summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public AuthorizeNetTransactionLedger(IPluginStore store)
    {
        _store = store;
    }

    /// <summary>Finds the transaction kept for a payment.</summary>
    /// <param name="reference">The payment reference; must satisfy <see
    /// cref="AuthorizeNetReferences.IsValidReference"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction id, or <see langword="null"/> when none is kept or the kept text is not a transaction
    /// id.</returns>
    public async Task<string?> FindAsync(string reference, CancellationToken ct)
    {
        var kept = await _store.GetAsync(KeyPrefix + reference, ct);
        return AuthorizeNetReferences.IsValidTransactionId(kept) ? kept : null;
    }

    /// <summary>Keeps the captured transaction of a payment.</summary>
    /// <param name="reference">The payment reference; must satisfy <see
    /// cref="AuthorizeNetReferences.IsValidReference"/>.</param>
    /// <param name="transactionId">The id of the captured transaction; must satisfy <see
    /// cref="AuthorizeNetReferences.IsValidTransactionId"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the transaction is kept.</returns>
    /// <exception cref="ArgumentException">The reference or the transaction id has not the shape the store may
    /// hold.</exception>
    public async Task RememberAsync(string reference, string transactionId, CancellationToken ct)
    {
        if (!AuthorizeNetReferences.IsValidReference(reference)
            || !AuthorizeNetReferences.IsValidTransactionId(transactionId))
        {
            throw new ArgumentException("The reference or the transaction id is not in a form that can be kept.");
        }

        await _store.SetAsync(KeyPrefix + reference, transactionId, ct);
    }

    /// <summary>
    /// Marks a payment the host asked to void as a full refund. The mark is written before the void is sent, so a
    /// failure between the two can only hide a later outside void, never report the host's own refund as a reversal.
    /// </summary>
    /// <param name="reference">The payment reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the mark is kept.</returns>
    /// <exception cref="ArgumentException">The reference has not the shape the store may hold.</exception>
    public async Task MarkVoidedByRefundAsync(string reference, CancellationToken ct)
    {
        if (!AuthorizeNetReferences.IsValidReference(reference))
        {
            throw new ArgumentException("The reference is not in a form that can be kept.", nameof(reference));
        }

        await _store.SetAsync(VoidedKeyPrefix + reference, Marked, ct);
    }

    /// <summary>Tells whether the host itself asked to void a payment.</summary>
    /// <param name="reference">The payment reference; must satisfy <see
    /// cref="AuthorizeNetReferences.IsValidReference"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the payment carries the mark of a void made as a refund.</returns>
    public async Task<bool> WasVoidedByRefundAsync(string reference, CancellationToken ct)
    {
        return await _store.GetAsync(VoidedKeyPrefix + reference, ct) is Marked;
    }
}
