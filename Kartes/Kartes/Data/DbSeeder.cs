using Microsoft.AspNetCore.Identity;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        // Roles
        string[] roles = { "Master", "User", "Admin", "Operator" };

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // Master user
        var adminUsername = "admin";
        var adminPassword = "Admin123!";

        var user = await userManager.FindByEmailAsync(adminUsername);

        if (user == null)
        {
            user = new IdentityUser
            {
                UserName = adminUsername,
                Email = null,
                EmailConfirmed = true
            };

            await userManager.CreateAsync(user, adminPassword);
            await userManager.AddToRoleAsync(user, "Master");
        }
    }
}