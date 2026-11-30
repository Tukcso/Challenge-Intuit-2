using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Helpers;
using ConsultasPlan.Models;
using ConsultasPlan.Services;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ConsultasController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ICupoNutricionService _cupoNutricionService;

    public ConsultasController(AppDbContext context, ICupoNutricionService cupoNutricionService)
    {
        _context = context;
        _cupoNutricionService = cupoNutricionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var consultas = await _context.Consultas
            .AsNoTracking()
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .OrderByDescending(c => c.FechaHora)
            .ToListAsync();
        return Ok(consultas);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var consulta = await _context.Consultas
            .AsNoTracking()
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (consulta == null)
            return NotFound(new { mensaje = "Consulta no encontrada." });

        return Ok(consulta);
    }

    [HttpPost]
    public async Task<IActionResult> CrearConsulta([FromBody] CrearConsultaRequest request)
    {
        if (request.AfiliadoId <= 0 || request.ProfesionalId <= 0)
            return BadRequest(new { mensaje = "Debe seleccionar un afiliado y un profesional válidos." });

        if (request.FechaHora == default)
            return BadRequest(new { mensaje = "Debe indicar una fecha y hora válida." });

        if (request.FechaHora < DateTime.Now)
            return BadRequest(new { mensaje = "No se puede agendar una consulta en una fecha u horario pasado." });

        var afiliado = await _context.Afiliados.FindAsync(request.AfiliadoId);
        if (afiliado == null || !afiliado.isActive)
            return NotFound(new { mensaje = "Afiliado no encontrado o inactivo." });

        if (afiliado.Bloqueado)
            return BadRequest(new { mensaje = "El afiliado se encuentra bloqueado para agendar consultas." });

        var profesional = await _context.Profesionales.FindAsync(request.ProfesionalId);
        if (profesional == null)
            return NotFound(new { mensaje = "Profesional no encontrado." });

        var conflictoProfesional = await _context.Consultas.AnyAsync(c =>
            c.ProfesionalId == request.ProfesionalId &&
            c.FechaHora == request.FechaHora &&
            c.Estado != EstadoConsulta.Cancelado);

        if (conflictoProfesional)
            return BadRequest(new { mensaje = "El profesional ya tiene una consulta en ese horario." });

        var conflictoAfiliado = await _context.Consultas.AnyAsync(c =>
            c.AfiliadoId == request.AfiliadoId &&
            c.FechaHora == request.FechaHora &&
            c.Estado != EstadoConsulta.Cancelado);

        if (conflictoAfiliado)
            return BadRequest(new { mensaje = "El afiliado ya tiene una consulta agendada en ese horario." });

        var validacionCupo = await _cupoNutricionService.ValidarCupoAsync(
            afiliado.Id,
            profesional,
            request.Modalidad,
            request.FechaHora);

        if (!validacionCupo.EsValido)
            return BadRequest(new { mensaje = validacionCupo.Mensaje });

        var consulta = new Consulta
        {
            AfiliadoId = request.AfiliadoId,
            ProfesionalId = request.ProfesionalId,
            FechaHora = request.FechaHora,
            Modalidad = request.Modalidad,
            Motivo = request.Motivo?.Trim() ?? string.Empty,
            FechaCreacion = DateTime.Now,
            Estado = EstadoConsulta.Pendiente
        };

        _context.Consultas.Add(consulta);
        await _context.SaveChangesAsync();

        var creada = await CargarConsultaConRelacionesAsync(consulta.Id);
        return CreatedAtAction(nameof(GetById), new { id = consulta.Id }, creada);
    }

    [HttpPost("{id}/cancelar")]
    public async Task<IActionResult> CancelarConsulta(int id)
    {
        var consulta = await CargarConsultaConRelacionesAsync(id);
        if (consulta == null)
            return NotFound(new { mensaje = "Consulta no encontrada." });

        var error = ValidarYTransicionarEstado(consulta, EstadoConsulta.Cancelado);
        if (error != null)
            return BadRequest(new { mensaje = error });

        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/inasistencia")]
    public async Task<IActionResult> MarcarInasistencia(int id)
    {
        var consulta = await CargarConsultaConRelacionesAsync(id);
        if (consulta == null)
            return NotFound(new { mensaje = "Consulta no encontrada." });

        var error = ValidarYTransicionarEstado(consulta, EstadoConsulta.Inasistencia);
        if (error != null)
            return BadRequest(new { mensaje = error });

        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/atencion")]
    public async Task<IActionResult> RegistrarAtencion(int id)
    {
        var consulta = await CargarConsultaConRelacionesAsync(id);
        if (consulta == null)
            return NotFound(new { mensaje = "Consulta no encontrada." });

        var error = ValidarYTransicionarEstado(consulta, EstadoConsulta.Atendido);
        if (error != null)
            return BadRequest(new { mensaje = error });

        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPut("{id}/estado")]
    public async Task<IActionResult> ActualizarEstado(int id, [FromBody] ActualizarEstadoRequest request)
    {
        var consulta = await CargarConsultaConRelacionesAsync(id);
        if (consulta == null)
            return NotFound(new { mensaje = "Consulta no encontrada." });

        var error = ValidarYTransicionarEstado(consulta, request.Estado);
        if (error != null)
            return BadRequest(new { mensaje = error });

        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    private Task<Consulta?> CargarConsultaConRelacionesAsync(int id)
    {
        return _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    private static string? ValidarYTransicionarEstado(Consulta consulta, EstadoConsulta nuevoEstado)
    {
        if (consulta.Estado == nuevoEstado)
            return null;

        if (consulta.Estado is EstadoConsulta.Cancelado or EstadoConsulta.Atendido or EstadoConsulta.Inasistencia)
            return $"No se puede modificar el estado de una consulta que ya se encuentra en estado '{consulta.Estado}'.";

        switch (nuevoEstado)
        {
            case EstadoConsulta.Confirmado:
                if (consulta.Estado != EstadoConsulta.Pendiente)
                    return "Solo se puede confirmar una consulta en estado Pendiente.";
                break;

            case EstadoConsulta.Cancelado:
                if (consulta.FechaHora - DateTime.Now < TimeSpan.FromHours(24))
                    return "No se puede cancelar con menos de 24 horas de anticipación.";
                break;

            case EstadoConsulta.Inasistencia:
                if (consulta.FechaHora > DateTime.Now)
                    return "No se puede registrar una inasistencia sobre una consulta futura.";
                break;

            case EstadoConsulta.Atendido:
                if (!consulta.FechaHora.IsInCurrentYear())
                    return "Solo se pueden registrar atenciones de consultas del año en curso.";
                break;

            case EstadoConsulta.Pendiente:
                return "No se puede volver una consulta al estado Pendiente.";

            default:
                return "Estado de consulta inválido.";
        }

        consulta.Estado = nuevoEstado;
        return null;
    }
}

public class CrearConsultaRequest
{
    public int AfiliadoId { get; set; }
    public int ProfesionalId { get; set; }
    public DateTime FechaHora { get; set; }
    public ModalidadConsulta Modalidad { get; set; }
    public string Motivo { get; set; } = string.Empty;
}

public class ActualizarEstadoRequest
{
    public EstadoConsulta Estado { get; set; }
}