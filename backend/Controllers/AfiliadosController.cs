using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class AfiliadosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ICupoNutricionService _cupoNutricionService;

    public AfiliadosController(AppDbContext context, ICupoNutricionService cupoNutricionService)
    {
        _context = context;
        _cupoNutricionService = cupoNutricionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var afiliados = await _context.Afiliados
            .AsNoTracking()
            .Where(a => a.isActive)
            .ToListAsync();

        var usadasPorAfiliado = await _cupoNutricionService.ObtenerUsadasEnAnioPorAfiliadoAsync(DateTime.Now.Year);
        foreach (var afiliado in afiliados)
        {
            afiliado.ConsultasUsadas = usadasPorAfiliado.GetValueOrDefault(afiliado.Id, 0);
        }

        return Ok(afiliados);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var afiliado = await _context.Afiliados
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id && a.isActive);

        if (afiliado == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        var cupo = await _cupoNutricionService.ObtenerEstadoCupoAsync(id, DateTime.Now.Year);
        afiliado.ConsultasUsadas = cupo.UsadasEnElAnio;

        return Ok(afiliado);
    }

    [HttpGet("{id}/cupo-nutricion")]
    public async Task<IActionResult> GetCupoNutricion(int id, [FromQuery] int? anio = null, [FromQuery] int? mes = null)
    {
        var existe = await _context.Afiliados.AnyAsync(a => a.Id == id && a.isActive);
        if (!existe)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        var anioConsulta = anio ?? DateTime.Now.Year;
        var cupo = await _cupoNutricionService.ObtenerEstadoCupoAsync(id, anioConsulta, mes);
        return Ok(cupo);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CrearAfiliadoRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.NombreCompleto) || string.IsNullOrWhiteSpace(request.DNI))
            return BadRequest(new { mensaje = "NombreCompleto y DNI son obligatorios." });

        var afiliado = new Afiliado
        {
            NombreCompleto = request.NombreCompleto.Trim(),
            DNI = request.DNI.Trim(),
            Email = request.Email?.Trim() ?? string.Empty,
            Telefono = request.Telefono?.Trim() ?? string.Empty,
            Plan = string.IsNullOrWhiteSpace(request.Plan) ? "Plan Integral" : request.Plan.Trim(),
            ConsultasUsadas = 0,
            Bloqueado = false,
            FechaBloqueo = null,
            createdAt = DateTime.Now,
            isActive = true
        };

        _context.Afiliados.Add(afiliado);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = afiliado.Id }, afiliado);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] ActualizarAfiliadoRequest request)
    {
        var existing = await _context.Afiliados.FirstOrDefaultAsync(a => a.Id == id && a.isActive);
        if (existing == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        if (string.IsNullOrWhiteSpace(request.NombreCompleto) || string.IsNullOrWhiteSpace(request.DNI))
            return BadRequest(new { mensaje = "NombreCompleto y DNI son obligatorios." });

        existing.NombreCompleto = request.NombreCompleto.Trim();
        existing.DNI = request.DNI.Trim();
        existing.Email = request.Email?.Trim() ?? string.Empty;
        existing.Telefono = request.Telefono?.Trim() ?? string.Empty;

        await _context.SaveChangesAsync();
        return Ok(existing);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var afiliado = await _context.Afiliados.FirstOrDefaultAsync(a => a.Id == id && a.isActive);
        if (afiliado == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        // Baja lógica para preservar la integridad histórica de las consultas
        afiliado.isActive = false;
        await _context.SaveChangesAsync();
        return NoContent();
    }
}

public class CrearAfiliadoRequest
{
    public string NombreCompleto { get; set; } = string.Empty;
    public string DNI { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Plan { get; set; } = "Plan Integral";
}

public class ActualizarAfiliadoRequest
{
    public string NombreCompleto { get; set; } = string.Empty;
    public string DNI { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
}