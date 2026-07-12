using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Kartes.Controllers // Βεβαιώσου ότι το όνομα εδώ ταιριάζει με το project σου
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;

        // Ο Constructor συνδέει τα εργαλεία του Identity με τον Controller
        public AuthController(UserManager<IdentityUser> userManager, SignInManager<IdentityUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest model)
        {
            // 1. Αναζήτηση χρήστη στη βάση (PostgreSQL)
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
                return Unauthorized(new { Message = "Ο χρήστης δεν βρέθηκε." });

            // 2. Έλεγχος κωδικού πρόσβασης
            var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, false);

            if (result.Succeeded)
            {
                // 3. Εύρεση του ρόλου (Admin, User, κλπ)
                var roles = await _userManager.GetRolesAsync(user);
                var userRole = roles.FirstOrDefault() ?? "User"; // Αν δεν έχει ρόλο, θεωρείται απλός User

                // 4. Επιστροφή των στοιχείων στο WPF
                return Ok(new
                {
                    Message = "Success",
                    Role = userRole,
                    Email = user.Email
                });
            }

            return Unauthorized(new { Message = "Λάθος κωδικός πρόσβασης." });
        }
    }

    // Το αντικείμενο που περιμένει το API από το WPF
    public class LoginRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}