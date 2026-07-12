using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Kartes.Data;
using Kartes.Models;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddIdentity<IdentityUser, IdentityRole>(options => {
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 4;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
});

// DB
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
           .ConfigureWarnings(x => x.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning)));

// Identity


builder.Services.AddRazorPages();
// Add services to the container.
builder.Services.AddControllersWithViews();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    // Ensure database is created and migrated
    context.Database.Migrate();

    // 1. Δημιουργία Ρόλων
    string[] roles = { "Admin", "User", "Operator", "Manager" };
    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new IdentityRole(role));
    }

    // Helper συνάρτηση για seeding χρηστών και αντιστοιχίσεων
    async Task SeedUserAsync(string email, string password, string role, string fullName, string persistentId)
    {
        var dbUser = await userManager.FindByEmailAsync(email);
        if (dbUser == null)
        {
            dbUser = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var createRes = await userManager.CreateAsync(dbUser, password);
            if (createRes.Succeeded)
            {
                await userManager.AddToRoleAsync(dbUser, role);
            }
        }
        else
        {
            var currentRoles = await userManager.GetRolesAsync(dbUser);
            if (!currentRoles.Contains(role))
            {
                await userManager.AddToRoleAsync(dbUser, role);
            }
        }

        // Seed mapping
        var existingMapping = await context.UserIdentityMappings.FindAsync(email);
        if (existingMapping == null)
        {
            context.UserIdentityMappings.Add(new UserIdentityMapping
            {
                Email = email,
                PersistentId = persistentId,
                FullName = fullName
            });
            await context.SaveChangesAsync();
        }
    }

    // Seeding Admin
    await SeedUserAsync("admin@test.com", "Admin123!", "Admin", "Διαχειριστής Συστήματος", "1001");

    // Seeding Operator
    await SeedUserAsync("operator@test.com", "Operator123!", "Operator", "Χειριστής Συμβάντων", "1002");

    // Seeding User
    await SeedUserAsync("user@test.com", "User123!", "User", "Απλός Χρήστης", "1003");
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();

app.MapRazorPages();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await DbSeeder.SeedAsync(services);
}

app.MapGet("/map-tiles/{z}/{x}/{y}.png", (int z, int x, int y) =>
{
    string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    string tilePath = System.IO.Path.Combine(userProfile, @"Desktop\map\trbnett map\Map\WebMap\1\32\cache", z.ToString(), x.ToString(), $"{y}.png");
    if (System.IO.File.Exists(tilePath))
    {
        return Results.File(tilePath, "image/png");
    }
    return Results.NotFound();
});

app.Run();
