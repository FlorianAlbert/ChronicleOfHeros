using ChronicleOfHeros.AccountManagement.Contracts;

namespace ChronicleOfHeros.Web.Components.Accounts;

internal sealed class UserEditModel(UserSummary user)
{
    public UserSummary User { get; } = user;
    public UpdateUserRequest Draft { get; set; } = new(user.Id, user.Player, user.Operator, user.Enabled);
    public bool ConfirmDelete { get; set; }
    public bool ConfirmReset { get; set; }
}
