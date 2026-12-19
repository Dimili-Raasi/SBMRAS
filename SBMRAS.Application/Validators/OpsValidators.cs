using FluentValidation;
using SBMRAS.Application.DTOs;

namespace SBMRAS.Application.Validators;

internal static class OpsRules
{
    public static bool BeBase64RowVersion(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        Span<byte> buffer = stackalloc byte[64];
        return Convert.TryFromBase64String(value.Trim(), buffer, out var written) && written > 0 && written <= 8;
    }

    public static bool BeWithinValidityWindow(DateTime? value, TimeProvider time)
    {
        if (value is null) return true;
        var utc = value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc),
        };
        var now = time.GetUtcNow().UtcDateTime;
        return utc > now && utc <= now.AddDays(InventoryValues.MaxValidityDays).AddMinutes(5);
    }
}

public sealed class FacilitySearchQueryValidator : AbstractValidator<FacilitySearchQuery>
{
    public FacilitySearchQueryValidator()
    {
        RuleFor(x => x.FacilityType).Must(v => FacilityValues.FacilityTypes.Contains(v))
            .When(x => !string.IsNullOrWhiteSpace(x.FacilityType)).WithMessage("Facility type must be Hospital or BloodBank.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Page).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PublicValues.MaxPageSize);
    }
}

public sealed class ResourceUpdateValidator : AbstractValidator<ResourceUpdateDto>
{
    public ResourceUpdateValidator(TimeProvider? clock = null)
    {
        var time = clock ?? TimeProvider.System;
        RuleFor(x => x.ResourceTypeId).GreaterThan(0).WithMessage("Resource type is required.");
        RuleFor(x => x.TotalQuantity).GreaterThanOrEqualTo(0).WithMessage("Total quantity cannot be negative.");
        RuleFor(x => x.AvailableQuantity).GreaterThanOrEqualTo(0).WithMessage("Available quantity cannot be negative.")
            .LessThanOrEqualTo(x => x.TotalQuantity).WithMessage("Available quantity cannot exceed total quantity.");
        RuleFor(x => x.OperationalStatus).NotEmpty().Must(v => InventoryValues.OperationalStatuses.Contains(v))
            .WithMessage("Operational status must be Available, Limited, Unavailable or Unknown.");
        RuleFor(x => x.ValidUntil).Must(v => OpsRules.BeWithinValidityWindow(v, time))
            .WithMessage("Valid-until must be in the future and within 7 days.");
        RuleFor(x => x.Notes).MaximumLength(InventoryValues.MaxNotesLength);
        RuleFor(x => x.Reason).MaximumLength(InventoryValues.MaxReasonLength);
        RuleFor(x => x.RowVersion).Must(OpsRules.BeBase64RowVersion).WithMessage("Row version is not valid.");
    }
}

public sealed class BloodStockUpdateValidator : AbstractValidator<BloodStockUpdateDto>
{
    public BloodStockUpdateValidator(TimeProvider? clock = null)
    {
        var time = clock ?? TimeProvider.System;
        RuleFor(x => x.ComponentId).GreaterThan(0).WithMessage("Blood component is required.");
        RuleFor(x => x.AboGroup).NotEmpty().Must(v => InventoryValues.AboGroups.Contains(v))
            .WithMessage("ABO group must be A, B, AB or O.");
        RuleFor(x => x.RhFactor).NotEmpty().Must(v => InventoryValues.RhFactors.Contains(v))
            .WithMessage("Rh factor must be Positive or Negative.");
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0).WithMessage("Quantity cannot be negative.");
        RuleFor(x => x.ValidUntil).Must(v => OpsRules.BeWithinValidityWindow(v, time))
            .WithMessage("Valid-until must be in the future and within 7 days.");
        RuleFor(x => x.Reason).MaximumLength(InventoryValues.MaxReasonLength);
        RuleFor(x => x.RowVersion).Must(OpsRules.BeBase64RowVersion).WithMessage("Row version is not valid.");
    }
}

public sealed class BloodStockConfirmValidator : AbstractValidator<BloodStockConfirmDto>
{
    public BloodStockConfirmValidator()
    {
        RuleFor(x => x.InventoryIds).NotNull().NotEmpty().WithMessage("Select at least one stock row to confirm.")
            .Must(ids => ids.Count <= InventoryValues.MaxConfirmIds).WithMessage("Too many rows selected.");
        RuleForEach(x => x.InventoryIds).GreaterThan(0).WithMessage("Inventory id is not valid.");
    }
}
