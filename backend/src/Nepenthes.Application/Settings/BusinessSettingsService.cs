using FluentValidation;
using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Formatting;
using Nepenthes.Application.Common.Time;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Settings;

public sealed record BusinessSettingsDto(
    string BusinessName,
    string? TaxId,
    string? Address,
    string? Phone,
    string CurrencyCode,
    int CurrencyDecimals,
    string TimeZoneId,
    string? TicketFooter,
    DateTime? UpdatedAt);

public sealed record UpdateBusinessSettingsRequest(
    string BusinessName,
    string? TaxId,
    string? Address,
    string? Phone,
    string CurrencyCode,
    string TimeZoneId,
    string? TicketFooter);

public sealed class UpdateBusinessSettingsRequestValidator : AbstractValidator<UpdateBusinessSettingsRequest>
{
    public UpdateBusinessSettingsRequestValidator()
    {
        RuleFor(request => request.BusinessName).NotEmpty().MaximumLength(BusinessSettings.BusinessNameMaxLength).WithName("nombre del negocio");
        RuleFor(request => request.TaxId).MaximumLength(BusinessSettings.TaxIdMaxLength).WithName("NIT / identificación");
        RuleFor(request => request.Address).MaximumLength(BusinessSettings.AddressMaxLength).WithName("dirección");
        RuleFor(request => request.Phone).MaximumLength(BusinessSettings.PhoneMaxLength).WithName("teléfono");
        RuleFor(request => request.CurrencyCode)
            .NotEmpty()
            .Matches("^[A-Za-z]{3}$").WithMessage("La moneda debe ser un código ISO de 3 letras (ej. COP, USD).")
            .WithName("moneda");
        RuleFor(request => request.TimeZoneId)
            .NotEmpty()
            .MaximumLength(BusinessSettings.TimeZoneIdMaxLength)
            .Must(id => TimeZoneInfo.TryFindSystemTimeZoneById(id, out _)).WithMessage("Zona horaria no válida (ej. America/Bogota).")
            .WithName("zona horaria");
        RuleFor(request => request.TicketFooter).MaximumLength(BusinessSettings.TicketFooterMaxLength).WithName("pie del ticket");
    }
}

public sealed class BusinessSettingsService(
    IAppDbContext db,
    BusinessCalendar calendar,
    IAuditLogger auditLogger,
    TimeProvider timeProvider)
{
    public async Task<BusinessSettingsDto> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await db.BusinessSettings.AsNoTracking().FirstOrDefaultAsync(item => item.Id == BusinessSettings.SingletonId, cancellationToken);
        if (settings is null)
        {
            var fallback = await calendar.GetSettingsAsync(cancellationToken);
            return new BusinessSettingsDto(
                fallback.BusinessName,
                null,
                null,
                null,
                fallback.CurrencyCode,
                MoneyFormatter.DecimalsFor(fallback.CurrencyCode),
                fallback.TimeZone.Id,
                null,
                null);
        }

        return ToDto(settings);
    }

    public async Task<BusinessSettingsDto> UpdateAsync(UpdateBusinessSettingsRequest request, CancellationToken cancellationToken)
    {
        var details = new BusinessSettingsDetails(
            request.BusinessName,
            request.TaxId,
            request.Address,
            request.Phone,
            request.CurrencyCode,
            request.TimeZoneId,
            request.TicketFooter);
        var now = timeProvider.GetUtcDateTime();

        var settings = await db.BusinessSettings.FirstOrDefaultAsync(item => item.Id == BusinessSettings.SingletonId, cancellationToken);
        var previous = settings is null ? null : ToDto(settings);

        if (settings is null)
        {
            settings = new BusinessSettings(details, now);
            db.BusinessSettings.Add(settings);
        }
        else
        {
            settings.Update(details, now);
        }

        auditLogger.Record(AuditAction.SettingsUpdated, nameof(BusinessSettings), BusinessSettings.SingletonId, previous, ToDto(settings));
        await db.SaveChangesAsync(cancellationToken);
        calendar.Invalidate();

        return ToDto(settings);
    }

    private static BusinessSettingsDto ToDto(BusinessSettings settings) => new(
        settings.BusinessName,
        settings.TaxId,
        settings.Address,
        settings.Phone,
        settings.CurrencyCode,
        MoneyFormatter.DecimalsFor(settings.CurrencyCode),
        settings.TimeZoneId,
        settings.TicketFooter,
        settings.UpdatedAt);
}
