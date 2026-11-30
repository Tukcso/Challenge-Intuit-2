using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;

namespace ConsultasPlan.Services;

public record ResultadoValidacionCupo(bool EsValido, string? Mensaje = null);

public record EstadoCupoNutricion(
    int AfiliadoId,
    int Anio,
    int UsadasEnElAnio,
    int LimiteAnual,
    int RestantesEnElAnio,
    int? MesEvaluado,
    int? UsadasEnElMes,
    int LimiteMensual);

public interface ICupoNutricionService
{
    bool EsEspecialidadNutricion(string? especialidad);
    Task<ResultadoValidacionCupo> ValidarCupoAsync(
        int afiliadoId,
        Profesional profesional,
        ModalidadConsulta modalidad,
        DateTime fechaHora,
        int? consultaIdAExcluir = null);
    Task<EstadoCupoNutricion> ObtenerEstadoCupoAsync(int afiliadoId, int anio, int? mes = null);
    Task<Dictionary<int, int>> ObtenerUsadasEnAnioPorAfiliadoAsync(int anio);
}

public class CupoNutricionService : ICupoNutricionService
{
    public const int LimiteAnual = 6;
    public const int LimiteMensual = 1;

    private readonly AppDbContext _context;

    public CupoNutricionService(AppDbContext context)
    {
        _context = context;
    }

    public bool EsEspecialidadNutricion(string? especialidad)
    {
        if (string.IsNullOrWhiteSpace(especialidad)) return false;

        var normalizada = especialidad.Trim();
        return string.Equals(normalizada, "Nutrición", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizada, "Nutricion", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<ResultadoValidacionCupo> ValidarCupoAsync(
        int afiliadoId,
        Profesional profesional,
        ModalidadConsulta modalidad,
        DateTime fechaHora,
        int? consultaIdAExcluir = null)
    {
        if (!EsEspecialidadNutricion(profesional.Especialidad))
            return new ResultadoValidacionCupo(true);

        if (modalidad != ModalidadConsulta.Presencial)
            return new ResultadoValidacionCupo(true);

        var inicioAnio = new DateTime(fechaHora.Year, 1, 1);
        var finAnio = inicioAnio.AddYears(1);

        // Filtramos por fecha, afiliado, modalidad y estado en SQL;
        // la especialidad se filtra en memoria para evitar problemas de acentos con LOWER() en SQLite.
        var consultasDelAnio = await _context.Consultas
            .AsNoTracking()
            .Include(c => c.Profesional)
            .Where(c =>
                c.AfiliadoId == afiliadoId &&
                c.Modalidad == ModalidadConsulta.Presencial &&
                c.Estado != EstadoConsulta.Cancelado &&
                c.FechaHora >= inicioAnio &&
                c.FechaHora < finAnio &&
                (!consultaIdAExcluir.HasValue || c.Id != consultaIdAExcluir.Value))
            .ToListAsync();

        var consultasNutricion = consultasDelAnio
            .Where(c => EsEspecialidadNutricion(c.Profesional?.Especialidad))
            .ToList();

        if (consultasNutricion.Count >= LimiteAnual)
        {
            return new ResultadoValidacionCupo(
                false,
                $"El afiliado ya alcanzó el límite anual de {LimiteAnual} consultas presenciales de nutrición para el año {fechaHora.Year}.");
        }

        var usadasEnElMes = consultasNutricion.Count(c => c.FechaHora.Month == fechaHora.Month);
        if (usadasEnElMes >= LimiteMensual)
        {
            return new ResultadoValidacionCupo(
                false,
                $"El afiliado ya cuenta con una consulta presencial de nutrición en {fechaHora:MM/yyyy}. El límite es de {LimiteMensual} por mes (no acumulable).");
        }

        return new ResultadoValidacionCupo(true);
    }

    public async Task<EstadoCupoNutricion> ObtenerEstadoCupoAsync(int afiliadoId, int anio, int? mes = null)
    {
        var inicioAnio = new DateTime(anio, 1, 1);
        var finAnio = inicioAnio.AddYears(1);

        var consultasDelAnio = await _context.Consultas
            .AsNoTracking()
            .Include(c => c.Profesional)
            .Where(c =>
                c.AfiliadoId == afiliadoId &&
                c.Modalidad == ModalidadConsulta.Presencial &&
                c.Estado != EstadoConsulta.Cancelado &&
                c.FechaHora >= inicioAnio &&
                c.FechaHora < finAnio)
            .ToListAsync();

        var consultasNutricion = consultasDelAnio
            .Where(c => EsEspecialidadNutricion(c.Profesional?.Especialidad))
            .ToList();

        var usadasAnio = consultasNutricion.Count;
        int? usadasMes = mes.HasValue
            ? consultasNutricion.Count(c => c.FechaHora.Month == mes.Value)
            : null;

        return new EstadoCupoNutricion(
            afiliadoId,
            anio,
            usadasAnio,
            LimiteAnual,
            Math.Max(0, LimiteAnual - usadasAnio),
            mes,
            usadasMes,
            LimiteMensual);
    }

    public async Task<Dictionary<int, int>> ObtenerUsadasEnAnioPorAfiliadoAsync(int anio)
    {
        var inicioAnio = new DateTime(anio, 1, 1);
        var finAnio = inicioAnio.AddYears(1);

        var consultas = await _context.Consultas
            .AsNoTracking()
            .Include(c => c.Profesional)
            .Where(c =>
                c.AfiliadoId.HasValue &&
                c.Modalidad == ModalidadConsulta.Presencial &&
                c.Estado != EstadoConsulta.Cancelado &&
                c.FechaHora >= inicioAnio &&
                c.FechaHora < finAnio)
            .ToListAsync();

        return consultas
            .Where(c => EsEspecialidadNutricion(c.Profesional?.Especialidad))
            .GroupBy(c => c.AfiliadoId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
    }
}