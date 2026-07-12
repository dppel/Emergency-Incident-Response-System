using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Kartes.Models; // Βεβαιώσου ότι εδώ είναι ο φάκελος των μοντέλων σου

namespace Kartes.Data
{
    // Το IdentityDbContext είναι απαραίτητο για το Auth/Login
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Incident> Incidents { get; set; }
        public DbSet<UserIdentityMapping> UserIdentityMappings { get; set; }
    }
}