namespace ChronicleOfHeros.AccountManagement.Contracts;

/// <summary>Creates accounts for Operator-mediated enrollment.</summary>
public interface IUserRegistration
{
    /// <summary>Creates an account and returns its temporary credential only on success.</summary>
    /// <param name="request">The account details and independent role selections.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The creation outcome.</returns>
    Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
}
