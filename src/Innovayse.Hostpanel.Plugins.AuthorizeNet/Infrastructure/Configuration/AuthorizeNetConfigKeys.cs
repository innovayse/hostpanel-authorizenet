namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class AuthorizeNetConfigKeys
{
    /// <summary>The API login id of the sandbox, used in sandbox mode.</summary>
    public const string SandboxLoginId = "sandbox_login_id";

    /// <summary>The transaction key of the sandbox, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxTransactionKey = "sandbox_transaction_key";

    /// <summary>The API login id of the production environment, used in production mode.</summary>
    public const string ProductionLoginId = "production_login_id";

    /// <summary>The transaction key of the production environment, used in production mode; stored encrypted by the
    /// host.</summary>
    public const string ProductionTransactionKey = "production_transaction_key";

    /// <summary>The Signature Key of the sandbox, which signs its webhooks; stored encrypted by the host.</summary>
    public const string SandboxSignatureKey = "sandbox_signature_key";

    /// <summary>The Signature Key of the production environment, which signs its webhooks; stored encrypted by the
    /// host.</summary>
    public const string ProductionSignatureKey = "production_signature_key";

    /// <summary>The mode, <c>sandbox</c> or <c>production</c>.</summary>
    public const string Mode = "mode";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";
}
