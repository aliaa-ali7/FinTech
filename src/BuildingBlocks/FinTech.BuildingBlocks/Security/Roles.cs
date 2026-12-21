namespace FinTech.BuildingBlocks.Security;

public static class Roles
{
    public const string Customer = "Customer";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = [Customer, Admin];
}
