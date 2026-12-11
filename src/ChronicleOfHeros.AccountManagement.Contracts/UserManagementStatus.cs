namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>The outcome of an account-administration operation.</summary>
public enum UserManagementStatus
{
    /// <summary>The operation succeeded.</summary>
    Succeeded,
    /// <summary>The target account no longer exists.</summary>
    NotFound,
    /// <summary>The operation would lock out or delete the authenticated Operator.</summary>
    SelfProtected,
    /// <summary>The provider operation failed and may have partially applied changes.</summary>
    Failed,
}
