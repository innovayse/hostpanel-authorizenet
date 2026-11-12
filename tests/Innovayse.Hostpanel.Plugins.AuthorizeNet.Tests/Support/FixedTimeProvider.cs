namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>A clock that stands still, so the range of settlement dates the plugin asks for is the same in every
/// run.</summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    /// <summary>The moment the clock shows.</summary>
    public static readonly DateTimeOffset Moment = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        return Moment;
    }
}
