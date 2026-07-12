using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kartes.Data;
using Kartes.Models;

namespace Kartes.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Users")]
    public class UsersMvcController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ApplicationDbContext _context;

        public UsersMvcController(UserManager<IdentityUser> userManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        // GET: /Users
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users.ToListAsync();
            var modelList = new List<UserMvcViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                
                var mapping = await _context.UserIdentityMappings.FindAsync(user.Email);
                string persistentId = mapping?.PersistentId ?? "N/A";
                string fullName = mapping?.FullName ?? "N/A";

                modelList.Add(new UserMvcViewModel
                {
                    Id = user.Id,
                    PersistentId = persistentId,
                    FullName = fullName,
                    Username = user.UserName ?? "No Username",
                    Role = roles.FirstOrDefault() ?? "User"
                });
            }

            return View(modelList);
        }

        // GET: /Users/Create
        [HttpGet("Create")]
        public IActionResult Create()
        {
            ViewBag.Roles = new List<string> { "User", "Admin", "Operator" };
            return View();
        }

        // POST: /Users/Create
        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string username, string password, string role, string fullName)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(role) || string.IsNullOrWhiteSpace(fullName))
            {
                ModelState.AddModelError("", "Όλα τα πεδία είναι υποχρεωτικά.");
            }

            if (ModelState.IsValid)
            {
                var user = new IdentityUser { UserName = username, Email = username };
                var result = await _userManager.CreateAsync(user, password);
                if (result.Succeeded)
                {
                    await _userManager.AddToRoleAsync(user, role);

                    // Αποθήκευση Persistent ID & FullName
                    var existingMapping = await _context.UserIdentityMappings.FindAsync(username);
                    if (existingMapping != null)
                    {
                        existingMapping.FullName = fullName;
                        await _context.SaveChangesAsync();
                    }
                    else
                    {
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
                            Email = username,
                            PersistentId = newPersistentId,
                            FullName = fullName
                        };
                        _context.UserIdentityMappings.Add(mapping);
                        await _context.SaveChangesAsync();
                    }

                    return RedirectToAction(nameof(Index));
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }
            }

            ViewBag.Roles = new List<string> { "User", "Admin", "Operator" };
            return View();
        }

        // GET: /Users/Edit/{id}
        [HttpGet("Edit/{id}")]
        public async Task<IActionResult> Edit(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            ViewBag.UserRole = roles.FirstOrDefault() ?? "User";
            ViewBag.Roles = new List<string> { "User", "Admin", "Operator" };

            var mapping = await _context.UserIdentityMappings.FindAsync(user.Email);
            ViewBag.UserFullName = mapping?.FullName ?? "";

            return View(user);
        }

        // POST: /Users/Edit/{id}
        [HttpPost("Edit/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, string role, string? newPassword, string fullName)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            if (string.IsNullOrWhiteSpace(fullName))
            {
                ModelState.AddModelError("", "Το πεδίο 'Ονοματεπώνυμο' είναι υποχρεωτικό.");
            }

            if (ModelState.IsValid)
            {
                // Update role
                var currentRoles = await _userManager.GetRolesAsync(user);
                if (!currentRoles.Contains(role))
                {
                    await _userManager.RemoveFromRolesAsync(user, currentRoles);
                    await _userManager.AddToRoleAsync(user, role);
                }

                // Update password if provided
                if (!string.IsNullOrWhiteSpace(newPassword))
                {
                    var removeResult = await _userManager.RemovePasswordAsync(user);
                    var addResult = await _userManager.AddPasswordAsync(user, newPassword);
                    if (!addResult.Succeeded)
                    {
                        foreach (var error in addResult.Errors)
                        {
                            ModelState.AddModelError("", error.Description);
                        }
                        ViewBag.UserRole = role;
                        ViewBag.Roles = new List<string> { "User", "Admin", "Operator" };
                        ViewBag.UserFullName = fullName;
                        return View(user);
                    }
                }

                // Update full name in mapping
                var mapping = await _context.UserIdentityMappings.FindAsync(user.Email);
                if (mapping != null)
                {
                    mapping.FullName = fullName;
                    await _context.SaveChangesAsync();
                }
                else
                {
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
                        Email = user.Email ?? "",
                        PersistentId = newPersistentId,
                        FullName = fullName
                    };
                    _context.UserIdentityMappings.Add(newMapping);
                    await _context.SaveChangesAsync();
                }

                return RedirectToAction(nameof(Index));
            }

            ViewBag.UserRole = role;
            ViewBag.Roles = new List<string> { "User", "Admin", "Operator" };
            ViewBag.UserFullName = fullName;
            return View(user);
        }

        // POST: /Users/Delete
        [HttpPost("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user != null)
            {
                if (User.Identity?.Name == user.UserName)
                {
                    TempData["ErrorMessage"] = "Δεν μπορείτε να διαγράψετε τον εαυτό σας.";
                    return RedirectToAction(nameof(Index));
                }

                await _userManager.DeleteAsync(user);
            }
            return RedirectToAction(nameof(Index));
        }
    }

    public class UserMvcViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string PersistentId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
    }
}
