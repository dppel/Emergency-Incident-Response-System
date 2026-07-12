using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Kartes.Data;
using Kartes.Models;
using System.Threading.Tasks;

namespace Kartes.Controllers
{
    [Authorize]
    [Route("Incident")]
    public class IncidentMvcController : Controller
    {
        private readonly ApplicationDbContext _context;

        public IncidentMvcController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Incident
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var incidents = await _context.Incidents.ToListAsync();
            return View(incidents);
        }

        // GET: /Incident/Create
        [HttpGet("Create")]
        [Authorize(Roles = "Admin,Operator,Master")]
        public IActionResult Create()
        {
            return View();
        }

        // POST: /Incident/Create
        [HttpPost("Create")]
        [Authorize(Roles = "Admin,Operator,Master")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([FromForm] Incident incident)
        {
            // Remove validation errors for read-only auto-set fields if necessary,
            // but let's check ModelState first
            if (ModelState.IsValid)
            {
                incident.Date = DateTime.SpecifyKind(incident.Date, DateTimeKind.Utc);
                incident.CreatedAt = DateTime.UtcNow;

                _context.Incidents.Add(incident);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(incident);
        }

        // GET: /Incident/Edit/{id}
        [HttpGet("Edit/{id}")]
        [Authorize(Roles = "Admin,Operator,Master")]
        public async Task<IActionResult> Edit(int id)
        {
            var incident = await _context.Incidents.FindAsync(id);
            if (incident == null)
            {
                return NotFound();
            }
            return View("Edit", incident);
        }

        // POST: /Incident/Edit/{id}
        [HttpPost("Edit/{id}")]
        [Authorize(Roles = "Admin,Operator,Master")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [FromForm] Incident incident)
        {
            if (id != incident.Id)
            {
                return BadRequest();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    incident.Date = DateTime.SpecifyKind(incident.Date, DateTimeKind.Utc);
                    incident.CreatedAt = DateTime.SpecifyKind(incident.CreatedAt, DateTimeKind.Utc);

                    _context.Entry(incident).State = EntityState.Modified;
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await IncidentExists(incident.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View("Edit", incident);
        }

        // POST: /Incident/Delete
        [HttpPost("Delete")]
        [Authorize(Roles = "Admin,Operator,Master")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var incident = await _context.Incidents.FindAsync(id);
            if (incident != null)
            {
                _context.Incidents.Remove(incident);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        private async Task<bool> IncidentExists(int id)
        {
            return await _context.Incidents.AnyAsync(e => e.Id == id);
        }
    }
}
