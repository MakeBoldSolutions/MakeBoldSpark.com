namespace WebSpark.Portal.Utilities;

/// <summary>
/// The role required to manage websites, menus, recipes, blog content, trivia shows, users and roles.
/// Accounts made while registration was open still exist, so being signed in is not enough on its own.
/// </summary>
public static class AdminAccess
{
    public const string Role = "Admin";

    /// <summary>
    /// Grants <see cref="Role"/> to an existing account, creating the role if needed.
    /// Returns a process exit code: 0 on success, 1 on failure.
    /// </summary>
    public static async Task<int> GrantAsync(IServiceProvider services, string? email, TextWriter output)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            await output.WriteLineAsync("Usage: grant-admin <email>");
            return 1;
        }

        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<WebSparkUserContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WebSparkUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        await output.WriteLineAsync($"User database: {context.Database.GetDbConnection().DataSource}");

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            await output.WriteLineAsync($"No account found for '{email}'. Set {Authentication.RegistrationFilter.Setting} to true, register the account, then set it back to false.");
            return 1;
        }

        var result = IdentityResult.Success;
        if (!await roles.RoleExistsAsync(Role))
            result = await roles.CreateAsync(new IdentityRole(Role));
        if (result.Succeeded && !await users.IsInRoleAsync(user, Role))
            result = await users.AddToRoleAsync(user, Role);

        if (!result.Succeeded)
        {
            await output.WriteLineAsync(string.Join(Environment.NewLine, result.Errors.Select(e => e.Description)));
            return 1;
        }

        // List every administrator so an unexpected one is noticed.
        var admins = await users.GetUsersInRoleAsync(Role);
        await output.WriteLineAsync($"Administrators: {string.Join(", ", admins.Select(a => a.Email))}");
        await output.WriteLineAsync("Sign out and back in for the change to take effect.");
        return 0;
    }
}
