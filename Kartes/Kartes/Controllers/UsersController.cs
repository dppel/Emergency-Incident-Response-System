using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kartes.Data;
using Kartes.Models;

namespace Kartes.Controllers // Βεβαιώσου ότι το namespace ταιριάζει με το όνομα του project σου
{
    [ApiController]
    [Route("api/users")]
    public class UsersApiController : ControllerBase
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ApplicationDbContext _context;

        // Ο Constructor κάνει Inject τον UserManager και το ApplicationDbContext
        public UsersApiController(UserManager<IdentityUser> userManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        // GET: api/users
        // Αυτή η μέθοδος επιστρέφει τη λίστα που διαβάζει το DataGrid στο WPF
        [HttpGet]
        public async Task<IActionResult> GetAllUsers()
        {
            try
            {
                // 1. Τραβάμε όλους τους χρήστες από τον πίνακα AspNetUsers
                var users = await _userManager.Users.ToListAsync();

                var userList = new List<UserViewModel>();

                foreach (var user in users)
                {
                    // 2. Για κάθε χρήστη, βρίσκουμε τους ρόλους του από τον πίνακα AspNetUserRoles
                    var roles = await _userManager.GetRolesAsync(user);

                    // 3. Βρίσκουμε το μόνιμο ID και το Ονοματεπώνυμο
                    var mapping = await _context.UserIdentityMappings.FindAsync(user.Email);
                    string persistentId = mapping?.PersistentId ?? "N/A";
                    string fullName = mapping?.FullName ?? "N/A";

                    userList.Add(new UserViewModel
                    {
                        PersistentId = persistentId,
                        FullName = fullName,
                        Email = user.Email ?? "No Email",
                        Role = roles.FirstOrDefault() ?? "User" // Αν δεν έχει ρόλο, βάζουμε "User"
                    });
                }

                // Επιστρέφουμε τη λίστα σε μορφή JSON
                return Ok(userList);
            }
            catch (System.Exception ex)
            {
                // Σε περίπτωση σφάλματος στη βάση δεδομένων
                return StatusCode(500, $"Internal server error: {ex.Message}");
            }
        }

        [HttpPost("create")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest model)
        {
            var user = new IdentityUser { UserName = model.Email, Email = model.Email };
            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(user, model.Role);

                // Διαχείριση Persistent ID Mapping
                var existingMapping = await _context.UserIdentityMappings.FindAsync(model.Email);
                if (existingMapping != null)
                {
                    existingMapping.FullName = model.FullName;
                    await _context.SaveChangesAsync();
                }
                else
                {
                    // Εύρεση του επόμενου διαθέσιμου ID
                    int maxId = 1000;
                    var allMappings = await _context.UserIdentityMappings.ToListAsync();
                    foreach (var m in allMappings)
                    {
                        if (int.TryParse(m.PersistentId, out int idVal) && idVal > maxId)
                        {
                            maxId = idVal;
                        }
                    }
                    string newPersistentId = (maxId + 1).ToString();

                    var mapping = new UserIdentityMapping
                    {
                        Email = model.Email,
                        PersistentId = newPersistentId,
                        FullName = model.FullName
                    };
                    _context.UserIdentityMappings.Add(mapping);
                    await _context.SaveChangesAsync();
                }

                return Ok();
            }
            return BadRequest(result.Errors);
        }

        public class CreateUserRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
            public string FullName { get; set; } = string.Empty;
        }

        [HttpPut("update")]
        public async Task<IActionResult> UpdateUser([FromBody] UpdateUserRequest model)
        {
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null) return NotFound("Ο χρήστης δεν βρέθηκε.");

            // Update role
            var currentRoles = await _userManager.GetRolesAsync(user);
            if (!currentRoles.Contains(model.Role))
            {
                await _userManager.RemoveFromRolesAsync(user, currentRoles);
                await _userManager.AddToRoleAsync(user, model.Role);
            }

            // Update password if provided
            if (!string.IsNullOrWhiteSpace(model.Password))
            {
                await _userManager.RemovePasswordAsync(user);
                var result = await _userManager.AddPasswordAsync(user, model.Password);
                if (!result.Succeeded)
                {
                    return BadRequest(result.Errors);
                }
            }

            // Ενημέρωση FullName στη βάση αντιστοίχισης
            var mapping = await _context.UserIdentityMappings.FindAsync(model.Email);
            if (mapping != null)
            {
                mapping.FullName = model.FullName;
                await _context.SaveChangesAsync();
            }
            else
            {
                // Αν για κάποιο λόγο δεν υπάρχει, το δημιουργούμε
                int maxId = 1000;
                var allMappings = await _context.UserIdentityMappings.ToListAsync();
                foreach (var m in allMappings)
                {
                    if (int.TryParse(m.PersistentId, out int idVal) && idVal > maxId)
                    {
                        maxId = idVal;
                    }
                }
                string newPersistentId = (maxId + 1).ToString();

                var newMapping = new UserIdentityMapping
                {
                    Email = model.Email,
                    PersistentId = newPersistentId,
                    FullName = model.FullName
                };
                _context.UserIdentityMappings.Add(newMapping);
                await _context.SaveChangesAsync();
            }

            return Ok(new { Message = $"Ο χρήστης {model.Email} ενημερώθηκε επιτυχώς." });
        }

        public class UpdateUserRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
            public string FullName { get; set; } = string.Empty;
        }

        // DELETE: api/users/delete?email=test@test.com
        [HttpDelete("delete")]
        public async Task<IActionResult> DeleteUser(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null) return NotFound("Ο χρήστης δεν βρέθηκε.");

            // Προστασία: Μην επιτρέπεις στον Admin να διαγράψει τον εαυτό του!
            if (User.Identity?.Name == email)
                return BadRequest("Δεν μπορείτε να διαγράψετε τον λογαριασμό σας ενώ είστε συνδεδεμένοι.");

            var result = await _userManager.DeleteAsync(user);
            if (result.Succeeded)
            {
                return Ok(new { Message = $"Ο χρήστης {email} διαγράφηκε επιτυχώς." });
            }

            return BadRequest("Σφάλμα κατά τη διαγραφή.");
        }

        // Βοηθητικό μοντέλο (DTO) για την επιστροφή των δεδομένων
        public class UserViewModel
        {
            public string PersistentId { get; set; } = string.Empty;
            public string FullName { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
        }
    }
}