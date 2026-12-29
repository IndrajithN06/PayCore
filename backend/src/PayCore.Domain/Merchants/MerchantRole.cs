namespace PayCore.Domain.Merchants;

public enum MerchantRole
{
    /// <summary>Created the merchant.</summary>
    Owner,
    Admin,
    /// <summary>Can read, and nothing else.</summary>
    Viewer
}
