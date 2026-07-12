using Kartes.Data;
using Kartes.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kartes.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class IncidentsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public IncidentsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Λήψη πλήθους (GET: api/incidents/count)
        [HttpGet("count")]
        public async Task<IActionResult> GetCount()
        {
            var count = await _context.Incidents.CountAsync();
            return Ok(count.ToString());
        }

        // 2. Λήψη όλων (GET: api/incidents)
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var incidents = await _context.Incidents.ToListAsync();
            return Ok(incidents);
        }

        // 3. Δημιουργία Νέου (POST: api/incidents)
        // ΑΥΤΟ ΕΛΕΙΠΕ ΚΑΙ ΠΡΟΚΑΛΟΥΣΕ ΤΟ 405
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] Incident incident)
        {
            if (incident == null) return BadRequest();

            incident.Date = DateTime.SpecifyKind(incident.Date, DateTimeKind.Utc);
            incident.CreatedAt = DateTime.UtcNow;

            _context.Incidents.Add(incident);
            await _context.SaveChangesAsync();
            return Ok(incident);
        }

        // 4. Ενημέρωση (PUT: api/incidents/{id})
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] Incident incident)
        {
            var existing = await _context.Incidents.FindAsync(id);
            if (existing == null) return NotFound();

            existing.EventType = incident.EventType;
            existing.Street = incident.Street;
            existing.Description = incident.Description;
            existing.Priority = incident.Priority;
            existing.Status = incident.Status;
            existing.Latitude = incident.Latitude;
            existing.Longitude = incident.Longitude;
            existing.Date = DateTime.SpecifyKind(incident.Date, DateTimeKind.Utc);

            await _context.SaveChangesAsync();
            return Ok(existing);
        }

        // 5. Διαγραφή (DELETE: api/incidents/{id})
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var incident = await _context.Incidents.FindAsync(id);
            if (incident == null) return NotFound();

            _context.Incidents.Remove(incident);
            await _context.SaveChangesAsync();
            return Ok();
        }
    }
}